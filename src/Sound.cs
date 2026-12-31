using NAudio.CoreAudioApi;
using System.Threading.Channels;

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
    sealed record Choice(PlaybackRoute Route,bool Mic,string Id){
        public bool System=>Route.Enabled;
    }
    readonly Action<string> warn;
    readonly bool test;
    readonly AutoResetEvent changed=new(false);
    readonly Thread? thread;
    volatile bool closed;
    public volatile bool SuppressNoise;
    volatile Choice choice=new(new(false,""),false,"");
    volatile AudioInput[] outputs=[];
    volatile AudioInput? mic,mix;
    public volatile float SystemLevel,MicLevel;
    public bool SystemReady{
        get{
            var route=choice.Route;
            if(route.All&&mix is {Ready:true})return true;
            foreach(var input in outputs)if(route.Allows(input.Id)&&input.Ready)return true;
            return false;
        }
    }
    public bool MicReady=>choice.Mic&&mic is {Ready:true} ready&&(choice.Id==""||choice.Id==ready.Id);
#if SELFTEST
    internal int OutputCount=>outputs.Count(i=>i.Ready);
    internal long Packets=>mic is {} m?Interlocked.Read(ref m.Packets):0;
    internal volatile float AppTone,DeviceTone,SelectedTone;
    static float Tone(float[] data){
        // Amplitude of the 650 Hz probe over one 20 ms stereo block.
        double x=0,y=0;
        for(int i=0;i<data.Length;i+=2){
            double angle=i*Math.PI*650/48000;
            x+=data[i]*Math.Cos(angle);y+=data[i]*Math.Sin(angle);
        }
        return (float)(Math.Sqrt(x*x+y*y)/480);
    }
    internal bool MixReady=>mix is {Ready:true};
#endif
    public Sound(Action<string> warning,bool synthetic=false){
        warn=warning;test=synthetic;
        if(!test){
            thread=new Thread(Manage){IsBackground=true,Name="REVO audio devices"};
            thread.SetApartmentState(ApartmentState.MTA);
            thread.Start();
        }
    }
    public void Configure(bool enabled,bool useMic,string id,string outputId=""){
        if(closed)return;
        choice=new(new(enabled,outputId),useMic,id);
        try{changed.Set();}catch(ObjectDisposedException){}
    }
    void EndpointChanged(string? id)
    {
        if(closed)return;
        if(!string.IsNullOrEmpty(id)){
            foreach(var input in outputs)
                if(string.Equals(input.Id,id,StringComparison.OrdinalIgnoreCase))input.Restart();
            if(mic is {} m&&string.Equals(m.Id,id,StringComparison.OrdinalIgnoreCase))m.Restart();
        }
        try{changed.Set();}catch(ObjectDisposedException){}
    }
    void Manage()
    {
        var open=new Dictionary<string,AudioInput>(StringComparer.OrdinalIgnoreCase);
        int noInput=0,noOutput=0;
        bool errors=false;
        MMDeviceEnumerator? notifications=null;
        var watcher=new EndpointNotifications(EndpointChanged);
        bool watching=false;
        try{
            try{
                notifications=new MMDeviceEnumerator();
                Marshal.ThrowExceptionForHR(notifications.RegisterEndpointNotificationCallback(watcher));
                watching=true;
            }catch(Exception e){Options.Log($"Audio notifications unavailable, using polling: {e.Message}");}
            while(!closed){
                var desired=choice;
                if(!desired.Route.All){
                    var old=mix;mix=null;old?.Dispose();
                }else if(mix==null&&ProcessLoopback.Supported)mix=new AudioInput(AudioKind.Applications);
                if(!desired.System){
                    outputs=[];
                    foreach(var source in open.Values)source.Dispose();
                    open.Clear();
                }

                if(mic is {} prev&&(!desired.Mic||desired.Id!=""&&desired.Id!=prev.Id)){
                    mic=null;prev.Dispose();
                }
                try{
                    if(desired.Mic||desired.System){
                        using var devices=new MMDeviceEnumerator();
                        if(desired.Mic){
                            string selected=desired.Id;
                            if(selected==""){
                                try{
                                    using var def=devices.GetDefaultAudioEndpoint(DataFlow.Capture,Role.Multimedia);
                                    selected=def.ID;
                                }catch{selected="";}
                            }
                            if(mic is {} old&&selected!=old.Id){
                                mic=null;old.Dispose();
                            }
                            if(mic==null&&selected!=""&&!closed&&choice==desired)
                                mic=new AudioInput(AudioKind.Microphone,selected);
                        }
                        if(desired.System){
                            var current=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                            foreach(var device in devices.EnumerateAudioEndPoints(DataFlow.Render,DeviceState.Active)){
                                using(device){try{var id=device.ID;if(desired.Route.Allows(id))current.Add(id);}catch{}}
                            }
                            foreach(var (id,input) in open.ToArray()){
                                if(current.Contains(id))continue;
                                open.Remove(id);input.Dispose();
                            }
                            foreach(var id in current){
                                if(closed||choice!=desired)break;
                                if(!open.ContainsKey(id))open[id]=new AudioInput(AudioKind.Output,id);
                            }
                            outputs=open.Values.ToArray();
                        }
                    }
                    errors=false;
                }catch(Exception e){if(!errors)Options.Log(e.Message);errors=true;}
                if(closed)break;
                if(choice!=desired)continue;
                if(desired.Mic&&!MicReady){if(++noInput==4)warn(L.T("NoMic"));}
                else {if(noInput>=4&&desired.Mic)warn(L.T("MicBack"));noInput=0;}
                if(desired.System&&!SystemReady){if(++noOutput==4)warn(L.T("NoAudio"));}
                else noOutput=0;
                changed.WaitOne(650);
            }
        }finally{
            if(watching)try{notifications!.UnregisterEndpointNotificationCallback(watcher);}catch{}
            notifications?.Dispose();
            mic?.Dispose();mix?.Dispose();mic=mix=null;outputs=[];
            foreach(var loop in open.Values)loop.Dispose();
            changed.Dispose();
        }
    }
    // A slow encoder pipe must not stall device reads. Keep up to two seconds
    // of PCM in order, applying backpressure instead of dropping sound blocks.
    public async Task Pump(Stream stream,CancellationToken cancel)
    {
        const int capacity=2000/Step;
        using var stop=CancellationTokenSource.CreateLinkedTokenSource(cancel);
        var queue=Channel.CreateBounded<byte[]>(new BoundedChannelOptions(capacity){
            SingleReader=true,SingleWriter=true,FullMode=BoundedChannelFullMode.Wait
        });
        async Task WritePipe(){
            try{
                await foreach(var packet in queue.Reader.ReadAllAsync(stop.Token).ConfigureAwait(false))
                    await stream.WriteAsync(packet.AsMemory(),stop.Token).ConfigureAwait(false);
            }finally{stop.Cancel();}
        }
        var writer=WritePipe();
        try {
            // One extra block being written and one being filled. Reuse a
            // block only after the previous asynchronous write has completed.
            var blocks=new byte[capacity+2][];
            var clock=Stopwatch.StartNew();
            float[] desktop=new float[Count],voice=new float[Count],data=new float[Count*2];
            var token=stop.Token;
            var filter=new NoiseSuppressor();
            var router=new AudioRouter();float[] spare=new float[Count];
            PlaybackRoute previous=default;
#if SELFTEST
            var fixture=test?new SimulatedHeadset():null;
#endif
            long tick=0;
            while(!token.IsCancellationRequested&&!closed){
                int delay=(int)(tick*Step-clock.ElapsedMilliseconds);
                if(delay>0) await Task.Delay(delay,token).ConfigureAwait(false);
                var desired=choice;
                if(previous!=desired.Route){
                    previous=desired.Route;router=new AudioRouter();SystemLevel=0;
                }
                Array.Clear(desktop);Array.Clear(voice);
                object? identity=null;
#if SELFTEST
                fixture?.Fill(tick);
#endif
                if(desired.System){
                    Array.Clear(spare);
                    // Also gate reads: a stale device list may still be visible
                    // while the management thread is processing a selection.
                    var primary=desired.Route.All?mix:null;
                    bool a=primary?.Add(desktop)!=null,b=false;
                    foreach(var loop in outputs)
                        if(desired.Route.Allows(loop.Id))b|=loop.Add(spare)!=null;
#if SELFTEST
                    if(fixture!=null)fixture.Route(desired.Route,desktop,spare,out a,out b);
#endif
                    float m=AudioRouter.Peak(desktop),o=AudioRouter.Peak(spare);
#if SELFTEST
                    AppTone=Math.Max(Tone(desktop),AppTone);DeviceTone=Math.Max(Tone(spare),DeviceTone);
#endif
                    if(router.Select(a,m,b,o,Environment.TickCount64))Array.Copy(spare,desktop,Count);
                    if(router.RestartMix)primary?.Restart();
#if SELFTEST
                    SelectedTone=Math.Max(Tone(desktop),SelectedTone);
#endif
                }
                if(desired.Mic&&mic is {} input&&(desired.Id==""||input.Id==desired.Id))
                    identity=input.Add(voice);
#if SELFTEST
                if(fixture!=null&&desired.Mic)identity=fixture.Voice(voice);
#endif
                filter.Apply(voice,identity,SuppressNoise);
                SystemLevel=desired.System?Math.Max(SystemLevel*.93f,AudioRouter.Peak(desktop)):0;
                MicLevel=desired.Mic?Math.Max(MicLevel*.93f,AudioRouter.Peak(voice)):0;
                for(int i=0;i<Count;i+=2){
                    data[2*i]=Math.Clamp(desktop[i],-1f,1f);
                    data[2*i+1]=Math.Clamp(desktop[i+1],-1f,1f);
                    data[2*i+2]=Math.Clamp(voice[i],-1f,1f);
                    data[2*i+3]=Math.Clamp(voice[i+1],-1f,1f);
                }
                var bytes=blocks[tick%blocks.Length]??=new byte[data.Length*4];
                Buffer.BlockCopy(data,0,bytes,0,bytes.Length);
                await queue.Writer.WriteAsync(bytes,token).ConfigureAwait(false);
                tick++;
            }
        }catch(OperationCanceledException) when(stop.IsCancellationRequested){}
        catch(Exception e){Options.Log(e.ToString());}
        finally{
            queue.Writer.TryComplete();
            try{await writer;}
            catch(Exception e) when(cancel.IsCancellationRequested||e is IOException or ObjectDisposedException){}
            catch(Exception e){Options.Log(e.ToString());}
            try{stream.Close();}catch{}
        }
    }
    public void Dispose(){
        if(closed)return;
        closed=true;
        if(thread==null){changed.Dispose();return;}
        try{changed.Set();}catch(ObjectDisposedException){}
        if(thread!=Thread.CurrentThread)thread.Join(2500);
    }
}
