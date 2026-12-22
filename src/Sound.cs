using NAudio.CoreAudioApi;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;

namespace Revo;
internal record Microphone(string Id, string Label)
{
    public override string ToString()=>Label;
    public static List<Microphone> Get()
    {
        var list=new List<Microphone>{new("",L.T("Default"))};
        try {
            using var e=new MMDeviceEnumerator();
            foreach(var d in e.EnumerateAudioEndPoints(DataFlow.Capture,DeviceState.Active)){
                using(d)list.Add(new(d.ID,d.FriendlyName));
            }
        } catch(Exception e){Options.Log(e.Message);}
        return list;
    }
}
internal sealed class Sound:IDisposable
{
    const int Rate=48000, Step=20, Count=Rate*Step/1000*2;
    sealed record Choice(bool System,bool Mic,string Id);
    sealed class Input:IDisposable
    {
        readonly MMDevice device;
        readonly WasapiCapture capture;
        readonly BufferedWaveProvider buffer;
        readonly ISampleProvider reader;
        readonly float[] samples;
        public volatile bool Failed;
        public readonly string Id;
        public long Packets;
        public Input(MMDevice source,bool mic)
        {
            device=source;
            Id=source.ID;
            capture=mic?new WasapiCapture(device,true,40):new WasapiLoopbackCapture(device);
            try {
                var format=capture.WaveFormat;
                buffer=new BufferedWaveProvider(format){BufferDuration=TimeSpan.FromMilliseconds(450),DiscardOnBufferOverflow=true,ReadFully=true};
                reader=buffer.ToSampleProvider();
                if(format.SampleRate!=Rate)reader=new WdlResamplingSampleProvider(reader,Rate);
                samples=new float[Count/2*format.Channels];
                capture.DataAvailable+=(_,e)=>{
                    if(e.BytesRecorded<=0)return;
                    if(buffer.BufferedDuration.TotalMilliseconds>250) buffer.ClearBuffer();
                    buffer.AddSamples(e.Buffer,0,e.BytesRecorded);
                    Interlocked.Increment(ref Packets);
                };
                capture.RecordingStopped+=(_,e)=>{Failed=true;if(e.Exception!=null)Options.Log(e.Exception.ToString());};
                capture.StartRecording();
            } catch {capture.Dispose();throw;}
        }
        // Only managed sample buffers are touched by the pipe writer.
        public void Add(float[] stereo)
        {
            if(Failed)return;
            try {
                int channels=reader.WaveFormat.Channels;
                int n=reader.Read(samples,0,samples.Length);
                for(int i=0,k=0;i+channels<=n;i+=channels,k+=2) {
                    float center=channels>=3?samples[i+2]*0.7f:0;
                    stereo[k]+=samples[i]+center;
                    stereo[k+1]+=samples[i+(channels>1?1:0)]+center;
                }
            }catch(Exception e){Failed=true;Options.Log(e.ToString());}
        }
        public void Dispose(){try{capture.Dispose();}catch{}try{device.Dispose();}catch{}}
    }
    readonly Action<string> warn;
    readonly bool test;
    readonly AutoResetEvent changed=new(false);
    readonly Thread? thread;
    volatile bool closed;
    public volatile bool SuppressNoise;
    volatile Choice choice=new(false,false,"");
    volatile Input[] outputs=[];
    volatile Input? mic;
    public bool MicReady=>mic is {Failed:false} ready && (choice.Id==""||choice.Id==ready.Id);
#if SELFTEST
    internal int OutputCount=>outputs.Length;
    internal long Packets=>mic is {} m?Interlocked.Read(ref m.Packets):0;
#endif
    public Sound(Action<string> warning,bool synthetic=false){
        warn=warning;test=synthetic;
        if(!test){
            thread=new Thread(Manage){IsBackground=true,Name="REVO WASAPI"};
            thread.SetApartmentState(ApartmentState.MTA);
            thread.Start();
        }
    }
    public void Configure(bool enabled,bool useMic,string id){
        if(closed)return;
        choice=new(enabled,useMic,id);
        try{changed.Set();}catch(ObjectDisposedException){}
    }
    // Own all endpoint enumeration, selection and disposal on one MTA thread.
    void Manage()
    {
        var open=new Dictionary<string,Input>(StringComparer.OrdinalIgnoreCase);
        var failures=new HashSet<string>();
        bool waiting=false,noOutput=false;
        try{
            while(!closed){
                var desired=choice;
                try{
                    using var devices=new MMDeviceEnumerator();
                    Input? Open(string id,bool isMic){
                        MMDevice? device=null;
                        try{
                            device=devices.GetDevice(id);
                            if(device.State!=DeviceState.Active)return null;
                            var input=new Input(device,isMic);
                            device=null;failures.Remove(id);return input;
                        }catch(Exception e){if(failures.Add(id))Options.Log(e.ToString());return null;}
                        finally{device?.Dispose();}
                    }
                    string selected=desired.Id;
                    if(desired.Mic&&selected==""){
                        try{
                            using var def=devices.GetDefaultAudioEndpoint(DataFlow.Capture,Role.Multimedia);
                            selected=def.ID;
                        }catch{selected="";}
                    }
                    if(mic is {} old&&(!desired.Mic||selected!=old.Id||old.Failed)){
                        mic=null;old.Dispose();
                    }
                    if(desired.Mic&&mic==null&&selected!=""&&!closed)mic=Open(selected,true);
                    var current=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    if(desired.System){
                        foreach(var dev in devices.EnumerateAudioEndPoints(DataFlow.Render,DeviceState.Active)){
                            using(dev)current.Add(dev.ID);
                        }
                    }
                    foreach(var (id,input) in open.ToArray()){
                        if(current.Contains(id)&&!input.Failed)continue;
                        open.Remove(id);input.Dispose();
                    }
                    foreach(var id in current){
                        if(closed||choice!=desired)break;
                        if(!open.ContainsKey(id)&&Open(id,false) is {} source)open[id]=source;
                    }
                    outputs=open.Values.ToArray();
                    failures.Remove("enumerator");
                }catch(Exception e){if(failures.Add("enumerator"))Options.Log(e.ToString());}
                if(closed)break;
                if(choice!=desired)continue;
                bool need=desired.Mic&&!MicReady;
                if(need&&!waiting)warn(L.T("NoMic"));
                if(!need&&waiting&&desired.Mic)warn(L.T("MicBack"));
                waiting=need;
                bool missing=desired.System&&outputs.Length==0;
                if(missing&&!noOutput)warn(L.T("NoAudio"));
                noOutput=missing;
                changed.WaitOne(1800);
            }
        }finally{
            var input=mic;mic=null;input?.Dispose();outputs=[];
            foreach(var loop in open.Values)loop.Dispose();
            changed.Dispose();
        }
    }
    public async Task Pump(Stream stream,CancellationToken cancel)
    {
        try {
            var clock=Stopwatch.StartNew();
            float[] desktop=new float[Count],voice=new float[Count],data=new float[Count*2];
            byte[] bytes=new byte[data.Length*4];
            var filter=new NoiseSuppressor();
#if SELFTEST
            var noise=new Random(71);
#endif
            long tick=0;
            while(!cancel.IsCancellationRequested&&!closed){
                int delay=(int)(tick*Step-clock.ElapsedMilliseconds);
                if(delay>0) await Task.Delay(delay,cancel).ConfigureAwait(false);
                var desired=choice;
                Array.Clear(desktop);Array.Clear(voice);
                if(desired.System)foreach(var loop in outputs)loop.Add(desktop);
                Input? source=null;
                if(desired.Mic&&mic is {Failed:false} input&&(desired.Id==""||input.Id==desired.Id)){
                    source=input;
                    input.Add(voice);
                }
                object? identity=source;
#if SELFTEST
                if(test)identity=this;
                if(test)for(int i=0;i<Count;i+=2){
                    double x=(tick*Count+i)*Math.PI/Rate;
                    desktop[i]=desktop[i+1]=(float)(.08*Math.Sin(x*440)+.08*Math.Sin(x*660));
                    voice[i]=voice[i+1]=(float)(.08*Math.Sin(x*880)+.04*(noise.NextDouble()-.5));
                }
#endif
                filter.Apply(voice,identity,SuppressNoise);
                for(int i=0;i<Count;i+=2){
                    data[2*i]=Math.Clamp(desktop[i],-1f,1f);
                    data[2*i+1]=Math.Clamp(desktop[i+1],-1f,1f);
                    data[2*i+2]=Math.Clamp(voice[i],-1f,1f);
                    data[2*i+3]=Math.Clamp(voice[i+1],-1f,1f);
                }
                Buffer.BlockCopy(data,0,bytes,0,bytes.Length);
                await stream.WriteAsync(bytes.AsMemory(),cancel).ConfigureAwait(false);
                tick++;
            }
        }catch(Exception e) when (cancel.IsCancellationRequested||e is IOException or ObjectDisposedException){}
        catch(Exception e){Options.Log(e.ToString());}
        finally{try{stream.Close();}catch{}}
    }
    public void Dispose(){
        if(closed)return;
        closed=true;
        if(thread==null){changed.Dispose();return;}
        try{changed.Set();}catch(ObjectDisposedException){}
        if(thread!=Thread.CurrentThread)thread.Join(2500);
    }
}
