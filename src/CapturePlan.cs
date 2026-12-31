using System.Drawing;

namespace Revo;

internal enum InputMode { GraphicsCapture, Duplication, Desktop, Synthetic }
[Flags]
internal enum Hardware { None=0, Nvidia=1, Intel=2, Amd=4 }
internal readonly record struct CapturePlan(InputMode Source,Hardware Device,bool Direct=false)
{
    public bool Gpu=>Device!=Hardware.None;
    public string Label {
        get{
            var encoder=Device switch{
                Hardware.Intel=>"Intel Quick Sync",
                Hardware.Amd=>"AMD AMF",
                Hardware.Nvidia=>"NVIDIA NVENC",
                _=>"H.264 · CPU"
            };
            var input=Source switch{
                InputMode.GraphicsCapture=>"WGC",InputMode.Duplication=>"DXGI",
                InputMode.Synthetic=>"test",_=>"GDI"
            };
            return encoder+" · "+input;
        }
    }

    internal static Hardware Vendor(uint id)=>id switch{
        0x8086=>Hardware.Intel,0x1002=>Hardware.Amd,0x10de=>Hardware.Nvidia,_=>Hardware.None
    };

    static IEnumerable<Hardware> Devices(MonitorInfo screen)
    {
        if(screen.Owner!=Hardware.None)yield return screen.Owner;
        // DXGI can be unavailable in remote sessions. Probe instead of assuming NVIDIA.
        var known=screen.Adapters|screen.Owner;
        foreach(var device in new[]{Hardware.Nvidia,Hardware.Intel,Hardware.Amd})
            if(device!=screen.Owner&&(known==Hardware.None||(known&device)!=0))yield return device;
    }

    public static IEnumerable<CapturePlan> Available(MonitorInfo screen,bool test)
    {
        var devices=Devices(screen).ToArray();
        if(test){
            foreach(var device in devices)yield return new(InputMode.Synthetic,device);
            yield return new(InputMode.Synthetic,Hardware.None);
            yield break;
        }
        foreach(var source in new[]{InputMode.GraphicsCapture,InputMode.Duplication}){
            if(source==InputMode.GraphicsCapture&&screen.Handle==IntPtr.Zero)continue;
            if(source==InputMode.Duplication&&screen.Dxgi<0)continue;
            foreach(var device in devices){
                // Only pass native textures to a compatible adapter. The staged
                // path also covers older drivers and hybrid graphics machines.
                if((screen.Owner==device||screen.Owner==Hardware.None)&&
                    (source!=InputMode.Duplication||screen.Rotation<=1))
                    yield return new(source,device,true);
                yield return new(source,device);
            }
        }
        foreach(var device in devices)yield return new(InputMode.Desktop,device);
        if(screen.Handle!=IntPtr.Zero)yield return new(InputMode.GraphicsCapture,Hardware.None);
        if(screen.Dxgi>=0)yield return new(InputMode.Duplication,Hardware.None);
        yield return new(InputMode.Desktop,Hardware.None);
    }

    string DirectFilter=>Device==Hardware.Intel
        ?"hwmap=derive_device=qsv:mode=read,format=qsv,vpp_qsv=format=nv12:async_depth=2"
        :"";

    public void AddEncoder(List<string> args,int fps,int rate)
    {
        switch(Device){
            case Hardware.Intel:
                args.AddRange(["-c:v","h264_qsv","-preset","veryfast","-async_depth","3",
                    "-look_ahead","0","-forced_idr","1","-idr_interval","0"]);
                break;
            case Hardware.Amd:
                args.AddRange(["-c:v","h264_amf","-usage","lowlatency","-quality","speed","-rc","cbr",
                    "-async_depth","4","-forced_idr","1","-header_spacing",fps.ToString()]);
                break;
            case Hardware.Nvidia:
                args.AddRange(["-c:v","h264_nvenc","-preset","p3","-tune","ll","-rc","vbr","-cq","20","-forced-idr","1","-no-scenecut","1"]);
                break;
            default:
                args.AddRange(["-c:v","libx264","-threads:v",Math.Clamp(Environment.ProcessorCount-1,1,12).ToString(),
                    "-preset","ultrafast","-tune","zerolatency","-pix_fmt","yuv420p","-sc_threshold","0"]);
                break;
        }
        // The replay exporter must be able to start on any one-second segment.
        if(Device is Hardware.Intel or Hardware.Amd)
            args.AddRange(["-force_key_frames",$"expr:gte(n,n_forced*{fps})"]);
        args.AddRange(["-b:v",rate+"M","-maxrate",rate+"M","-bufsize",(rate*2)+"M","-g",fps.ToString(),"-bf","0",
            "-r",fps.ToString(),"-fps_mode","cfr"]);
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
                if(Direct)return DirectFilter;
                return "hwdownload,format=bgra,"+(Gpu?"format=nv12":"format=yuv420p");
            case InputMode.Duplication:
                args.AddRange(["-f","lavfi","-i",$"ddagrab=output_idx={screen.Dxgi}:framerate={fps}:draw_mouse=1:dup_frames=1"]);
                var turn=screen.Rotation switch{2=>"transpose=clock",3=>"hflip,vflip",4=>"transpose=cclock",_=>""};
                if(Direct&&turn==""&&r.Width==w&&r.Height==h)return DirectFilter;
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
