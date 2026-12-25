namespace Revo;

// Two independent views of the same Windows mix. Pick exactly one per block.
// Keep the selected route throughout short lulls: loopback paths can differ
// by several blocks, and adding or alternating them would cause an echo.
internal sealed class AudioRouter
{
    internal const float Threshold=.00001f;
    bool useOutputs;
    int silence=10,stableMix,missingMix,faintMix;
    long nextRetry;
    public bool RestartMix {get;private set;}
    public bool Select(bool mixReady,float mix,bool outputsReady,float outputs,long now)
    {
        RestartMix=false;
        bool a=mixReady&&mix>Threshold,b=outputsReady&&outputs>Threshold;
        // A stalled app stream can still contain low-level dither. Require
        // sustained evidence from the other route to avoid chasing transients.
        bool faint=a&&b&&mix<.003f&&outputs>.02f&&outputs>32*mix;
        faintMix=faint?Math.Min(faintMix+1,8):0;
        if(faintMix>=8)a=false;
        stableMix=a?Math.Min(stableMix+1,60):0;
        missingMix=mixReady&&!a&&b?missingMix+1:0;
        if(missingMix>=150&&now>=nextRetry){
            RestartMix=true;nextRetry=now+15000;missingMix=0;
        }
        if(!mixReady)useOutputs=true;
        else if(!outputsReady)useOutputs=false;
        else if(useOutputs){
            if(a&&(stableMix>=50||!b&&silence>=4))useOutputs=false;
        }else if(!a&&b&&(silence>=4||faintMix>=8))useOutputs=true;
        silence=(useOutputs?b:a)?0:Math.Min(silence+1,10);
        return useOutputs;
    }
    public static float Peak(float[] data){
        float peak=0;
        foreach(float sample in data)peak=Math.Max(peak,Math.Abs(sample));
        return peak;
    }
}
