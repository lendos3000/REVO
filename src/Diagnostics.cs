namespace Revo;
internal static class Diagnostics
{
    // Opt-in diagnostic build only. Discard PCM, record numerical levels only.
    internal static async Task ProbeOutput(string path)
    {
        using var cts=new CancellationTokenSource(5500);
        using var sound=new Sound(Options.Log);
        sound.Configure(true,false,"");
        var pump=sound.Pump(Stream.Null,cts.Token);
        var lines=new List<string>();
        for(int i=0;i<10;i++){
            await Task.Delay(500);
            lines.Add($"{i} app={sound.MixReady} devices={sound.OutputCount} mic={sound.MicReady} appTone={sound.AppTone:F6} deviceTone={sound.DeviceTone:F6} selectedTone={sound.SelectedTone:F6}");
        }
        cts.Cancel();
        await pump;
        sound.Configure(false,false,"");
        File.WriteAllLines(Path.Combine(path,"levels.txt"),lines);
    }
    internal static void CheckRouting(string path)
    {
        static void Check(bool ok,string msg){if(!ok)throw new InvalidOperationException(msg);}
        var router=new AudioRouter();
        Check(!router.Select(true,.2f,true,.2f,0),"Duplicate streams");
        Check(router.Select(false,0,true,.2f,20),"Primary lost");
        Check(!router.Select(true,.2f,false,0,40),"Endpoint lost");
        int retries=0;
        for(int i=1;i<=180;i++){
            var fallback=router.Select(true,0,true,.2f,i*20);
            Check(i<6||fallback,"Silent primary");
            if(router.RestartMix)retries++;
        }
        Check(retries==1,"Restart count");
        for(int i=0;i<52;i++)router.Select(true,.25f,true,.2f,4000+i*20);
        Check(!router.Select(true,.25f,true,.2f,5100),"Recovered primary");
        for(int i=0;i<1000;i++){
            router.Select(true,0,true,0,5200+i*20);
            Check(!router.RestartMix,"Restart on silence");
        }
        router=new AudioRouter();
        for(int i=0;i<30;i++)Check(router.Select(true,.00012f,true,.15f,i*20)==(i>=7),"Quiet stalled mix");
        for(int i=0;i<60;i++)router.Select(true,.1f,true,.15f,600+i*20);
        Check(!router.Select(true,.1f,true,.15f,1850),"Failed to recover after faint mix");
        var pin=new PlaybackRoute(true,"HeadSet");
        Check(!pin.All&&pin.Allows("headset")&&!pin.Allows("speakers"),"Pinned output");
        Check(!new PlaybackRoute(false,"").Allows("speakers"),"Muted output leaked");
        Check(!new Options().SeparateTracks,"Single track must be default");
        var calls=new List<string?>();
        var watcher=new EndpointNotifications(calls.Add);
        watcher.OnPropertyValueChanged("headset",default);
        watcher.OnPropertyValueChanged("headset",NAudio.CoreAudioApi.PropertyKeys.PKEY_AudioEngine_DeviceFormat);
        watcher.OnDeviceRemoved("speakers");
        Check(calls.SequenceEqual(new[]{"headset","speakers"}),"Wrong device restart");
        using(var enumerator=new NAudio.CoreAudioApi.MMDeviceEnumerator()){
            var probe=new EndpointNotifications(_=>{});
            Marshal.ThrowExceptionForHR(enumerator.RegisterEndpointNotificationCallback(probe));
            Marshal.ThrowExceptionForHR(enumerator.UnregisterEndpointNotificationCallback(probe));
        }
        int checks=0;
        foreach(int rate in new[]{8000,16000,24000,32000,44100,48000,96000})
        foreach(int channels in new[]{1,2,4,6,8})
        for(int index=0;index<channels;index++){
            var format=new NAudio.Wave.WaveFormatExtensible(rate,32,channels);
            var buffer=new AudioQueue(format);
            var signal=new float[rate/20*channels];
            for(int i=index;i<signal.Length;i+=channels)signal[i]=.25f;
            byte[] data=new byte[signal.Length*4];
            Buffer.BlockCopy(signal,0,data,0,data.Length);
            buffer.Push(data,data.Length);
            float[] result=new float[1920];
            buffer.Add(result);
            Check(AudioRouter.Peak(result)>.05f,$"Missing {rate}/{channels}/{index}");
            if(channels==1)Check(result[1400]==result[1401],"Mono");
            checks++;
        }
        foreach(int bits in new[]{16,24,32}){
            var queue=new AudioQueue(new NAudio.Wave.WaveFormat(48000,bits,2));
            int width=bits/8;
            var bytes=new byte[1920*width];
            for(int i=0;i<1920;i+=2){
                bytes[(i+1)*width-1]=32;
                bytes[(i+2)*width-1]=192;
            }
            queue.Push(bytes,bytes.Length);
            var pcm=new float[1920];
            queue.Add(pcm);
            Check(Math.Abs(pcm[0]-.25f)<.001f&&Math.Abs(pcm[1]+.5f)<.001f,"PCM "+bits);
            Array.Clear(pcm);
            queue.Add(pcm);
            Check(AudioRouter.Peak(pcm)==0,"Underrun repeated a stale packet");
            checks++;
        }
        // Streams from two different physical devices should be added once.
        // The OS application mix is a separate alternative to this sum.
        var left=new AudioQueue(new NAudio.Wave.WaveFormat(48000,16,2));
        var right=new AudioQueue(new NAudio.Wave.WaveFormat(48000,16,2));
        var packet=new byte[3840];
        packet[1]=32;left.Push(packet,packet.Length);
        packet[1]=0;packet[3]=16;right.Push(packet,packet.Length);
        var pair=new float[1920];
        left.Add(pair);right.Add(pair);
        Check(pair[0]==.25f&&pair[1]==.125f,"Lost device in multi-output mix");
        checks++;
        File.WriteAllText(Path.Combine(path,"routing.txt"),$"PASS: {checks} channel and sample-rate cases, failover, recovery, idle and watchdog.");
    }
    // Only metadata is read from DXGI. All frames and audio are generated.
    internal static async Task CheckEncoders(string path)
    {
        Directory.CreateDirectory(path);
        string log=Path.Combine(path,"encoders.txt");
        File.WriteAllText(log,"");
        void Note(string line)=>File.AppendAllText(log,line+"\r\n");
        static void Check(bool ok,string message){if(!ok)throw new InvalidOperationException(message);}
        foreach(var m in MonitorInfo.Get())
            Note($"DXGI owner={m.Owner}, adapters={m.Adapters}, first={CapturePlan.Available(m,false).First().Label}");
        var screen=new MonitorInfo("Test",new System.Drawing.Rectangle(0,0,1920,1080),true,0,1,new IntPtr(1));
        foreach(var (id,device,codec) in new[]{
            (0x8086u,Hardware.Intel,"h264_qsv"),(0x1002u,Hardware.Amd,"h264_amf"),(0x10deu,Hardware.Nvidia,"h264_nvenc")}){
            Check(CapturePlan.Vendor(id)==device,"PCI vendor");
            var single=screen with{Owner=device,Adapters=device};
            var plans=CapturePlan.Available(single,false).ToArray();
            Check(plans[0].Device==device&&plans[0].Direct&&plans[^1].Device==Hardware.None,"Adapter order");
            Check(plans.All(p=>!p.Gpu||p.Device==device),"Probing absent hardware");
            var args=new List<string>();
            var filter=plans[1].AddInput(args,single,single.Bounds.Size,60);
            plans[1].AddEncoder(args,60,16);
            Check(args.Contains(codec)&&filter=="hwdownload,format=bgra,format=nv12","Staged input");
            var rotated=single with{Rotation=2,Handle=IntPtr.Zero};
            var dup=CapturePlan.Available(rotated,false).First();
            Check(dup.Source==InputMode.Duplication&&!dup.Direct&&dup.AddInput([],rotated,rotated.Bounds.Size,30).Contains("transpose=clock"),"Rotation");
        }
        var hybrid=screen with{Owner=Hardware.Intel,Adapters=Hardware.Intel|Hardware.Amd,Dxgi=-1};
        var routes=CapturePlan.Available(hybrid,false).ToArray();
        Check(routes[0].Device==Hardware.Intel&&routes.Any(p=>p.Device==Hardware.Amd&&!p.Direct)
            &&routes.All(p=>p.Source!=InputMode.Duplication),"Hybrid laptop");
        var pace=new CapturePace();
        foreach(var stamp in new long[]{5200,6200,7300,8200,12100,12300,12600,13600})
            Check(!pace.Behind(stamp,1),"Short stall should not throttle");
        var gradual=new CapturePace();
        Check(Enumerable.Range(0,65).Any(i=>gradual.Behind(1025L*i,1)),"Sustained drift");
        Check(CapturePace.Lower(60)==30&&CapturePace.Lower(30)==20&&CapturePace.Lower(20)==15
            &&CapturePace.Lower(15)==15,"FPS limits");

        // On a machine without Intel/AMD these real encoder attempts must
        // reject the absent devices and complete the MP4 through libx264.
        var config=new Options{Fps=60,Seconds=30,Mbps=12,Storage=path,MicOn=true,SeparateTracks=true};
        var r=new Recorder(config,hybrid,Note,Note,true,path);
        async Task Wait(Func<bool> done){
            for(int i=0;i<600&&!done()&&r.Active;i++)await Task.Delay(50);
            Check(r.Active&&done(),"Encoder did not recover");
        }
        try{
            r.StartRecord();
            await Wait(()=>r.Buffered>=5);
            Note($"1080p: {r.Encoder}, {r.EffectiveFps} FPS");
            Check(!r.Encoder.Contains("CPU")||r.EffectiveFps<=30,"CPU rate too high");
            await r.Save(Path.Combine(path,"encoders.mp4"),false,_=>{});
            int before=r.Buffered;
            r.TestCpu=true;r.TestOverload=true;
            r.BreakSyntheticInput();
            await Wait(()=>r.Buffered>=before+6&&r.EffectiveFps<=20&&!r.Reconnecting);
            Check(config.Fps==60&&r.Recording,"Lost recording or changed setting");
            Note($"Slow writer: {r.Encoder}, {r.EffectiveFps} FPS, retained {r.Buffered}s");
            await r.Save(Path.Combine(path,"adaptive-replay.mp4"),false,_=>{});
            await r.Save(Path.Combine(path,"adaptive-record.mp4"),true,_=>{});
        }finally{await r.Stop();}
        Note("PASS");
    }

    internal static async Task Reconnect(string path)
    {
        Directory.CreateDirectory(path);
        void Note(string line)=>File.AppendAllText(Path.Combine(path,"reconnect.txt"),line+"\r\n");
        static void Check(bool ok,string message){if(!ok)throw new InvalidOperationException(message);}
        var config=new Options{Fps=60,Seconds=15,Mbps=6,Storage=path,MicOn=true,SeparateTracks=true};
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
            Check(r.Status==new CaptureStatus(false,true,true),"Replay and REC, no physical mic");
            int before=r.Buffered;
            Note($"Before interruption: {before}, {r.Encoder}");
            // Writer exits with no Windows display notification (DXGI access lost).
            r.BreakSyntheticInput();
            await WaitUntil(()=>r.Buffered>=before+2);
            Check(r.Recording,"Manual recording ended");
            Note($"After writer exit: {r.Buffered}");
            r.UpdateDisplay(null);
            await WaitUntil(()=>r.Reconnecting);
            Check(r.Status==default,"Offline writer advertised live capture");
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
            config.SeparateTracks=false;
            await r.Save(Path.Combine(path,"single.mp4"),false,_=>{});
            config.SeparateTracks=true;
            await r.Save(Path.Combine(path,"manual.mp4"),true,_=>{});
            Check(!r.Recording,"Manual recording did not stop");
            Check(r.Status==new CaptureStatus(false,true,false),"REC after export");
            r.Replay(false);Check(r.Buffered==0,"Explicit reset");
            Check(r.Status==default,"Replay after explicit reset");
            r.StartRecord();
            Check(r.Status==new CaptureStatus(false,false,true),"Manual recording alone");
            await r.Save(Path.Combine(path,"only-rec.mp4"),true,_=>{});
        }finally{await r.Stop();}
        Check(!Directory.EnumerateFiles(path,"*.ts",SearchOption.AllDirectories).Any(),"Segment leak");
        Note("PASS");
    }

    // Switch sources during a single recording. Capture a test pattern only.
    internal static async Task CheckOutputs(string path)
    {
        Directory.CreateDirectory(path);
        void Note(string line)=>File.AppendAllText(Path.Combine(path,"outputs.txt"),line+"\r\n");
        var config=new Options{Fps=30,Seconds=30,Mbps=6,Storage=path,MicOn=true,OutputId="headset"};
        var screen=new MonitorInfo("Test",new System.Drawing.Rectangle(0,0,320,180),true,-1,1);
        var r=new Recorder(config,screen,Note,Note,true,path);
        try{
            r.StartRecord();
            int until=0;
            foreach(var (id,enabled,voice) in new[]{
                ("headset",true,true),("speakers",true,true),("missing",true,true),("",true,true),
                ("",false,true),("headset",true,false),("headset",true,true)}){
                config.SystemSound=enabled;config.OutputId=id;config.MicOn=voice;r.Audio();
                until+=3;
                for(int i=0;i<220&&r.Buffered<until;i++)await Task.Delay(50);
                if(!r.Recording||r.Buffered<until)throw new IOException("Recording lost during switch");
                Note($"{until}s: {id} audio={enabled} mic={voice}");
            }
            await r.Save(Path.Combine(path,"outputs-replay.mp4"),false,_=>{});
            await r.Save(Path.Combine(path,"outputs-record.mp4"),true,_=>{});
            Note("PASS");
        }finally{await r.Stop();}
    }

    // Only the null muxer, no audio devices, no saved frames.
    internal static async Task ProbeDisplays(string path)
    {
        Directory.CreateDirectory(path);
        void Note(string line)=>File.AppendAllText(Path.Combine(path,"displays.txt"),line+"\r\n");
        foreach(var m in MonitorInfo.Get().Take(2)){
            var mode=CapturePlan.Available(m,false).First();
            int fps=mode.Gpu?60:30;
            var args=new List<string>{"-hide_banner","-nostdin","-nostats","-loglevel","warning","-progress","pipe:1"};
            var filter=mode.AddInput(args,m,m.Bounds.Size,fps);
            if(filter!="")args.AddRange(["-vf",filter]);
            mode.AddEncoder(args,fps,16);
            args.AddRange(["-an","-t","3","-f","null","-"]);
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
        var options=new Options{Fps=30,Seconds=15,Mbps=6,MicOn=true};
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
