#if SELFTEST
using NAudio.Wave;
namespace Revo;

// Generate PCM at the device rate, before the actual buffering, resampling,
// routing, denoising and MP4 encoder. No Windows capture devices are opened.
internal sealed class SimulatedHeadset
{
    static readonly (int rate,int channels)[] modes=[(44100,2),(8000,1),(16000,1),(24000,1),(32000,1),(48000,2)];
    int last=-1;
    AudioQueue headset=null!,mic=null!;
    readonly AudioQueue speakers=new(new WaveFormat(48000,16,2));
    readonly Random random=new(71);
    public void Fill(long tick)
    {
        int mode=(int)(tick/20%modes.Length);
        var (rate,channels)=modes[mode];
        if(mode!=last){
            headset=new(new WaveFormat(rate,16,channels));
            mic=new(new WaveFormat(rate,16,1));
            last=mode;
        }
        Feed(headset,440,rate,channels);
        Feed(speakers,660,48000,2);
        Feed(mic,880,rate,1);
        void Feed(AudioQueue queue,int hz,int sampleRate,int count){
            var data=new short[sampleRate/50*count];
            for(int i=0;i<data.Length/count;i++){
                double phase=2*Math.PI*hz*(tick*.02+i/(double)sampleRate);
                var sample=(short)(32767*(.08*Math.Sin(phase)+(hz==880?.03*(random.NextDouble()-.5):0)));
                for(int ch=0;ch<count;ch++)data[i*count+ch]=sample;
            }
            var bytes=new byte[data.Length*2];
            Buffer.BlockCopy(data,0,bytes,0,bytes.Length);
            queue.Push(bytes,bytes.Length);
        }
    }
    public object Voice(float[] dst){mic.Add(dst);return mic;}
    public void Route(PlaybackRoute route,float[] global,float[] devices,out bool app,out bool physical)
    {
        bool hp=route.Allows("headset"),sp=route.Allows("speakers");
        physical=hp||sp;
        if(hp)headset.Add(devices);
        if(sp)speakers.Add(devices);
        // Simulate process loopback unavailable, then silent, then recovered.
        app=route.All&&last!=1;
        if(app&&last!=2)Array.Copy(devices,global,devices.Length);
    }
}
#endif
