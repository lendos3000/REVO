namespace Revo;
internal static class Diagnostics
{
    internal static async Task Reconnect(string path)
    {
        Directory.CreateDirectory(path);
        void Note(string line)=>File.AppendAllText(Path.Combine(path,"reconnect.txt"),line+"\r\n");
        static void Check(bool ok,string message){if(!ok)throw new InvalidOperationException(message);}
        var config=new Options{Fps=60,Seconds=15,Mbps=6,Storage=path};
        var screen=new MonitorInfo("Test",new System.Drawing.Rectangle(0,0,640,360),true,-1,1);
        var small=screen with{Bounds=new System.Drawing.Rectangle(0,0,320,240)};
        var r=new Recorder(config,screen,Note,Note,true,path);
        async Task WaitUntil(Func<bool> ready){
            for(int i=0;i<240&&!ready()&&r.Active;i++)await Task.Delay(50);
            Check(ready()&&r.Active,"Capture did not recover");
        }
        try{
            r.StartRecord();
            await WaitUntil(()=>r.Buffered>=3);
            int before=r.Buffered;
            Note($"Before interruption: {before}, {r.Encoder}");
            // Writer exits with no Windows display notification (DXGI access lost).
            r.BreakSyntheticInput();
            await WaitUntil(()=>r.Buffered>=before+2);
            Check(r.Recording,"Manual recording ended");
            Note($"After writer exit: {r.Buffered}");
            r.UpdateDisplay(null);
            await WaitUntil(()=>r.Reconnecting);
            await r.Save(Path.Combine(path,"offline.mp4"),false,_=>{});
            Check(r.Buffered>=before+2&&r.Recording,"Lost history while offline");
            r.TestCpu=true;
            r.UpdateDisplay(small);
            await WaitUntil(()=>r.Buffered>=before+5);
            Note($"After resolution change: {r.Buffered}, {r.Encoder}");
            r.TestCpu=false;
            r.UpdateDisplay(screen);
            await WaitUntil(()=>r.Buffered>=before+8);
            await r.Save(Path.Combine(path,"replay.mp4"),false,_=>{});
            Check(r.Recording&&r.Buffered>=before+8,"Replay dropped previous sections");
            Note($"After return: {r.Buffered}, {r.Encoder}");
            config.Seconds=5;r.Replay(true);
            await r.Save(Path.Combine(path,"rolling.mp4"),false,_=>{});
            Check(r.Buffered>=4&&r.Buffered<=5,"Replay limit");
            await r.Save(Path.Combine(path,"manual.mp4"),true,_=>{});
            Check(!r.Recording,"Manual recording did not stop");
            r.Replay(false);Check(r.Buffered==0,"Explicit reset");
        }finally{await r.Stop();}
        Check(!Directory.EnumerateFiles(path,"*.ts",SearchOption.AllDirectories).Any(),"Segment leak");
        Note("PASS");
    }

    // Only the null muxer, no audio devices, no saved frames.
    internal static async Task ProbeDisplays(string path)
    {
        Directory.CreateDirectory(path);
        void Note(string line)=>File.AppendAllText(Path.Combine(path,"displays.txt"),line+"\r\n");
        foreach(var m in MonitorInfo.Get().Take(2)){
            var mode=new CapturePlan(InputMode.GraphicsCapture,true);
            var args=new List<string>{"-hide_banner","-nostdin","-nostats","-loglevel","warning","-progress","pipe:1"};
            var filter=mode.AddInput(args,m,m.Bounds.Size,60);
            if(filter!="")args.AddRange(["-vf",filter]);
            args.AddRange(["-an","-c:v","h264_nvenc","-preset","p3","-tune","ll","-g","60","-bf","0","-r","60",
                "-fps_mode","cfr","-t","3","-f","null","-"]);
            using var p=Video.Spawn(args,path);
            var err=p.StandardError.ReadToEndAsync();
            var output=p.StandardOutput.ReadToEndAsync();
            using var stop=new CancellationTokenSource(4700);
            try{await p.WaitForExitAsync(stop.Token);}catch(OperationCanceledException){try{p.Kill();}catch{}await p.WaitForExitAsync();}
            Note($"{m} {mode.Label} exit={p.ExitCode} {(await output).Split('\n').LastOrDefault(s=>s.StartsWith("frame="))} {await err}");
        }
    }
    internal static async Task AudioTest(string id)
    {
        void Note(string line)=>File.AppendAllText(Path.Combine(Options.Home,"meter.txt"),line+"\r\n");
        using var s=new Sound(Note);
        using var cts=new CancellationTokenSource(19300);
        s.Configure(true,true,id);
        var pump=s.Pump(Stream.Null,cts.Token);
        bool ok=true;
        long last=0;
        for(int i=1;i<=19;i++){
            await Task.Delay(1000);
            long count=s.Packets;
            Note($"second {i} devices={s.OutputCount} ready={s.MicReady} blocks={count-last}");
            if(i>=2&&(!s.MicReady||count<=last))ok=false;
            last=count;
            if(i==6||i==13)await Task.Run(()=>s.Configure(true,true,id));
        }
        await pump;
        Note(ok?"PASS":"FAIL");
    }
    internal static async Task ExportTest(string location)
    {
        void Note(string line)=>File.AppendAllText(Path.Combine(location,"test.txt"),line+"\r\n");
        try{
            var dest=Path.Combine(location,"long.mp4");
            // The first TS includes one AAC priming frame in its CSV duration.
            var list=Enumerable.Range(5,300).Select(i=>new Part(Path.Combine(location,$"{i:00000000}.ts"),i==5?1+1024.0/48000:1)).ToList();
            double percent=0;
            await Video.Export(location,list,dest,300,v=>percent=v);
            Note($"Export 300s {percent:P0}");
            var options=new Options{Storage=location};
            var m=new MonitorInfo("test",new System.Drawing.Rectangle(0,0,320,180),true,-1,1);
            var rec=new Recorder(options,m,Note,Note,true);
            rec.StartRecord();
            await Task.Delay(3500);
            await rec.Stop();
            Note("Interrupted after "+rec.Buffered+" parts");
            await Video.CleanupOld(options,(message,err)=>Note(message));
            Note("Finished");
        }catch(Exception e){Note(e.ToString());}
    }
    internal static async Task TestSwitch(string location)
    {
        Directory.CreateDirectory(location);
        void Note(string line)=>File.AppendAllText(Path.Combine(location,"switch.txt"),line+"\r\n");
        var options=new Options{Fps=30,Seconds=15,Mbps=6};
        var screen=new MonitorInfo("Test",new System.Drawing.Rectangle(0,0,1280,720),true,-1,1);
        var r=new Recorder(options,screen,Note,Note,true,location);
        try{
            for(int i=0;i<80&&!r.Ready;i++)await Task.Delay(100);
            if(!r.Ready)throw new IOException("No video");
            r.StartRecord();
            for(int i=0;i<3;i++){
                bool on=i!=1;
                r.SetNoiseSuppression(on);
                await Task.Delay(2900);
                Note($"suppression {on}, buffered {r.Buffered}");
            }
            await r.Save(Path.Combine(location,"replay.mp4"),false,_=>{});
            await r.Save(Path.Combine(location,"record.mp4"),true,_=>{});
            Note("PASS");
        }finally{await r.Stop();}
    }
    internal static async Task Test(string location,bool real)
    {
        Directory.CreateDirectory(location);
        string log=Path.Combine(location,"test.txt");
        void Note(string message){lock(log)File.AppendAllText(log,$"{DateTime.Now:HH:mm:ss.fff} {message}\r\n");}
        try{
            Note("Mic count "+(Microphone.Get().Count-1));
            var monitors=MonitorInfo.Get().ToList();
            if(!real){
                monitors.Add(new MonitorInfo("Test3",new System.Drawing.Rectangle(0,0,1920,1080),false,-1,1));
                monitors.Add(new MonitorInfo("Test4",new System.Drawing.Rectangle(0,0,1280,720),false,-1,1));
            }
            foreach(var m in monitors){
                Note($"{m} DXGI {m.Dxgi} rotation {m.Rotation}");
                var o=new Options{Fps=60,Seconds=5,Mbps=10,MicOn=false,SystemSound=false};
                var rec=new Recorder(o,m,Note,Note,!real,location);
                try{
                    for(int i=0;i<60&&!rec.Ready&&rec.Active;i++)await Task.Delay(150);
                    Note("Ready "+rec.Ready+" "+rec.Encoder);
                    if(!rec.Ready)throw new IOException("No video");
                    rec.StartRecord();
                    await Task.Delay(real?500:4700);
                    var path=Path.Combine(location,"clip"+m.Number+".mp4");
                    await rec.Save(path,false,v=>Note($"save {v:F2}"));
                    if(!real){
                        await rec.Save(Path.Combine(location,"record"+m.Number+".mp4"),true,v=>Note($"rec {v:F2}"));
                        var thumb=await Video.Thumbnail(path);
                        Note($"Thumb {thumb.bytes.Length} {thumb.time}, segments {rec.Buffered}");
                        rec.Replay(false);Note($"Clear {rec.Buffered}");
                    }
                }finally{await rec.Stop();}
            }
            Note("OK");
        }catch(Exception e){Note(e.ToString());}
    }
}
