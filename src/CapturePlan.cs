using System.Drawing;

namespace Revo;

internal enum InputMode { GraphicsCapture, Duplication, Desktop, Synthetic }
internal readonly record struct CapturePlan(InputMode Source, bool Gpu)
{
    public string Label => !Gpu ? "H.264 · CPU" : Source switch {
        InputMode.GraphicsCapture => "NVIDIA NVENC · WGC",
        InputMode.Duplication => "NVIDIA NVENC · DXGI",
        InputMode.Synthetic => "NVIDIA NVENC · test",
        _ => "NVIDIA NVENC · GDI"
    };

    public static IEnumerable<CapturePlan> Available(MonitorInfo screen,bool test)
    {
        if(test){
            yield return new(InputMode.Synthetic,true);
            yield return new(InputMode.Synthetic,false);
            yield break;
        }
        if(screen.Handle!=IntPtr.Zero)yield return new(InputMode.GraphicsCapture,true);
        if(screen.Dxgi>=0)yield return new(InputMode.Duplication,true);
        if(screen.Handle!=IntPtr.Zero)yield return new(InputMode.GraphicsCapture,false);
        yield return new(InputMode.Desktop,true);
        yield return new(InputMode.Desktop,false);
    }

    // Keep a single canvas across mode changes. Fullscreen games can change the
    // display's resolution without changing which monitor the user selected.
    public string AddInput(List<string> args,MonitorInfo screen,Size canvas,int fps)
    {
        var r=screen.Bounds;
        int w=(canvas.Width+1)&~1,h=(canvas.Height+1)&~1;
        var filters=new List<string>();
        switch(Source){
            case InputMode.GraphicsCapture:
                // HMONITOR targets the display, never the active application.
                args.AddRange(["-f","lavfi","-i",
                    $"gfxcapture=hmonitor={screen.Handle.ToInt64()}:max_framerate={fps}:capture_cursor=1:width={w}:height={h}:resize_mode=scale_aspect"]);
                if(!Gpu)filters.Add("hwdownload,format=bgra,format=yuv420p");
                return string.Join(",",filters);
            case InputMode.Duplication:
                args.AddRange(["-f","lavfi","-i",$"ddagrab=output_idx={screen.Dxgi}:framerate={fps}:draw_mouse=1:dup_frames=1"]);
                var turn=screen.Rotation switch{2=>"transpose=clock",3=>"hflip,vflip",4=>"transpose=cclock",_=>""};
                if(turn==""&&r.Width==w&&r.Height==h)return "";
                filters.Add("hwdownload,format=bgra");
                if(turn!="")filters.Add(turn);
                break;
            case InputMode.Desktop:
                args.AddRange(["-f","gdigrab","-framerate",fps.ToString(),"-draw_mouse","1","-offset_x",r.X.ToString(),
                    "-offset_y",r.Y.ToString(),"-video_size",$"{r.Width}x{r.Height}","-i","desktop"]);
                break;
            case InputMode.Synthetic:
                args.AddRange(["-re","-f","lavfi","-i",$"testsrc2=size={r.Width}x{r.Height}:rate={fps}"]);
                break;
        }
        if(r.Width!=w||r.Height!=h)
            filters.Add($"scale={w}:{h}:force_original_aspect_ratio=decrease:force_divisible_by=2,pad={w}:{h}:(ow-iw)/2:(oh-ih)/2,setsar=1");
        filters.Add(Gpu?"format=nv12":"format=yuv420p");
        return string.Join(",",filters);
    }
}
