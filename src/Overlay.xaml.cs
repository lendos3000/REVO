using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Microsoft.Win32;
using Forms=System.Windows.Forms;

namespace Revo;
internal partial class Overlay:Window
{
    readonly Options options;
    MonitorInfo monitor;
    Recorder? recorder;
    readonly Stopwatch clock=new();
    string? recordingFile;
    readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromMilliseconds(250)};
    readonly StatusWindow status=new();
    Forms.NotifyIcon? tray;
    HwndSource? source;
    IntPtr hwnd;
    bool updating=true,busy,saving,exiting,allowClose;
    bool preview;
    bool slidingOut;
    int tick,toastNumber;
    DateTime retry;
    int failures;
    readonly int[] seconds=[15,30,60,120,180,240,300];
    readonly int[] mbps=[6,10,16,24,36];
    readonly Dictionary<int,string> binds=new();
    readonly Dictionary<int,(uint mod,uint key)> keys=new();
    readonly string mutedPath;
    readonly Brush red;
    SolidColorBrush neon=null!;
    readonly List<string> files=new();
    int page,version;
    readonly Dictionary<string,(BitmapImage img,string time)> thumbs=new();

    internal Overlay(Options config,bool demo=false)
    {
        options=config;preview=demo;
        L.Select(options.Language);
        InitializeComponent();
        L.Apply(Resources);
        Languages.ItemsSource=L.Names;
        Languages.SelectedIndex=L.Index;
        mutedPath=MicSymbol.Data.ToString(System.Globalization.CultureInfo.InvariantCulture);
        red=(Brush)FindResource("Red");
        LoadPalette();
        var monitors=MonitorInfo.Get();
        if(monitors.Length==0) throw new Exception(L.T("NoDisplay"));
        monitor=monitors.FirstOrDefault(m=>m.Name==options.Display)??monitors.FirstOrDefault(m=>m.Primary)??monitors.First();
        Screens.ItemsSource=monitors;Screens.SelectedItem=monitor;
        LoadMics();LoadOutputs();
        LoadChoices();
        NoiseToggle.IsChecked=options.NoiseSuppression;
        TrackToggle.IsChecked=options.SeparateTracks;
        SystemAudio.IsChecked=options.SystemSound;Boot.IsChecked=options.Startup;ReplaySwitch.IsChecked=options.Replay;
        RecordButton.ToolTip=L.T("Start");
        PreviewKeyDown+=(_,e)=>{
            if(e.Key!=Key.Escape)return;
            if(Palette.IsVisible)ClosePalette();
            else if(MainPanel.IsVisible)Dismiss();
            else ShowPage(MainPanel);
            e.Handled=true;
        };
        Closing+=(_,e)=>{if(!allowClose){e.Cancel=true;Dismiss();}};
        focusTimer.Tick+=(_,_)=>CheckFocus();
        Deactivated+=(_,_)=>CheckFocus();
        UpdateMic();UpdatePrefs();
        Next.IsEnabled=Prev.IsEnabled=false;
        updating=false;
    }

    void LoadChoices()
    {
        Durations.ItemsSource=seconds.Select(L.Duration).ToList();
        Durations.SelectedIndex=Array.IndexOf(seconds,options.Seconds);
        Rates.ItemsSource=mbps.Select(rate=>rate+" "+L.T("Bitrate")).ToList();
        Rates.SelectedIndex=Array.IndexOf(mbps,options.Mbps);
        Fps.ItemsSource=new[]{"30 FPS","60 FPS"};Fps.SelectedIndex=options.Fps==30?0:1;
    }
    void LanguageClick(object s,RoutedEventArgs e){Languages.Focus();Languages.IsDropDownOpen=true;}
    void LanguageChanged(object s,SelectionChangedEventArgs e)
    {
        if(updating||Languages.SelectedIndex<0)return;
        updating=true;
        try{
            options.Language=L.Codes[Languages.SelectedIndex];
            L.Select(options.Language);L.Apply(Resources);
            LoadChoices();LoadMics();UpdateMic();LoadOutputs();
            var items=Screens.ItemsSource;Screens.ItemsSource=null;Screens.ItemsSource=items;Screens.SelectedItem=monitor;
            foreach(var id in Enumerable.Range(1,4))if(!keys.ContainsKey(id)&&!(id==1&&keys.ContainsKey(10))&&binds.ContainsKey(id))binds[id]=L.T("ViaTray");
            if(binds.Count>=4)UpdateKeys();
            if(tray?.ContextMenuStrip is {} menu){
                var labels=new[]{"Open","Save","RecordStop","Shot","Folder","","Exit"};
                for(int i=0;i<labels.Length;i++)if(labels[i]!="")menu.Items[i].Text=L.T(labels[i]);
            }
            Toast.Visibility=Visibility.Collapsed;
            UpdatePrefs();RefreshControls();Write();
        }finally{updating=false;}
    }

    internal void Start(bool hidden)
    {
        hwnd=new WindowInteropHelper(this).EnsureHandle();
        source=HwndSource.FromHwnd(hwnd);
        source.AddHook(WinProc);
        // Keep the visible panel in the composited display for both video modes.
        MakeTray();
        RegisterKeys();
        _ = Video.CleanupOld(options,(message,error)=>Notice(message,error,6400));
        if(!preview&&options.Startup)try{options.ApplyStartup();}catch(Exception e){options.Startup=false;Boot.IsChecked=false;Error(e);}
        Write();
        SystemEvents.DisplaySettingsChanged+=DisplayEvent;
        SystemEvents.PowerModeChanged+=PowerEvent;
        SystemEvents.SessionSwitch+=SessionEvent;
        timer.Tick+=Tick;timer.Start();
        if(options.Replay)Begin();
        RefreshControls();
        if(!hidden)Present();
        else if(!preview&&tray!=null)tray.ShowBalloonTip(2200,"REVO",options.Replay?L.T("Active")+binds[1]:L.T("ShowKey")+binds[1],Forms.ToolTipIcon.Info);
        if(binds[1]!="Alt + Z"&&!hidden)Notice(L.T("Taken")+binds[1],false,7200);
    }
    void MakeTray()
    {
        var menu=new Forms.ContextMenuStrip();
        menu.Items.Add(L.T("Open"),null,(_,_)=>Present());
        menu.Items.Add(L.T("Save"),null,async (_,_)=>await Save(false));
        menu.Items.Add(L.T("RecordStop"),null,async (_,_)=>await ToggleRecord());
        menu.Items.Add(L.T("Shot"),null,async (_,_)=>await Snap());
        menu.Items.Add(L.T("Folder"),null,(_,_)=>OpenFolder(null!,null!));
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add(L.T("Exit"),null,async (_,_)=>await Quit());
        tray=new Forms.NotifyIcon{Icon=System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath!),Text="REVO 1.7 by Lendos",Visible=true,ContextMenuStrip=menu};
        tray.MouseClick+=(_,e)=>{if(e.Button==Forms.MouseButtons.Left)Toggle();};
    }
    void RegisterKeys()
    {
        void Bind(int id,uint key,string name){
            foreach(var pair in new (uint mod,string text)[]{(1,"Alt + "),(5,"Alt + Shift + "),(3,"Ctrl + Alt + ")}) {
                if(Native.RegisterHotKey(hwnd,id,pair.mod|0x4000,key)){
                    binds[id]=pair.text+name;keys[id]=(pair.mod,key); return;
                }
            }
            binds[id]=L.T("ViaTray");
        }
        Bind(1,90,"Z");Bind(2,0x78,"F9");Bind(3,0x79,"F10");Bind(4,0x70,"F1");UpdateKeys();
    }
    void UpdateKeys()
    {
        Shortcut.Text=binds[1];
        Shortcut.ToolTip=binds[1]=="Alt + Z"?L.T("Toggle"):L.T("Using")+binds[1];
        RecordButton.ToolTip=L.T("RecordStop")+" · "+binds[2];
        ReplayButton.ToolTip=L.T("Save")+" · "+binds[3];
        SnapButton.ToolTip=L.T("Shot")+" · "+binds[4];
        KeysInfo.Text=string.Join("\n",new[]{"Panel","RecordStop","Save","Shot"}.Select((key,i)=>L.T(key)+"   —   "+binds[i+1]));
        KeyNote.Text=binds[1]=="Alt + Z"?L.T("Escape"):L.T("Conflict");
    }
    IntPtr WinProc(IntPtr h,int msg,IntPtr wp,IntPtr lp,ref bool handled)
    {
        if(msg==0x1A)_=Dispatcher.InvokeAsync(status.Place); // WM_SETTINGCHANGE: work area.
        if(msg==0x312){
            int id=wp.ToInt32();
            handled=true;
            Dispatcher.InvokeAsync(async ()=>{
                try{
                    if(exiting)return;
                    switch(id){case 10:case 1:Toggle(true);break;case 2:await ToggleRecord();break;case 3:await Save(false);break;case 4:await Snap();break;}
                }catch(Exception e){Error(e);}
            });
        }
        return IntPtr.Zero;
    }
    int motion;
    void MovePanel(bool open)
    {
        int job=++motion;
        slidingOut=!open;
        double start=Slide.X,end=open?0:-402;
        Slide.BeginAnimation(TranslateTransform.XProperty,null);
        Slide.X=end;
        void Done(){
            if(job!=motion)return;
            if(!open){Hide();slidingOut=false;}
        }
        if(!SystemParameters.ClientAreaAnimation||Math.Abs(end-start)<.5){Done();return;}
        var animation=new DoubleAnimation(start,end,TimeSpan.FromMilliseconds((open?255:195)*Math.Clamp(Math.Abs(end-start)/402,.35,1))){
            EasingFunction=new CubicEase{EasingMode=open?EasingMode.EaseOut:EasingMode.EaseInOut},
            FillBehavior=FillBehavior.Stop
        };
        animation.Completed+=(_,_)=>Done();
        Slide.BeginAnimation(TranslateTransform.XProperty,animation,HandoffBehavior.SnapshotAndReplace);
    }
    void Dismiss(){StopWatching();Palette.Visibility=Visibility.Collapsed;if(IsVisible&&!slidingOut)MovePanel(false);}
    public void Present()=>ShowPanel(false);
    void ShowPanel(bool shortcut)
    {
        if(exiting||!Native.IsWindowEnabled(hwnd))return;
        var origin=Native.GetForegroundWindow();
        StopWatching();
        bool animate=!IsVisible||slidingOut;
        if(!IsVisible) {
            ShowPage(MainPanel);
            Slide.BeginAnimation(TranslateTransform.XProperty,null);Slide.X=-402;
            if(!IsLoaded){Opacity=0;Show();Position();Opacity=preview?0:1;}
            else{Position();Show();}
        }
        Position();if(!preview)Activate();
        if(animate)MovePanel(true);
        if(shortcut)WatchPanel(origin);
        RefreshGallery();RefreshControls();
    }
    void Position()
    {
        if(hwnd==IntPtr.Zero)return;
        var screen=Forms.Screen.AllScreens.FirstOrDefault(s=>s.DeviceName==monitor.Name);
        var r=screen?.WorkingArea??monitor.Bounds;
        double scale=Math.Min(VisualTreeHelper.GetDpi(this).DpiScaleY,Math.Min(r.Height/CanvasRoot.Height,r.Width/CanvasRoot.Width));
        int h=(int)Math.Round(CanvasRoot.Height*scale),w=(int)Math.Round(CanvasRoot.Width*scale);
        Native.SetWindowPos(hwnd,new IntPtr(-1),r.X,r.Y+(r.Height-h)/2,w,h,0x10);
    }
    void Toggle(bool shortcut=false){
        if(!Native.IsWindowEnabled(hwnd))return;
        if(IsVisible&&!slidingOut)Dismiss();else ShowPanel(shortcut);
    }
    void HideClick(object sender,RoutedEventArgs e)=>Dismiss();
    int displayChange;
    void DisplayEvent(object? s,EventArgs e)=>Dispatcher.InvokeAsync(async ()=>{
        int change=++displayChange;
        await Task.Delay(350);
        while(change==displayChange&&!exiting&&busy)await Task.Delay(100);
        if(change==displayChange&&!exiting)ReloadScreens();
    });
    void PowerEvent(object s,PowerModeChangedEventArgs e){if(e.Mode==PowerModes.Resume)DisplayEvent(null,EventArgs.Empty);}
    void SessionEvent(object s,SessionSwitchEventArgs e){if(e.Reason==SessionSwitchReason.SessionUnlock)DisplayEvent(null,EventArgs.Empty);}
    void ReloadScreens()
    {
        if(exiting||busy)return;
        try{
            var list=MonitorInfo.Get();
            // A fullscreen transition may report a new resolution, a new
            // handle, or a briefly missing output. Keep the same session.
            var target=list.FirstOrDefault(m=>m.Name==monitor.Name);
            recorder?.UpdateDisplay(target);
            status.Place();
            updating=true;Screens.ItemsSource=list;Screens.SelectedItem=target;updating=false;
            if(target==null)return;
            monitor=target;
            if(IsVisible)Position();
            if(recorder==null&&options.Replay&&!saving)Begin();
        }catch(Exception ex){Error(ex);}finally{updating=false;}
    }
    void LoadOutputs()
    {
        bool old=updating;updating=true;
        try{
            var devices=Playback.Devices();
            var selected=devices.FirstOrDefault(item=>string.Equals(item.Id,options.OutputId,StringComparison.OrdinalIgnoreCase));
            if(selected==null&&!string.IsNullOrEmpty(options.OutputId)){
                var name=string.IsNullOrWhiteSpace(options.OutputName)?"":" · "+options.OutputName;
                selected=new Playback(options.OutputId,L.T("Disconnected")+name,false);
                devices.Add(selected);
            }
            Outputs.ItemsSource=devices;
            Outputs.SelectedItem=selected??devices[0];
            Outputs.ToolTip=Outputs.SelectedItem.ToString();
        }finally{updating=old;}
        UpdateOutput();
    }
    void RefreshOutputs(object? sender,EventArgs e)=>LoadOutputs();
    void OutputChanged(object sender,SelectionChangedEventArgs e)
    {
        if(updating||Outputs.SelectedItem is not Playback item)return;
        options.OutputId=item.Id;
        options.OutputName=item.Id==""?"":item.Label;
        Outputs.ToolTip=item.Label;
        ApplyAudio();
    }
    void OutputClick(object sender,RoutedEventArgs e)
    {
        options.SystemSound=!options.SystemSound;
        SystemAudio.IsChecked=options.SystemSound;
        ApplyAudio();
    }
    void UpdateOutput()
    {
        bool enabled=options.SystemSound;
        bool waiting=enabled&&(recorder is {SystemReady:false}||Outputs.SelectedItem is Playback{Available:false});
        OutputButton.Foreground=waiting?Brushes.Goldenrod:enabled?neon:red;
        OutputButton.ToolTip=L.T(!enabled?"OutputOff":waiting?"OutputWaiting":"OutputOn");
        OutputSlash.Visibility=enabled?Visibility.Collapsed:Visibility.Visible;
        OutputBar.ScaleX=enabled&&!waiting&&recorder is {Active:true} r?MeterScale(r.SystemLevel):0;
    }
    void LoadMics()
    {
        bool old=updating;updating=true;
        var devices=Microphone.Get();
        var chosen=devices.FirstOrDefault(m=>m.Id==options.Microphone);
        if(chosen==null&&options.Microphone!=""){
            chosen=new(options.Microphone,L.T("Disconnected"));
            devices.Add(chosen);
        }
        Mics.ItemsSource=devices;Mics.SelectedItem=chosen??devices[0];
        Mics.ToolTip=Mics.SelectedItem.ToString();updating=old;
    }
    void RefreshMics(object? sender,EventArgs e){LoadMics();UpdateMic();}
    void UpdateMic()
    {
        bool waiting=options.MicOn&&recorder is {MicReady:false};
        MicButton.Foreground=waiting?Brushes.Goldenrod:options.MicOn?neon:red;
        MicSymbol.Data=Geometry.Parse(options.MicOn?"M9 4Q9 1 12 1Q15 1 15 4V12A3 3 0 0 1 9 12ZM5 10V12A7 7 0 0 0 19 12V10M12 19V23M8 23H16":mutedPath);
        MicButton.ToolTip=waiting?L.T("Reconnecting"):options.MicOn?L.T("Unmuted"):L.T("Muted");
        MicSymbol.Effect=options.MicOn&&!waiting?new System.Windows.Media.Effects.DropShadowEffect{BlurRadius=10,ShadowDepth=0,Color=neon.Color,Opacity=.8}:null;
    }
    void ApplyAudio()
    {
        try{recorder?.Audio();}catch(Exception e){Error(e);}
        UpdateMic();UpdateOutput();UpdateStatus();Write();
    }
    void MicClick(object s,RoutedEventArgs e){options.MicOn=!options.MicOn;ApplyAudio();}
    void MicChanged(object s,SelectionChangedEventArgs e)
    {
        if(updating||Mics.SelectedItem is not Microphone mic)return;
        options.Microphone=mic.Id;Mics.ToolTip=mic.Label;ApplyAudio();
    }
    void TracksClick(object sender,RoutedEventArgs e)
    {
        options.SeparateTracks=TrackToggle.IsChecked==true;
        Write();
    }
    void NoiseClick(object sender,RoutedEventArgs e)
    {
        options.NoiseSuppression=NoiseToggle.IsChecked==true;
        recorder?.SetNoiseSuppression(options.NoiseSuppression);
        Write();
    }
    void SoundClick(object sender,RoutedEventArgs e){options.SystemSound=SystemAudio.IsChecked==true;ApplyAudio();}
    void BootClick(object sender,RoutedEventArgs e){
        options.Startup=Boot.IsChecked==true;
        try{options.ApplyStartup();Write();}catch(Exception ex){options.Startup=!options.Startup;Boot.IsChecked=options.Startup;Error(ex);}
    }
    void Write(){if(!preview)try{options.Write();}catch(Exception ex){Error(ex);}}
    async void ScreenChanged(object s,SelectionChangedEventArgs e)
    {
        if(updating||busy||Screens.SelectedItem is not MonitorInfo selected||selected==monitor)return;
        if(selected.Name==monitor.Name){monitor=selected;recorder?.UpdateDisplay(selected);Position();return;}
        options.Display=selected.Name;monitor=selected;Write();
        await Restart();
        Position();_ = Dispatcher.InvokeAsync(Position,DispatcherPriority.ApplicationIdle);
    }
    async void SettingsChanged(object sender,SelectionChangedEventArgs e)
    {
        if(updating||busy||Durations.SelectedIndex<0||Fps.SelectedIndex<0||Rates.SelectedIndex<0)return;
        var rate=mbps[Rates.SelectedIndex];int fps=Fps.SelectedIndex==1?60:30;
        bool reinit=rate!=options.Mbps||fps!=options.Fps;
        options.Seconds=seconds[Durations.SelectedIndex];options.Fps=fps;options.Mbps=rate;
        Write();UpdatePrefs();
        if(reinit)await Restart();else recorder?.Replay(options.Replay);
        RefreshControls();
    }
    static double MeterScale(float level)=>level>.0001f?Math.Clamp(1+Math.Log10(level)/3,0,1):0;
    void UpdateMeters()
    {
        var running=recorder is {Active:true};
        void ShowLevel(TextBlock label,ScaleTransform bar,string name,bool enabled,bool ready,float level)
        {
            bool waiting=enabled&&running&&!ready;
            label.Text=name+(!enabled?" · "+L.T("Off"):waiting?" …":"");
            label.Foreground=waiting?Brushes.Goldenrod:(Brush)FindResource("Faint");
            label.ToolTip=waiting?L.T("Connecting"):!running?L.T("CaptureOff"):L.T("AudioHelp");
            bar.ScaleX=enabled&&running&&ready?MeterScale(level):0;
        }
        ShowLevel(SystemLabel,SystemBar,"Windows",options.SystemSound,recorder?.SystemReady==true,recorder?.SystemLevel??0);
        ShowLevel(VoiceLabel,VoiceBar,L.T("Mic"),options.MicOn,recorder?.MicReady==true,recorder?.MicLevel??0);
    }
    void UpdatePrefs()
    {
        UpdateMeters();
        Location.Text=options.Storage;Location.ToolTip=options.Storage;
        Estimate.Text=string.Format(L.T("Buffer"),(options.Mbps+.58)*options.Seconds/8,monitor.Bounds.Width,monitor.Bounds.Height);
        UpdateEncoder();
    }
    void UpdateEncoder()
    {
        int fps=recorder?.EffectiveFps??options.Fps;
        Mode.Text=fps+" FPS";
        Encoder.Text=(recorder?.Encoder??L.T("CaptureOff"))+"  ·  "+fps+" FPS";
    }
    void ChooseFolder(object sender,RoutedEventArgs e)
    {
        try{
            var picker=new OpenFolderDialog{Title=L.T("PickFolder"),Multiselect=false};
            if(Directory.Exists(options.Storage))picker.InitialDirectory=options.Storage;
            if(picker.ShowDialog(this)!=true)return;
            options.Storage=picker.FolderName;Write();UpdatePrefs();page=0;RefreshGallery();
        }catch(Exception ex){Error(ex);}
    }
    void ShowPage(StackPanel panel){
        Palette.Visibility=Visibility.Collapsed;
        PaletteButton.Visibility=panel==MainPanel?Visibility.Visible:Visibility.Collapsed;
        foreach(var p in new[]{MainPanel,PrefsPanel,AboutPanel})p.Visibility=p==panel?Visibility.Visible:Visibility.Collapsed;
        Back.Visibility=panel==MainPanel?Visibility.Collapsed:Visibility.Visible;
        UpdatePrefs();
    }
    void HomeClick(object s,RoutedEventArgs e)=>ShowPage(MainPanel);
    void SettingsClick(object s,RoutedEventArgs e)=>ShowPage(PrefsPanel.IsVisible?MainPanel:PrefsPanel);
    void AboutClick(object s,RoutedEventArgs e)=>ShowPage(AboutPanel.IsVisible?MainPanel:AboutPanel);
    void OpenFolder(object s,RoutedEventArgs e){
        try{Directory.CreateDirectory(options.Storage);Options.Open(options.Storage);Dismiss();}catch(Exception ex){Error(ex);}
    }

    void Begin()
    {
        if(recorder!=null||exiting)return;
        try{
            Recorder? created=null;
            created=new Recorder(options,monitor,
                message=>Dispatcher.InvokeAsync(()=>{if(recorder==created){Notice(message,true);UpdateMic();}}),
                message=>Dispatcher.InvokeAsync(async ()=>{if(recorder==created)await Lost(message);}));
            recorder=created;
        }catch(Exception ex){Error(ex);options.Replay=false;ReplaySwitch.IsChecked=false;}
    }
    async Task Lost(string message)
    {
        if(exiting||recorder==null)return;
        while(saving)await Task.Delay(100);
        if(recordingFile!=null)await Save(true);
        var failed=recorder;recorder=null;
        if(failed!=null)await failed.Stop();
        if(options.Replay&&failures++<3){
            retry=DateTime.UtcNow.AddSeconds(3);
            Notice(message+L.T("Retry"),true);
        }else{
            options.Replay=false;ReplaySwitch.IsChecked=false;
            Notice(message,true,7500);
        }
        RefreshControls();
    }
    async Task Restart()
    {
        if(busy||saving||recordingFile!=null||exiting)return;
        busy=true;RefreshControls();
        try{
            var old=recorder;recorder=null;
            if(old!=null)await old.Stop();
            if(options.Replay)Begin();
        }catch(Exception ex){Error(ex);}finally{busy=false;RefreshControls();}
    }
    async void ReplayChanged(object s,RoutedEventArgs e){
        if(busy||saving)return;
        options.Replay=ReplaySwitch.IsChecked==true;failures=0;
        if(recorder==null&&options.Replay)Begin();
        else if(recorder!=null){recorder.Replay(options.Replay);if(!options.Replay&&recordingFile==null)await Restart();}
        Write();RefreshControls();
    }
    void Tick(object? sender,EventArgs e)
    {
        tick++;
        UpdateStatus();
        if(PrefsPanel.IsVisible)UpdateMeters();
        if(MainPanel.IsVisible){
            if(tick%8==0&&options.SystemSound&&options.OutputId!=""&&!Outputs.IsDropDownOpen&&
                recorder is {} r&&Outputs.SelectedItem is Playback selected&&selected.Available!=r.SystemReady)
                LoadOutputs();
            else UpdateOutput();
        }
        if(retry!=default&&DateTime.UtcNow>retry&&!busy&&!saving){
            retry=default;if(recorder==null&&options.Replay)Begin();
        }
        if(tick%20==0&&binds[1]!="Alt + Z"&&Native.RegisterHotKey(hwnd,10,0x4001,90)){
            binds[1]="Alt + Z";keys[10]=(1,90);UpdateKeys();
        }
        if(tick%8==0){
            if(recorder?.Buffered>10)failures=0;
            if(MicButton.Foreground!=(options.MicOn?(recorder is {MicReady:false}?Brushes.Goldenrod:neon):red))UpdateMic();
        }
        // The tray only shows whole seconds. A visible recording blinks at 2 Hz.
        if(tick%4==0||(IsVisible&&recordingFile!=null&&tick%2==0))RefreshControls();
    }
    void UpdateStatus()=>status.Update(recorder?.Status??default,monitor);
    void RefreshControls()
    {
        UpdateStatus();
        UpdateEncoder();
        bool rec=recordingFile!=null;
        int n=recorder?.Buffered??0;
        BufferClock.Text=options.Replay?$"{n/60:00}:{n%60:00} / {options.Seconds/60:00}:{options.Seconds%60:00}":L.T("Off");
        BufferClock.Foreground=!options.Replay?(Brush)FindResource("Faint"):recorder is {Reconnecting:true}?Brushes.Goldenrod:neon;
        BufferClock.ToolTip=recorder is {Reconnecting:true}?L.T("WaitDisplay"):null;
        ReplayButton.IsEnabled=options.Replay&&!saving&&!busy&&(n>0||preview);
        ReplaySwitch.IsEnabled=!saving&&!busy;
        RecordButton.IsEnabled=!busy&&!saving;
        SnapButton.IsEnabled=!busy;
        Screens.IsEnabled=Rates.IsEnabled=Fps.IsEnabled=!rec&&!busy&&!saving;
        Durations.IsEnabled=!busy&&!saving;
        Screens.ToolTip=rec?L.T("FinishFirst"):monitor.ToString();
        RecordTitle.Visibility=rec?Visibility.Collapsed:Visibility.Visible;
        RecordClock.Visibility=rec?Visibility.Visible:Visibility.Collapsed;
        if(rec){
            var t=clock.Elapsed;
            Elapsed.Text=$"{(int)t.TotalHours:00}:{t.Minutes:00}:{t.Seconds:00}";
            Blink.Opacity=(t.Milliseconds<500)?1:.22;
        }
        if(tray!=null){
            string status=rec?L.T("Recording")+" "+Elapsed.Text:options.Replay?(n>0?L.T("Replay")+" "+BufferClock.Text:L.T("Connecting")):L.T("ReplayOff");
            string text="REVO  ·  "+status+"  ·  "+binds[1];
            if(tray.Text!=text)tray.Text=text;
        }
    }

    async void RecordClick(object s,RoutedEventArgs e)=>await ToggleRecord();
    async Task ToggleRecord()
    {
        if(busy||saving||exiting)return;
        if(recordingFile!=null){await Save(true);return;}
        try{
            var target=options.Target(Native.Game(monitor),L.T("Recording"));
            Begin();
            if(recorder==null)return;
            recorder.StartRecord();recordingFile=target;
            clock.Restart();RecSymbol.Data=Geometry.Parse("M3 3H21V21H3Z");RecSymbol.Fill=red;RecSymbol.Stroke=red;
            RefreshControls();
            if(!IsVisible)Notice(L.T("Started"));
        }catch(Exception e){Error(e);}
    }
    async void SaveClick(object s,RoutedEventArgs e)=>await Save(false);
    async Task Save(bool recording)
    {
        if(busy||saving)return;
        var active=recorder;
        if(active==null||(!recording&&(!options.Replay||active.Buffered==0))){Notice(L.T("Wait"));return;}
        if(recording&&recordingFile==null)return;
        saving=true;RefreshControls();
        if(recording)clock.Stop();
        try{
            string target=recording?recordingFile!:options.Target(Native.Game(monitor),L.T("Replay"));
            Progress(.01);
            await active.Save(target,recording,Progress);
            Notice((recording?L.T("Saved"):L.T("ReplaySaved"))+" · "+Path.GetFileName(Path.GetDirectoryName(target)));
            page=0;RefreshGallery();
        }catch(Exception ex){
            if(recording){Options.Log(ex.ToString());Notice(L.T("Failed"),true,6500);}
            else Error(ex);
        }
        finally{
            if(recording){
                recordingFile=null;RecordClock.Visibility=Visibility.Collapsed;
                RecSymbol.Data=Geometry.Parse("M4 2L22 13 4 24Z");RecSymbol.Fill=null;RecSymbol.ClearValue(System.Windows.Shapes.Shape.StrokeProperty);
            }
            saving=false;RefreshControls();_ = HideProgress();
            if(recording&&!options.Replay&&!exiting)await Restart();
        }
    }
    void Progress(double v)
    {
        if(!Dispatcher.CheckAccess()){Dispatcher.InvokeAsync(()=>Progress(v));return;}
        Saving.Visibility=Visibility.Visible;HideButton.Visibility=Visibility.Collapsed;
        var a=2*Math.PI*Math.Min(.9999,v);
        ProgressArc.Data=Geometry.Parse(FormattableString.Invariant($"M21 2 A19 19 0 {(v>.5?1:0)} 1 {21+19*Math.Sin(a):F4} {21-19*Math.Cos(a):F4}"));
        ProgressSign.Data=Geometry.Parse(v>=1?"M2 12L9 19L22 5":"M3 2H17L22 7V22H3ZM7 2V9H16V2M7 22V14H18V22");
        Saving.ToolTip=L.T("Saving")+$" · {v:P0}";
    }
    async Task HideProgress(){await Task.Delay(1500);if(!saving){Saving.Visibility=Visibility.Collapsed;HideButton.Visibility=Visibility.Visible;}}
    async void SnapClick(object s,RoutedEventArgs e)=>await Snap();
    async Task Snap()
    {
        if(busy||exiting)return;
        bool restore=IsVisible&&!slidingOut&&Native.IsWindowEnabled(hwnd);
        bool shortcut=focus!=null;
        try{
            var m=monitor;
            var path=options.Target(Native.Game(m),L.T("Snapshot"),".png");
            if(restore){StopWatching();Hide();await Task.Delay(125);}
            await Task.Run(()=>Video.Screenshot(m,path));
            if(restore)ShowPanel(shortcut);
            page=0;RefreshGallery();Notice(L.T("ShotSaved")+Path.GetFileName(Path.GetDirectoryName(path)));
        }catch(Exception ex){if(restore)ShowPanel(shortcut);Error(ex);}
    }

    void Error(Exception e){Options.Log(e.ToString());Notice(e.Message,true,6200);}
    async void Notice(string text,bool error=false,int duration=3500)
    {
        if(!Dispatcher.CheckAccess()){_ = Dispatcher.InvokeAsync(()=>Notice(text,error,duration));return;}
        int num=++toastNumber;
        if(!preview&&!IsVisible&&tray!=null)tray.ShowBalloonTip(2500,"REVO",text,error?Forms.ToolTipIcon.Warning:Forms.ToolTipIcon.Info);
        ToastText.Text=text;ToastText.Foreground=error?red:neon;Toast.Visibility=Visibility.Visible;
        await Task.Delay(duration);if(toastNumber==num)Toast.Visibility=Visibility.Collapsed;
    }

    async void ExitClick(object s,RoutedEventArgs e)=>await Quit();
    internal async void ExitIfIdle()
    {
        // A user must finish a manual recording or export before uninstalling.
        if(exiting || busy || saving || recordingFile!=null || recorder?.Recording==true)return;
        await Quit();
    }
    async Task Quit()
    {
        if(exiting)return;
        exiting=true;
        StopWatching();
        while(busy||saving)await Task.Delay(100);
        if(recordingFile!=null)await Save(true);
        timer.Stop();status.Close();SystemEvents.DisplaySettingsChanged-=DisplayEvent;SystemEvents.PowerModeChanged-=PowerEvent;SystemEvents.SessionSwitch-=SessionEvent;
        if(recorder!=null)await recorder.Stop();
        foreach(var key in keys.Keys)Native.UnregisterHotKey(hwnd,key);
        if(tray!=null){tray.Visible=false;tray.Dispose();}
        allowClose=true;Close();Application.Current.Shutdown();
    }
    public void EndSession(){if(tray!=null)tray.Visible=false; if(recorder!=null)_=recorder.Stop();}
}
