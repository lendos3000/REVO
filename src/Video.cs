using System.Globalization;
using System.Text;
using System.Drawing;
using System.Drawing.Imaging;

namespace Revo;
internal static class Video
{
    internal static readonly string Exe=Path.Combine(AppContext.BaseDirectory,"engine","ffmpeg.exe");
    public static Process Spawn(IEnumerable<string> args,string cwd,bool pipe=false)
    {
        var info=new ProcessStartInfo(Exe){
            WorkingDirectory=cwd, UseShellExecute=false, CreateNoWindow=true, RedirectStandardOutput=true,
            RedirectStandardError=true,RedirectStandardInput=pipe, StandardErrorEncoding=Encoding.UTF8
        };
        foreach(string arg in args) info.ArgumentList.Add(arg);
        return Process.Start(info)??throw new IOException(L.T("NoFfmpeg"));
    }
    public static void Screenshot(MonitorInfo m,string file)
    {
        var r=m.Bounds;
        using var img=new Bitmap(r.Width,r.Height,PixelFormat.Format24bppRgb);
        using(var g=Graphics.FromImage(img)) g.CopyFromScreen(r.Location,Point.Empty,r.Size,CopyPixelOperation.SourceCopy);
        img.Save(file,ImageFormat.Png);
    }

    public static async Task Export(string dir,List<Part> parts,string destination,double limit,Action<double> report,bool separateTracks=false)
    {
        if(parts.Count==0) throw new InvalidOperationException(L.T("BufferEmpty"));
        string manifest=Path.Combine(dir,Guid.NewGuid().ToString("N")+".ffconcat");
        string tmp=destination+".part";
        var list=new StringBuilder("ffconcat version 1.0\n");
        foreach(var part in parts){
            list.Append("file ").Append(Path.GetFileName(part.Path)).Append('\n');
            list.Append("duration ").Append(part.Length.ToString("0.000000",CultureInfo.InvariantCulture)).Append('\n');
        }
        try {
            await File.WriteAllTextAsync(manifest,list.ToString(),new UTF8Encoding(false));
            var args=new List<string>{"-hide_banner","-nostdin","-loglevel","error","-nostats","-progress","pipe:1","-stats_period","0.1",
                "-f","concat","-safe","1","-i",manifest,"-map","0:v:0","-map","0:a:0","-c","copy","-bsf:a","aac_adtstoasc",
                "-metadata:s:a:0","handler_name=Mix","-disposition:a:0","default"};
            // Some players remember the last selected track or take the last stream.
            // Keep the combined track mandatory and export stems only on request.
            if(separateTracks)args.AddRange(["-map","0:a:1","-map","0:a:2",
                "-metadata:s:a:1","handler_name=System","-metadata:s:a:2","handler_name=Microphone",
                "-disposition:a:1","0","-disposition:a:2","0"]);
            double length=parts.Sum(p=>p.Length);
            if(limit>0) {
                length=Math.Min(length,limit);
                args.AddRange(["-t",Math.Max(0.1,limit-0.034).ToString("0.000",CultureInfo.InvariantCulture)]);
            }
            args.AddRange(["-movflags","+faststart","-f","mp4","-n",tmp]);
            using var proc=Spawn(args,dir);
            var errors=proc.StandardError.ReadToEndAsync();
            while(await proc.StandardOutput.ReadLineAsync() is string line) {
                if(line.StartsWith("out_time_us=") && long.TryParse(line.AsSpan(12),out long us))
                    report(.08+.89*Math.Clamp(us/1e6/Math.Max(.1,length),0,1));
            }
            await proc.WaitForExitAsync();
            var log=await errors;
            if(proc.ExitCode!=0||!File.Exists(tmp)||new FileInfo(tmp).Length<1000){
                Options.Log(log);
                throw new IOException(L.T("FailedMp4"));
            }
            File.Move(tmp,destination);
            report(1);
        } finally {Remove(manifest);Remove(tmp);}
    }

    public static async Task<(byte[] bytes,string time)> Thumbnail(string file)
    {
        using var proc=Spawn(["-nostdin","-hide_banner","-loglevel","info","-i",file,"-frames:v","1","-vf",
            "scale=240:136:force_original_aspect_ratio=decrease,pad=240:136:(ow-iw)/2:(oh-ih)/2:color=0x141815",
            "-c:v","mjpeg","-q:v","4","-f","image2pipe","pipe:1"],AppContext.BaseDirectory);
        using var mem=new MemoryStream();
        var error=proc.StandardError.ReadToEndAsync();
        using var cancel=new CancellationTokenSource(9000);
        using var kill=cancel.Token.Register(()=>{try{proc.Kill();}catch{}});
        await proc.StandardOutput.BaseStream.CopyToAsync(mem);
        await proc.WaitForExitAsync();
        var match=System.Text.RegularExpressions.Regex.Match(await error,@"Duration: (\d\d):(\d\d:\d\d)");
        string time=match.Success?(match.Groups[1].Value=="00"?"":match.Groups[1].Value+":")+match.Groups[2].Value:"";
        return (mem.ToArray(),time);
    }
    public static void Remove(string f){try{File.Delete(f);}catch{}}
    static List<Part> ReadJournal(string path)
    {
        var list=new List<Part>();
        string dir=Path.GetDirectoryName(path)!;
        foreach(string line in File.ReadLines(path)) {
            var fields=line.Split(',');
            if(fields.Length!=2||!System.Text.RegularExpressions.Regex.IsMatch(fields[0],@"^\d{8,}\.ts$"))continue;
            if(!double.TryParse(fields[1],NumberStyles.Float,CultureInfo.InvariantCulture,out double length)||length<=0||length>5) continue;
            var ts=Path.Combine(dir,fields[0]);
            if(File.Exists(ts)&&(File.GetAttributes(ts)&FileAttributes.ReparsePoint)==0)list.Add(new Part(ts,length));
        }
        return list;
    }
    internal static async Task Clean(string dir)
    {
        // Windows sometimes releases the last segment after FFmpeg exits.
        foreach(int delay in new[]{0,60,120,240,480,800}){
            if(delay>0)await Task.Delay(delay).ConfigureAwait(false);
            try {
                if(!Directory.Exists(dir)||(File.GetAttributes(dir)&FileAttributes.ReparsePoint)!=0)return;
                var protectedFiles=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach(var journal in Directory.GetFiles(dir,"*.rec")) {
                    foreach(var part in ReadJournal(journal))protectedFiles.Add(part.Path);
                }
                Exception? failure=null;
                foreach(var file in Directory.GetFiles(dir)){
                    if(protectedFiles.Contains(file))continue;
                    if(!System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileName(file),@"^(\d{8,}\.ts|[a-f0-9]{32}\.ffconcat)$"))continue;
                    try{File.Delete(file);}catch(Exception e){failure=e;}
                }
                if(failure!=null)throw failure;
                if(!Directory.EnumerateFileSystemEntries(dir).Any())Directory.Delete(dir,false);
                return;
            }catch(DirectoryNotFoundException){return;}
            catch(Exception e){if(delay==800)Options.Log("Очистка буфера: "+e.Message);}
        }
    }
    public static async Task CleanupOld(Options settings,Action<string,bool> report)
    {
        try {
            var root=Path.Combine(Options.Home,"Buffer");
            if(!Directory.Exists(root))return;
            var previous=Directory.GetDirectories(root);
            await Task.Run(async ()=>{
                foreach(var dir in previous){
                    if(!Guid.TryParseExact(Path.GetFileName(dir),"N",out _)||(File.GetAttributes(dir)&FileAttributes.ReparsePoint)!=0)continue;
                    foreach(var journal in Directory.GetFiles(dir,"*.rec")){
                        if(!Guid.TryParseExact(Path.GetFileNameWithoutExtension(journal),"N",out _))continue;
                        try{
                            var parts=ReadJournal(journal);
                            if(parts.Count>0){
                                var target=settings.Target(L.T("Recovered"),L.T("Recording"));
                                await Export(dir,parts,target,0,_=>{},settings.SeparateTracks);
                                report(L.T("RecoveredOk"),false);
                            }
                            Remove(journal);
                        }catch(Exception e){
                            Options.Log(e.ToString());report(L.T("RecoverFailed"),true);
                        }
                    }
                    await Clean(dir);
                }
            });
        }catch(Exception e){Options.Log(e.ToString());}
    }
}
internal record Part(string Path,double Length)
{
    internal int Pins;
    internal bool Recording;
    internal bool Replay;
}
internal readonly record struct CaptureStatus(bool Microphone,bool Replay,bool Recording);
// Ignore driver startup and isolated delays. Fall back only if finished
// video keeps losing time against a monotonic clock over several segments.
internal sealed class CapturePace
{
    long last=-1;
    double debt;
    int late;
    internal bool Behind(long now,double seconds)
    {
        long elapsed=now-last;
        bool first=last<0;
        last=now;
        if(first)return false;
        double delta=elapsed/1000d-seconds;
        debt=Math.Max(0,debt+Math.Min(delta,.65));
        if(debt<.05)late=0;
        else if(delta>.01)late++;
        else if(delta<-.01)late=Math.Max(0,late-1);
        // Catch gradual drift even when individual delays are smaller than a clock tick.
        return (late>=3&&debt>=1.0)||debt>=1.6;
    }
    internal static int Lower(int fps)=>fps>30?30:fps>20?20:15;
}

internal sealed class Recorder
{
    readonly Options settings;
    readonly string display;
    readonly Size canvas;
    MonitorInfo? monitor;
    CapturePlan? activePlan;
    readonly object gate=new();
    readonly CancellationTokenSource cancel=new();
    readonly List<Part> segments=new();
    readonly Action<string> warning;
    readonly Action<string> fatal;
    readonly bool synthetic;
    readonly Sound sound;
    readonly string dir;
    readonly Task worker;
    TaskCompletionSource<bool> pulse=NewPulse();
    static TaskCompletionSource<bool> NewPulse()=>new(TaskCreationOptions.RunContinuationsAsynchronously);
    Process? active;
    bool keep;
    bool manual;
    string? journal;
    bool stopping;
    int exports;
    int counter;
    int nextNumber;
    bool reconnecting;
    int fpsLimit=60;
    int activeFps;
    string? activeEncoder;
    public string Encoder {get{lock(gate)return reconnecting?L.T("Connecting"):activeEncoder??L.T("Connecting");}}
    public int EffectiveFps {get{lock(gate)return activeFps==0?settings.Fps:activeFps;}}
    int buffered;
    public int Buffered {get{lock(gate)return buffered;}}
    public bool Active {get{lock(gate)return !stopping&&!worker.IsCompleted;}}
    public bool Recording {get{lock(gate)return manual;}}
    public CaptureStatus Status {
        get{
            lock(gate){
                if(stopping||worker.IsCompleted)return default;
                // A retained buffer or an MP4 being exported is not live capture.
                // WASAPI can stay open while the video writer reconnects.
                bool video=active!=null&&!reconnecting&&counter>0;
                return new(sound.MicReady,video&&keep,video&&manual);
            }
        }
    }
    public bool Ready {get{lock(gate)return counter>0&&!stopping;}}
    public Recorder(Options options,MonitorInfo screen,Action<string> warn,Action<string> onFail,bool test=false,string? testDir=null)
    {
        settings=options;monitor=screen;canvas=screen.Bounds.Size;display=screen.Name;
        warning=warn;fatal=onFail;synthetic=test;keep=options.Replay;
        dir=Path.Combine(testDir??Path.Combine(Options.Home,"Buffer"),Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        sound=new Sound(warn,test);
        worker=Task.Run(Run);
    }
    public bool SystemReady=>sound.SystemReady;
    public float SystemLevel=>sound.SystemLevel;
    public float MicLevel=>sound.MicLevel;
    public bool MicReady=>sound.MicReady;
    public void SetNoiseSuppression(bool enabled)=>sound.SuppressNoise=enabled;
    public void Audio(){
        SetNoiseSuppression(settings.NoiseSuppression);
        sound.Configure(settings.SystemSound,settings.MicOn,settings.Microphone,settings.OutputId);
    }
    public void UpdateDisplay(MonitorInfo? target)
    {
        lock(gate){
            if(stopping||monitor==target)return;
            if(target!=null&&target.Name!=display)throw new ArgumentException("Different monitor");
            var old=monitor;
            monitor=target;
            // WGC follows resolution and orientation changes on the same handle.
            // GDI and Desktop Duplication need to reopen at the new coordinates.
            if(target!=null&&old?.Handle==target.Handle&&old.Owner==target.Owner&&old.Adapters==target.Adapters
                &&activePlan?.Source==InputMode.GraphicsCapture)return;
            if(active!=null)try{active.Kill();}catch(InvalidOperationException){}
        }
    }

    List<string> Arguments(CapturePlan plan,MonitorInfo screen,int start,int fps)
    {
        var args=new List<string>{"-nostdin","-hide_banner","-loglevel","warning","-nostats","-y",
            "-filter_threads",Math.Clamp(Environment.ProcessorCount/2,1,4).ToString(),"-filter_complex_threads","1"};
        string filter=plan.AddInput(args,screen,canvas,fps);
#if SELFTEST
        if(synthetic&&TestOverload&&fps>20){
            int index=args.IndexOf("-re");
            args[index]="-readrate";args.Insert(index+1,"0.6");
        }
#endif
        args.AddRange(["-probesize","32","-analyzeduration","0","-f","f32le","-ar","48000","-ac","4","-channel_layout","quad",
            "-i","pipe:0","-filter_complex",
            "[1:a]asplit=3[a][b][c];[a]pan=stereo|c0=c0+c2|c1=c1+c3[mix];[b]pan=stereo|c0=c0|c1=c1[system];[c]pan=stereo|c0=c2|c1=c3[mic]",
            "-map","0:v:0","-map","[mix]","-map","[system]","-map","[mic]"]);
        if(filter.Length>0) args.AddRange(["-vf",filter]);
        plan.AddEncoder(args,fps,settings.Mbps);
        args.AddRange(["-c:a","aac","-b:a","192k","-ar","48000","-shortest","-f","segment","-segment_format","mpegts",
            "-segment_time","1","-segment_list","pipe:1","-segment_list_type","csv","-segment_list_size","0",
            "-segment_start_number",start.ToString(CultureInfo.InvariantCulture),"-reset_timestamps","0","%08d.ts"]);
        return args;
    }

    public bool Reconnecting { get { lock(gate)return reconnecting; } }
#if SELFTEST
    internal volatile bool TestCpu,TestOverload;
    internal void BreakSyntheticInput(){
        lock(gate){
            if(!synthetic||active==null)throw new InvalidOperationException();
            active.Kill();
        }
    }
#endif

    double Publish(string line,CapturePlan plan,int fps)
    {
        var values=line.Split(',');
        if(values.Length<3||!int.TryParse(Path.GetFileNameWithoutExtension(values[0]),out var idx)||idx<nextNumber)return 0;
        string name=Path.Combine(dir,$"{idx:00000000}.ts");
        if(!File.Exists(name))return 0;
        double duration=double.Parse(values[2],CultureInfo.InvariantCulture)-double.Parse(values[1],CultureInfo.InvariantCulture);
        if(!double.IsFinite(duration)||duration<0.05||duration>5){Video.Remove(name);return 0;}
        lock(gate){
            // A new FFmpeg process must never overwrite a replay, a recording
            // journal entry or a segment that is currently being exported.
            nextNumber=checked(idx+1);
            if(activeEncoder!=plan.Label||activeFps!=fps||reconnecting)
                Options.Log($"Capture started: {plan}, {canvas.Width}x{canvas.Height} at {fps} FPS.");
            activeEncoder=plan.Label;
            activeFps=fps;
            reconnecting=false;
            if(manual&&journal!=null){
                File.AppendAllText(journal,Path.GetFileName(name)+","+duration.ToString("0.000000",CultureInfo.InvariantCulture)+"\n");
            }
            segments.Add(new Part(name,duration){Replay=keep,Recording=manual});
            counter++;
            Trim();
            pulse.TrySetResult(true);pulse=NewPulse();
        }
        if(counter%10==0)CheckSpace();
        return duration;
    }

    void CheckSpace()
    {
        if(new DriveInfo(Path.GetPathRoot(dir)!).AvailableFreeSpace<512L*1024*1024)
            throw new IOException(L.T("Space"));
    }

    async Task<bool> Capture(CapturePlan plan,MonitorInfo screen)
    {
        using var send=CancellationTokenSource.CreateLinkedTokenSource(cancel.Token);
        int fps=Math.Min(settings.Fps,Math.Min(fpsLimit,plan.Gpu?60:30));
        var pace=new CapturePace();
        bool reduce=false;
        Process process;
        lock(gate){
            if(stopping||screen!=monitor)return false;
            activePlan=plan;
            active=process=Video.Spawn(Arguments(plan,screen,nextNumber,fps),dir,true);
        }
        using var proc=process;
        var log=new StringBuilder();
        proc.ErrorDataReceived+=(_,e)=>{if(e.Data!=null && log.Length<4000)log.AppendLine(e.Data);};
        proc.BeginErrorReadLine();
        var audio=Task.Run(async ()=>{
            try {await sound.Pump(proc.StandardInput.BaseStream,send.Token);}
            finally {
                // A failed pipe must not leave the video encoder waiting forever.
                if(!send.IsCancellationRequested)try{if(!proc.HasExited)proc.Kill();}catch(InvalidOperationException){}
            }
        });
        bool timeout=false;
        try{
            while(!cancel.IsCancellationRequested){
                string? line;
                try{line=await proc.StandardOutput.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(10),cancel.Token);}
                catch(IOException){break;} // The writer's output pipe disappeared.
                if(line==null)break;
                var duration=Publish(line,plan,fps);
                if(fps>15&&duration>0&&pace.Behind(Environment.TickCount64,duration)){
                    fpsLimit=CapturePace.Lower(fps);
                    Options.Log($"Encoder is behind real time. Retrying {plan.Label} at {fpsLimit} FPS.");
                    reduce=true;
                    break;
                }
            }
        }catch(TimeoutException){timeout=true;}
        finally{
            send.Cancel();
            try{if(!proc.HasExited)proc.Kill();}catch(InvalidOperationException){}
            await proc.WaitForExitAsync();
            try{await audio;}catch{}
            lock(gate){
                active=null;
                activePlan=null;
                reconnecting=!stopping;
                pulse.TrySetResult(false);pulse=NewPulse();
            }
            // Only a segment reported via CSV is complete. A killed writer
            // may also have left an uncommitted file with the next index.
            Video.Remove(Path.Combine(dir,$"{nextNumber:00000000}.ts"));
        }
        if(!cancel.IsCancellationRequested&&!reduce){
            if(timeout)log.AppendLine(L.T("NoFrames"));
            Options.Log($"Capture {plan}: {proc.ExitCode}. {log}");
        }
        return reduce;
    }

    async Task Run()
    {
        try{
            Audio();
            int attempt=0,cycles=0;
            bool warned=false;
            while(!cancel.IsCancellationRequested){
                MonitorInfo? screen;
                lock(gate){screen=monitor;}
                if(!synthetic&&(screen==null||Reconnecting)){
                    var current=MonitorInfo.Get().FirstOrDefault(m=>m.Name==display);
                    lock(gate){
                        if(screen==monitor)monitor=current;
                        screen=monitor;
                    }
                }
                if(screen==null){
                    if(!warned){warning(L.T("WaitDisplay"));warned=true;}
                    await Task.Delay(600,cancel.Token);
                    continue;
                }
                var plans=CapturePlan.Available(screen,synthetic).ToArray();
#if SELFTEST
                if(synthetic&&TestCpu)plans=plans.Where(p=>!p.Gpu).ToArray();
#endif
                var plan=plans[attempt%plans.Length];
                int before=counter;
                bool reduce=await Capture(plan,screen);
                if(cancel.IsCancellationRequested)break;
                CheckSpace();
                // Reopen just the writer. Sound, replay history, recording
                // journal and any in-flight export belong to this session.
                if(reduce){
                    // Try the same encoder without changing the saved preference.
                    cycles=0;
                }else if(counter-before>=5||screen!=monitor){
                    attempt=cycles=0;
                    warned=false;
                }else if(++attempt>=plans.Length){
                    if(!warned){warning(L.T("WaitDisplay"));warned=true;}
                    attempt=0;
                    cycles=Math.Min(cycles+1,5);
                }
                await Task.Delay(cycles==0?100:cycles*600,cancel.Token);
            }
        }catch(OperationCanceledException) when(cancel.IsCancellationRequested){}
        catch(Exception e){Options.Log(e.ToString());if(!cancel.IsCancellationRequested)fatal(e.Message);}
        finally{
            try{if(active!=null&&!active.HasExited)active.Kill();}catch{}
            sound.Dispose();
            lock(gate){pulse.TrySetResult(false);}
        }
    }

    void Trim()
    {
        // The last segment before a mode switch can be shorter than a second.
        double seconds=0;
        bool full=!keep;
        for(int i=segments.Count-1;i>=0;i--){
            var item=segments[i];
            if(item.Replay){
                if(full||seconds+item.Length>settings.Seconds+0.045){item.Replay=false;full=true;}
                else seconds+=item.Length;
            }
            if(!item.Replay&&!item.Recording&&item.Pins==0){Video.Remove(item.Path);segments.RemoveAt(i);}
        }
        buffered=seconds>0?Math.Clamp((int)(seconds+0.045),1,settings.Seconds):0;
    }
    public void Replay(bool on){lock(gate){keep=on;Trim();}}
    public void StartRecord(){
        lock(gate){
            var file=Path.Combine(dir,Guid.NewGuid().ToString("N")+".rec");
            File.WriteAllText(file,"");
            journal=file;manual=true;
        }
    }
    public async Task Save(string target,bool recording,Action<double> progress)
    {
        Task<bool> next;
        lock(gate){
            if(stopping)throw new IOException(L.T("Stopped"));
            next=reconnecting&&counter>0?Task.FromResult(false):pulse.Task;
            exports++;
        }
        List<Part> chosen=new();
        bool success=false;
        try {
            progress(.025);
            try{await next.WaitAsync(TimeSpan.FromSeconds(4));}catch(TimeoutException){}
            lock(gate){
                if(recording)manual=false;
                chosen=segments.Where(s=>recording?s.Recording:s.Replay).ToList();
                foreach(var part in chosen){part.Pins++;if(recording)part.Recording=false;}
            }
            progress(.08);
            await Video.Export(dir,chosen,target,recording?0:settings.Seconds,progress,settings.SeparateTracks);
            success=true;
        }finally{
            lock(gate){
                if(recording){
                    if(success&&journal!=null)Video.Remove(journal);
                    journal=null;
                }
                if(success||!recording)foreach(var part in chosen)part.Pins--;
                exports--;Trim();
            }
        }
    }
    public async Task Stop()
    {
        lock(gate){stopping=true;cancel.Cancel();try{active?.Kill();}catch{}}
        try{await worker;}catch{}
        while(true){lock(gate){if(exports==0)break;}await Task.Delay(50);}
        await Video.Clean(dir);
    }
}
