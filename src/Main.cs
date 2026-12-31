namespace Revo;
internal static class Program
{
    // A portable copy must never be closed by another installation's uninstaller.
    static EventWaitHandle? ListenForRemoval()
    {
        try {
            const string key = @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Uninstall\REVO-Lendos";
            if(Microsoft.Win32.Registry.GetValue(key,"InstallLocation",null) is string directory
                && string.Equals(Path.Combine(directory,"REVO.exe"),Environment.ProcessPath,StringComparison.OrdinalIgnoreCase))
                return new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\REVO_Lendos_RequestExit_v1");
        }catch(Exception e){Options.Log(e.Message);}
        return null;
    }

    [STAThread] public static void Main(string[] args)
    {
#if SELFTEST
        if(args.Length>1&&(args[0]=="--probe-output"||args[0]=="--check-routing")){
            Options.Home=args[1];Directory.CreateDirectory(Options.Home);
            try{
                if(args[0]=="--probe-output")Diagnostics.ProbeOutput(args[1]).GetAwaiter().GetResult();
                else Diagnostics.CheckRouting(args[1]);
            }catch(Exception e){Options.Log(e.ToString());Environment.ExitCode=1;}
            return;
        }
        if(args.Length>1&&args[0] is "--check-reconnect" or "--check-outputs" or "--check-encoders"){
            Options.Home=args[1];
            try{
                if(args[0]=="--check-encoders")Diagnostics.CheckEncoders(args[1]).GetAwaiter().GetResult();
                else if(args[0]=="--check-outputs")Diagnostics.CheckOutputs(args[1]).GetAwaiter().GetResult();
                else Diagnostics.Reconnect(args[1]).GetAwaiter().GetResult();
            }
            catch(Exception e){Options.Log(e.ToString());Environment.ExitCode=1;}
            return;
        }
        if(args.Length>1&&args[0]=="--probe-displays"){
            Options.Home=args[1];
            Diagnostics.ProbeDisplays(args[1]).GetAwaiter().GetResult();return;
        }
        bool test=args.Length>1&&args[0]=="--test";
        bool smoke=args.Length>1&&args[0]=="--smoke";
        bool render=args.Length>1&&(args[0]=="--render"||smoke);
        if(args.Length>1&&args[0]=="--check-switch"){
            Options.Home=args[1];
            Diagnostics.TestSwitch(args[1]).GetAwaiter().GetResult();return;
        }
        if(args.Length>1&&args[0]=="--soundcheck"){
            var id=Options.Read().Microphone;
            Options.Home=args[1];Directory.CreateDirectory(Options.Home);
            Diagnostics.AudioTest(id).GetAwaiter().GetResult();return;
        }
        if(smoke||test){Directory.CreateDirectory(args[1]);Options.Home=args[1];}
#endif
        try {
#if SELFTEST
            if(test){
                if(args.Contains("--export"))Diagnostics.ExportTest(args[1]).GetAwaiter().GetResult();
                else Diagnostics.Test(args[1],args.Contains("--desktop")).GetAwaiter().GetResult();
                return;
            }
#else
            const bool render=false;
#endif
            // Use the original v1 instance names so upgrades cannot duplicate capture.
            using var running=new Mutex(true,render?null:@"Local\REVO_Landos_Overlay_v1",out bool owner);
            using var request=new EventWaitHandle(false,EventResetMode.AutoReset,render?null:@"Local\REVO_Landos_Show_v1");
            if(!owner){if(!args.Contains("--startup"))request.Set();return;}
            var application=new System.Windows.Application{ShutdownMode=System.Windows.ShutdownMode.OnExplicitShutdown};
#if SELFTEST
            var panel=new Overlay(smoke?new Options{Storage=Path.Combine(args[1],"gallery"),SystemSound=false,Startup=false,MicOn=false}:render?new Options():Options.Read(),render);
            application.MainWindow=panel;
            if(render){
                application.Startup+=async (_,_)=>{
                    try{
                        if(smoke){await panel.CheckPanel(args[1]);return;}
                        await panel.Render(args[1]);
                        await panel.CheckOverlay(args[1]);
                    }catch(Exception e){File.WriteAllText(Path.Combine(args[1],"error.txt"),e.ToString());Environment.ExitCode=1;}
                    application.Shutdown();
                };
                application.Run();return;
            }
#else
            var panel=new Overlay(Options.Read());
            application.MainWindow=panel;
#endif
            application.DispatcherUnhandledException+=(_,e)=>{Options.Log(e.Exception.ToString());e.Handled=panel.IsLoaded;};
            application.SessionEnding+=(_,_)=>panel.EndSession();
            application.Startup+=(_,_)=>panel.Start(args.Contains("--startup"));
            var subscription=ThreadPool.RegisterWaitForSingleObject(request,(_,_)=>application.Dispatcher.InvokeAsync(panel.Present),null,Timeout.Infinite,false);
            using var removal=ListenForRemoval();
            var onRemoval=removal==null ? null : ThreadPool.RegisterWaitForSingleObject(removal,
                (_,_)=>application.Dispatcher.InvokeAsync(panel.ExitIfIdle),null,Timeout.Infinite,false);
            try {application.Run();}
            finally {onRemoval?.Unregister(null);subscription.Unregister(null);}
        }catch(Exception e){
            Options.Log(e.ToString());
#if SELFTEST
            if(render||test){Directory.CreateDirectory(args[1]);File.WriteAllText(Path.Combine(args[1],"error.txt"),e.ToString());return;}
#endif
            System.Windows.MessageBox.Show(L.T("LaunchError")+"\n"+e.Message,"REVO");
        }
    }
}
