using NAudio.CoreAudioApi;

namespace Revo;

internal sealed record Playback(string Id,string Label,bool Available=true)
{
    public override string ToString()=>Label;
    public static List<Playback> Devices()
    {
        var result=new List<Playback>{new("",L.T("AllOutputs"))};
        try{
            using var enumerator=new MMDeviceEnumerator();
            foreach(var device in enumerator.EnumerateAudioEndPoints(DataFlow.Render,DeviceState.Active)){
                using(device){
                    try{result.Add(new(device.ID,device.FriendlyName));}
                    catch(Exception ex){Options.Log(ex.Message);}
                }
            }
        }catch(Exception ex){Options.Log(ex.Message);}
        return result;
    }
}

// Empty ID is the explicit "all outputs" selection. A disappeared device
// must never silently turn into global capture or follow the Windows default.
internal readonly record struct PlaybackRoute(bool Enabled,string Id)
{
    public bool All=>Enabled&&string.IsNullOrEmpty(Id);
    public bool Allows(string id)=>Enabled&&(All||string.Equals(id,Id,StringComparison.OrdinalIgnoreCase));
}
