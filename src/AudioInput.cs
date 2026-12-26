using NAudio.CoreAudioApi;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;

namespace Revo;

// One producer (WASAPI), one reader (encoder clock). No COM calls on the
// reader, so losing a USB device cannot block another input or the video.
internal sealed class AudioQueue
{
    readonly BufferedWaveProvider buffer;
    readonly ISampleProvider reader;
    readonly float[] samples;
    readonly int channels;
    long lastRead,lastSignal=Environment.TickCount64;
    internal bool UnexpectedSilence(long now)=>now-Interlocked.Read(ref lastRead)<400&&now-Interlocked.Read(ref lastSignal)>1100;
    public AudioQueue(WaveFormat format)
    {
        channels=format.Channels;
        if(channels<1||channels>64||format.SampleRate<8000)throw new NotSupportedException("Audio format");
        if(format is WaveFormatExtensible ext){
            if(ext.SubFormat==new Guid("00000003-0000-0010-8000-00aa00389b71")&&ext.BitsPerSample==32)
                format=WaveFormat.CreateIeeeFloatWaveFormat(format.SampleRate,channels);
            else if(ext.SubFormat==new Guid("00000001-0000-0010-8000-00aa00389b71"))
                format=new WaveFormat(format.SampleRate,format.BitsPerSample,channels);
            else throw new NotSupportedException("Audio subtype");
        }
        buffer=new BufferedWaveProvider(format){BufferDuration=TimeSpan.FromMilliseconds(400),
            DiscardOnBufferOverflow=true,ReadFully=true};
        reader=buffer.ToSampleProvider();
        if(format.SampleRate!=48000)reader=new WdlResamplingSampleProvider(reader,48000);
        samples=new float[960*channels];
    }
    public void Push(byte[] bytes,int count)
    {
        if(buffer.BufferedDuration.TotalMilliseconds>160)buffer.ClearBuffer();
        buffer.AddSamples(bytes,0,count);
    }
    public void Add(float[] stereo)
    {
        int n=reader.Read(samples,0,samples.Length);
        long now=Environment.TickCount64;
        Interlocked.Exchange(ref lastRead,now);
        float peak=0;
        for(int i=0,k=0;i+channels<=n;i+=channels,k+=2){
            float left=samples[i],right=channels==1?left:samples[i+1];
            // Windows channel order: mono / stereo / quad / 5.0 / 5.1 / 7.1.
            // Retain rear, surround and height channels, attenuate the LFE.
            int pair=2;
            if(channels>=3&&channels!=4){
                float center=samples[i+2]*.7071f;
                left+=center;right+=center;pair=3;
                if(channels>=6){
                    float bass=samples[i+3]*.35f;
                    left+=bass;right+=bass;pair=4;
                }
            }
            for(int j=pair;j<channels;j+=2){
                if(j+1==channels){left+=samples[i+j]*.5f;right+=samples[i+j]*.5f;}
                else {left+=samples[i+j]*.7071f;right+=samples[i+j+1]*.7071f;}
            }
            if(float.IsFinite(left)){stereo[k]+=left;peak=Math.Max(peak,Math.Abs(left));}
            if(float.IsFinite(right)){stereo[k+1]+=right;peak=Math.Max(peak,Math.Abs(right));}
        }
        if(peak>AudioRouter.Threshold)Interlocked.Exchange(ref lastSignal,now);
    }
}

internal enum AudioKind { Applications, Output, Microphone }
internal sealed class AudioInput:IDisposable
{
    public readonly string Id;
    readonly AudioKind kind;
    readonly ManualResetEvent stop=new(false);
    volatile AudioQueue? current;
    volatile bool restart;
    // A microphone can open successfully without ever delivering a packet.
    // Silent frames still count. A new stream must supply its own first packet.
    long lastMicPacket=-5000;
    public bool Ready=>current!=null&&(kind!=AudioKind.Microphone||
        Environment.TickCount64-Volatile.Read(ref lastMicPacket)<1000);
    public long Packets;

    public AudioInput(AudioKind source,string id="")
    {
        kind=source;Id=id;
        var worker=new Thread(Run){IsBackground=true,Name="REVO "+source};
        worker.SetApartmentState(ApartmentState.MTA);
        worker.Start();
    }
    public object? Add(float[] destination)
    {
        var queue=current;
        if(queue==null)return null;
        try {queue.Add(destination);return queue;}
        catch(Exception e){Options.Log($"Audio reader {kind}: {e.Message}");restart=true;return null;}
    }
    public void Restart()=>restart=true;
    public void Dispose(){try{stop.Set();}catch(ObjectDisposedException){}}
    void Run()
    {
        int backoff=250;
        bool convert=false;
        long lastLog=-60000;
        try {
            while(!stop.WaitOne(0)){
                restart=false;
                long start=Environment.TickCount64;
                try {
                    Capture(convert);
                    // A planned format change needs a fresh native format immediately.
                    convert=false;backoff=250;
                }
                catch(Exception e){
                    current=null;
                    if(stop.WaitOne(0))return;
                    long now=Environment.TickCount64;
                    if(now-lastLog>=30000){
                        Options.Log($"Audio {kind}: retrying (0x{e.HResult:X8}) {e.Message}");
                        lastLog=now;
                    }
                    if(now-start>=10000)backoff=250;
                    if(kind!=AudioKind.Applications)convert=!convert;
                    if(stop.WaitOne(backoff))return;
                    backoff=Math.Min(backoff*2,4000);
                }
            }
        }finally{current=null;stop.Dispose();}
    }

    void Capture(bool convert)
    {
        bool apps=kind==AudioKind.Applications,mic=kind==AudioKind.Microphone;
        using var devices=apps?null:new MMDeviceEnumerator();
        using var device=devices?.GetDevice(Id);
        using var signal=new AutoResetEvent(false);
        using var client=apps?ProcessLoopback.Open():device!.AudioClient;
        WaveFormat format=apps||convert?new WaveFormat(48000,16,mic?1:2):client.MixFormat;
        var queue=new AudioQueue(format);
        var flags=mic?AudioClientStreamFlags.None:AudioClientStreamFlags.Loopback;
        if(apps||convert)flags|=AudioClientStreamFlags.AutoConvertPcm;
        if(apps)flags|=AudioClientStreamFlags.EventCallback;
        client.Initialize(AudioClientShareMode.Shared,flags,apps?0:800000,0,format,Guid.Empty);
        if(apps)client.SetEventHandle(signal.SafeWaitHandle.DangerousGetHandle());
        var capture=client.AudioCaptureClient;
        var waits=new WaitHandle[]{stop,signal};
        byte[] bytes=new byte[format.BlockAlign*4800];
        if(stop.WaitOne(0))return;
        client.Start();
        if(mic)Volatile.Write(ref lastMicPacket,-5000);
        current=queue;
        long packetTime=Environment.TickCount64,check=packetTime;
        int missing=0;
        try {
            while(!stop.WaitOne(0)){
                if(restart)return;
                while(capture.GetNextPacketSize()>0&&!stop.WaitOne(0)){
                    var pointer=capture.GetBuffer(out int frames,out AudioClientBufferFlags state);
                    try {
                        int count=checked(frames*format.BlockAlign);
                        if(count>bytes.Length)bytes=new byte[count];
                        if((state&AudioClientBufferFlags.Silent)!=0||pointer==IntPtr.Zero)Array.Clear(bytes,0,count);
                        else Marshal.Copy(pointer,bytes,0,count);
                        queue.Push(bytes,count);
                        if(frames>0){
                            packetTime=Environment.TickCount64;
                            if(mic)Volatile.Write(ref lastMicPacket,packetTime);
                            Interlocked.Increment(ref Packets);
                        }
                    } finally {capture.ReleaseBuffer(frames);}
                }
                long now=Environment.TickCount64;
                if(now-check>=400){
                    check=now;
                    if(mic&&now-packetTime>2600)throw new IOException("Microphone stopped sending packets");
                    // Idle loopback devices need not send packets. Only reset if the
                    // meter shows activity but the driver sends no samples or only zeroes.
                    if(!apps&&(now-packetTime>700||queue.UnexpectedSilence(now))){
                        bool playing=false;
                        try{playing=device!.AudioMeterInformation.MasterPeakValue>.001f;}catch{}
                        missing=playing?missing+1:0;
                        if(missing>=3)throw new IOException("Active endpoint returned silence");
                    } else missing=0;
                }
                if(apps)WaitHandle.WaitAny(waits,30);
                else stop.WaitOne(10);
            }
        }finally{current=null;try{client.Stop();}catch{}}
    }
}
