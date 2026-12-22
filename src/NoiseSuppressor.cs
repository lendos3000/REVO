using System;

namespace Revo;

/// 48 kHz stereo. No I/O, locks or Windows audio effects. One instance per pipe writer.
/// The left and right channels occupy the real and imaginary parts of one transform.
/// Identical gains at +/- k preserve the stereo image without mixing the channels.
internal sealed class NoiseSuppressor
{
    const int N=1024, Half=N/2, Hop=480;
    const float Tiny=1e-12f;
    readonly float[] wr=new float[Half],wi=new float[Half],win=new float[2*Hop];
    readonly int[] reversal=new int[N];
    readonly float[] re=new float[N],im=new float[N];
    readonly float[] past=new float[2*Hop],tail=new float[2*Hop];
    readonly float[] power=new float[Half+1],smoothed=new float[Half+1];
    readonly float[] gain=new float[Half+1],next=new float[Half+1],shape=new float[Half+1];
    float floor,opening;
    int hang;
    object? previous;

    public NoiseSuppressor()
    {
        for(int i=0;i<Half;i++){
            float phase=2*MathF.PI*i/N;
            wr[i]=MathF.Cos(phase);wi[i]=-MathF.Sin(phase);
        }
        for(int i=0;i<N;i++)reversal[i]=(reversal[i>>1]>>1)|((i&1)<<9);
        for(int i=0;i<win.Length;i++)win[i]=MathF.Sin(MathF.PI*(i+.5f)/win.Length);
        // Gently reduce DC and roll off the top octave above the speech band.
        for(int k=0;k<=Half;k++){
            float hz=k*(48000f/N);
            shape[k]=(k==0?.72f:1)*Math.Clamp((16200-hz)/5000,.06f,1);
        }
    }

    public void Apply(float[] stereo,object? source,bool enabled)
    {
        if(!enabled||source==null){previous=null;return;}
        if(!ReferenceEquals(previous,source)){
            // Never play a delayed sample from a muted or disconnected device.
            Array.Clear(past);Array.Clear(tail);Array.Clear(gain);Array.Clear(smoothed);
            floor=opening=0;hang=0;previous=source;
        }
        for(int offset=0;offset<stereo.Length;offset+=2*Hop)Frame(stereo,offset);
    }

    void Frame(float[] data,int offset)
    {
        float peak=0,energy=0;
        for(int i=0,j=0;i<Hop;i++,j+=2){
            re[i]=past[j]*win[i];im[i]=past[j+1]*win[i];
            float l=data[offset+j],r=data[offset+j+1];
            past[j]=float.IsFinite(l)?Math.Clamp(l,-1,1):0;
            past[j+1]=float.IsFinite(r)?Math.Clamp(r,-1,1):0;
            float p=past[j]*past[j]+past[j+1]*past[j+1];
            peak=MathF.Max(peak,p);energy+=p;
            re[i+Hop]=past[j]*win[Hop+i];im[i+Hop]=past[j+1]*win[Hop+i];
        }
        // Short isolated clicks in a pause. Leave normal speech attacks alone.
        if(opening<.25f&&peak*Hop>energy*100&&peak>.0001f){
            float limit=4*MathF.Sqrt(MathF.Max(0,energy-peak)/Hop);
            for(int i=0,j=0;i<Hop;i++,j+=2){
                float p=past[j]*past[j]+past[j+1]*past[j+1];
                if(p<=limit*limit)continue;
                float scale=limit/MathF.Sqrt(p);
                past[j]*=scale;past[j+1]*=scale;
                re[i+Hop]*=scale;im[i+Hop]*=scale;
            }
        }
        Array.Clear(re,Hop*2,N-Hop*2);Array.Clear(im,Hop*2,N-Hop*2);
        Transform(false);
        for(int k=0;k<=Half;k++){
            int b=(N-k)&(N-1);
            power[k]=.25f*(re[k]*re[k]+im[k]*im[k]+re[b]*re[b]+im[b]*im[b]);
        }
        EstimateGains();
        for(int k=0;k<=Half;k++){
            float g=gain[k]*shape[k];
            re[k]*=g;im[k]*=g;
            if(k!=0&&k!=Half){re[N-k]*=g;im[N-k]*=g;}
        }
        Transform(true);
        // Complementary squared sine windows reconstruct the signal with a 10 ms delay.
        for(int i=0,j=0;i<Hop;i++,j+=2){
            float a=win[i]/N,b=win[Hop+i]/N;
            data[offset+j]=re[i]*a+tail[j];data[offset+j+1]=im[i]*a+tail[j+1];
            tail[j]=re[Hop+i]*b;tail[j+1]=im[Hop+i]*b;
        }
    }

    float NoiseLevel()
    {
        // A robust lower quartile rejects speech harmonics and isolated tonal peaks.
        // Ignore missing bands on microphones resampled from lower sample rates.
        Span<float> levels=stackalloc float[24];
        int n=0;
        for(int first=30;first<318;first+=12){
            float sum=0;
            for(int j=first;j<first+12;j++)sum+=power[j];
            if(sum<Tiny)continue;
            int at=n++;
            while(at>0&&levels[at-1]>sum){levels[at]=levels[at-1];at--;}
            levels[at]=sum;
        }
        if(n<4)return Tiny;
        return MathF.Max(Tiny,levels[n/4]*(1.31f/12));
    }

    void EstimateGains()
    {
        float now=NoiseLevel();
        if(floor==0&&now>Tiny)floor=now;
        if(now>Tiny){
            // Follow decreases quickly. Cap rises so an unvoiced consonant is not
            // immediately learned as background. Broadband changes still settle.
            float rate=now<floor?.15f:(hang>0?.003f:.08f);
            floor+=rate*(MathF.Min(now,floor*4)-floor);
        }
        float noise=MathF.Max(floor,Tiny);
        float speech=0,peak=0;
        for(int k=2;k<86;k++){
            speech+=power[k];
            peak=MathF.Max(peak,(power[k-1]+power[k]+power[k+1])/3);
        }
        float evidence=MathF.Max((speech/(84*noise)-1.4f)*.8f,(peak/noise-4.5f)*.20f);
        // Preserve sibilants whose energy is above the main voice range.
        for(int first=86;first<224;first+=23){
            float band=0;
            for(int j=first;j<first+23;j++)band+=power[j];
            evidence=MathF.Max(evidence,(band/(23*noise)-1.9f)*.65f);
        }
        float target=Math.Clamp(evidence,0,1);
        if(target>.65f)hang=11;
        else if(hang>0){hang--;target=MathF.Max(target,.84f);}
        // A soft pause gate further attenuates stationary noise between words.
        opening+= (target-opening)*(target>opening?.95f:.19f);
        float gate=.13f+.87f*opening;
        for(int k=0;k<=Half;k++){
            float local=(power[k]*2+power[Math.Max(0,k-1)]+power[Math.Min(Half,k+1)])*.25f;
            float smooth=smoothed[k]+(local-smoothed[k])*(local>smoothed[k]?.53f:.30f);
            smoothed[k]=smooth;
            float excess=MathF.Max(0,smooth-1.6f*noise);
            float snrGain=excess/(excess+2.35f*noise);
            // Fast attack for strong harmonics followed by a gentler release.
            next[k]=MathF.Max(.095f,snrGain)*gate;
        }
        for(int k=0;k<=Half;k++){
            float g=(next[Math.Max(0,k-1)]+next[k]*2+next[Math.Min(Half,k+1)])*.25f;
            gain[k]+=(g-gain[k])*(g>gain[k]?.88f:.45f);
        }
    }

    void Transform(bool inverse)
    {
        for(int i=1;i<N;i++){
            int j=reversal[i];
            if(j<=i)continue;
            (re[i],re[j])=(re[j],re[i]);(im[i],im[j])=(im[j],im[i]);
        }
        for(int width=2;width<=N;width*=2){
            int half=width/2,stride=N/width;
            for(int lo=0;lo<N;lo+=width){
                for(int a=lo,t=0;a<lo+half;a++,t+=stride){
                    int b=a+half;
                    float c=wr[t],s=inverse?-wi[t]:wi[t];
                    float x=re[b]*c-im[b]*s,y=re[b]*s+im[b]*c;
                    re[b]=re[a]-x;im[b]=im[a]-y;
                    re[a]+=x;im[a]+=y;
                }
            }
        }
    }
}
