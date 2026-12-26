using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Revo;
internal partial class Overlay
{
    static void Check(bool ok,string message){if(!ok)throw new InvalidOperationException(message);}
    void CheckPalette(string dir,Action<string> draw)
    {
        var choices=Swatches.Children.OfType<RadioButton>().ToArray();
        void Choose(RadioButton b){
            PaletteButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            b.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            Check(Palette.Visibility==Visibility.Collapsed&&options.Theme==(string)b.Tag&&b.IsChecked==true,"Theme selection");
        }
        Check(choices.Length==18&&options.Theme=="Green","Default theme");
        var accents=new HashSet<Color>();
        foreach(var b in choices){
            Choose(b);
            Check(BufferClock.Foreground==neon&&OutputButton.Foreground==neon&&MicButton.Foreground==red,"Theme bindings");
            accents.Add(neon.Color);
        }
        Check(accents.Count==choices.Length,"Duplicate accent");
        Choose(choices.Single(b=>(string)b.Tag=="Pink"));
        draw("ru-pink");
        PaletteButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        draw("ru-palette");
        ShowPage(PrefsPanel);
        Check(Palette.Visibility==Visibility.Collapsed&&PaletteButton.Visibility==Visibility.Collapsed,"Palette navigation");
        draw("ru-pink-settings");ShowPage(MainPanel);
        var home=Options.Home;
        var storage=options.Storage;
        try{
            Options.Home=Path.Combine(dir,"theme-"+Guid.NewGuid().ToString("N"));
            options.Storage=Path.GetFullPath(dir);
            options.Write();
            var saved=Options.Read();
            Check(saved.Theme=="Pink"&&saved.Replay&&saved.Language=="ru","Theme persistence");
        }finally{Options.Home=home;options.Storage=storage;}
        Choose(choices[0]);
        File.WriteAllText(Path.Combine(dir,"palette.txt"),"PASS: 18 colors, selection, controls, navigation, settings round trip");
    }

    internal async Task CheckOverlay(string dir)
    {
        // Denied activation, transient blur, child dialogs, outside clicks and Alt+Tab.
        var f=new PanelFocus(1,0);
        Check(!f.ShouldHide(500,1,false,false,false),"Game retained focus");
        Check(f.ShouldHide(520,1,false,false,true),"Click in game");
        f=new PanelFocus(1,0);
        Check(!f.ShouldHide(0,2,true,false,false)&&!f.ShouldHide(10,0,false,false,false)
            &&!f.ShouldHide(150,1,false,false,false)&&!f.ShouldHide(200,2,true,false,false),"Opening blur");
        Check(!f.ShouldHide(400,3,true,false,false)&&!f.ShouldHide(550,4,false,true,true),"Owned dialog");
        Check(!f.ShouldHide(600,2,true,false,false)&&!f.ShouldHide(700,1,false,false,false)
            &&f.ShouldHide(800,1,false,false,false),"Window switch");

        // Route the actual hotkey message to an invisible preview. No global
        // shortcuts, tray icon, capture or user settings are needed here.
        options.Storage=Path.Combine(dir,"gallery");
        ShowActivated=false;IsHitTestVisible=false;Opacity=0;
        hwnd=new WindowInteropHelper(this).EnsureHandle();
        bool handled=false;
        WinProc(hwnd,0x312,1,IntPtr.Zero,ref handled);
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        Check(handled&&IsVisible&&focusTimer.IsEnabled,"Alt+Z open");
        Toggle(true);
        Check(!focusTimer.IsEnabled,"Alt+Z close");
        Present();
        Check(IsVisible&&!slidingOut&&!focusTimer.IsEnabled,"Tray reopen");
        Dismiss();

        var portrait=new System.Drawing.Rectangle(-1440,-960,1440,2560);
        Check(Native.CoversMonitor(new(-1439,-960,1439,2559),portrait,1.5),"Mixed DPI tolerance");
        Check(!Native.CoversMonitor(new(-1440,-960,1440,2488),portrait,1.5),"Maximized window");
        Check(!Native.CoversMonitor(new(0,0,1440,2560),portrait,1.5),"Other display");
        var sample=new Window{ShowActivated=false,ShowInTaskbar=false,IsHitTestVisible=false,AllowsTransparency=true,
            Opacity=0,WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,Width=200,Height=124};
        sample.Show();
        var game=new WindowInteropHelper(sample).Handle;
        var results=new List<string>();
        var strip=new RenderTargetBitmap(294*4,88*4,384,384,PixelFormats.Pbgra32);
        int column=0;
        status.Opacity=.02;
        foreach(var display in MonitorInfo.Get()){
            var area=System.Windows.Forms.Screen.AllScreens.Single(s=>s.DeviceName==display.Name).WorkingArea;
            // Exercise the transition to all three indicators on an already visible window.
            status.Update(new CaptureStatus(true,false,false),display,IntPtr.Zero);
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            foreach(int mask in new[]{7,3,6,5,1,2,4,0}){
                var next=new CaptureStatus((mask&1)!=0,(mask&2)!=0,(mask&4)!=0);
                status.Update(next,display,IntPtr.Zero);
                await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                Check(status.IsVisible==(mask!=0),"Visibility");
                if(mask==0)continue;
                var h=new WindowInteropHelper(status).Handle;
                Check(Native.GetForegroundWindow()!=h&&status.Passive(),"Window styles");
                Check(status.MicIcon.IsVisible==next.Microphone&&status.ReplayIcon.IsVisible==next.Replay
                    &&status.RecIcon.IsVisible==next.Recording,"Icon set");
                var card=status.Card;
                var scale=VisualTreeHelper.GetDpi(status).DpiScaleX;
                int count=System.Numerics.BitOperations.PopCount((uint)mask);
                string size=$"Mask {mask} at {scale:P0}, card {card.ActualWidth} x {card.ActualHeight}, window {status.ActualWidth} x {status.ActualHeight}";
                Check(Math.Abs(card.ActualWidth-24)<=2&&Math.Abs(card.ActualHeight-4-20*count)<=2,"Card size: "+size);
                var corner=card.PointToScreen(new Point(card.ActualWidth,card.ActualHeight));
                Check(Math.Abs(area.Right-corner.X-18*scale)<=2&&Math.Abs(area.Bottom-corner.Y-18*scale)<=2,$"Work area: {size}, {area} {corner}");
                var pt=card.PointToScreen(new Point(12,12));
                Check(Native.WindowFromPoint(new((int)pt.X,(int)pt.Y))!=h,"Click-through");
                if(mask==7){
                    var bounds=display.Bounds;
                    async Task<double> Move(int height,bool full){
                        Native.SetWindowPos(game,IntPtr.Zero,bounds.X,bounds.Y,bounds.Width,height,0x14);
                        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                        status.Update(next,display,game);
                        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                        var p=card.PointToScreen(new Point(card.ActualWidth,card.ActualHeight));
                        var target=full?bounds:area;
                        double gap=target.Bottom-p.Y;
                        Check(Math.Abs(target.Right-p.X-18*scale)<=2&&Math.Abs(gap-(full?10:18)*scale)<=2,
                            $"Fullscreen={full}, {target}, {p}, {size}");
                        return gap;
                    }
                    await Move(bounds.Height-120,false);
                    var lower=await Move(bounds.Height,true);
                    var upper=await Move(bounds.Height-120,false);
                    results.Add($"Display {display.Number}: {scale:P0}, desktop {upper}px above work area, fullscreen {lower}px above bottom");
                }
                if(column<7){
                    var visual=new DrawingVisual();
                    using(var dc=visual.RenderOpen()){
                        if(column==0)dc.DrawRectangle(new LinearGradientBrush(Color.FromRgb(22,33,34),Color.FromRgb(6,11,15),35),null,new Rect(0,0,294,88));
                        var box=new Rect(-4,-4,card.ActualWidth+8,card.ActualHeight+8);
                        var brush=new VisualBrush(card){ViewboxUnits=BrushMappingMode.Absolute,Viewbox=box};
                        dc.DrawRectangle(brush,null,new Rect(5+42*column,72-card.ActualHeight,box.Width,box.Height));
                    }
                    strip.Render(visual);column++;
                }
            }
        }
        sample.Close();status.Close();
        var image=new PngBitmapEncoder();image.Frames.Add(BitmapFrame.Create(strip));
        using(var file=File.Create(Path.Combine(dir,"overlay.png")))image.Save(file);
        File.WriteAllLines(Path.Combine(dir,"overlay.txt"),results.Append("PASS: 8 states, fullscreen and back, focus, topmost and click-through"));
    }

    internal async Task CheckPanel(string dir)
    {
        void Note(string line)=>File.AppendAllText(Path.Combine(dir,"ui.txt"),DateTime.Now.ToString("HH:mm:ss.fff")+" "+line+"\r\n");
        try{
            ShowActivated=false;IsHitTestVisible=false;Opacity=0;
            Start(true);
            Note($"keys {string.Join(", ",binds.Values)}. Visible in capture. Display={monitor}");
            await Task.Delay(1850);
            Note($"Ready={recorder?.Ready}, {recorder?.Encoder}");
            bool handled=false;
            WinProc(hwnd,0x312,(IntPtr)1,IntPtr.Zero,ref handled);
            await Task.Delay(95);
            Note($"Slide in={Slide.X} animations={SystemParameters.ClientAreaAnimation}");
            await Task.Delay(340);Note($"Show={IsVisible} {ActualWidth}x{ActualHeight}. buttons={RecordButton.IsEnabled}/{ReplayButton.IsEnabled}");
            Dismiss();await Task.Delay(90);
            Note($"Slide out={Slide.X}");await Task.Delay(270);
            Note($"Hidden={!IsVisible}");
            var initial=recorder;
            Languages.SelectedIndex=1;options.Write();Note($"Polish={RecordTitle.Text}/{Options.Read().Language}");
            Languages.SelectedIndex=2;options.Write();Note($"Russian={RecordTitle.Text}/{Options.Read().Language}");
            Languages.SelectedIndex=0;options.Write();Note($"English={RecordTitle.Text}/{Options.Read().Language} same recorder={initial==recorder}");
            await ToggleRecord();Note($"Start={recordingFile!=null}");
            Opacity=1;Present();
            await Task.Delay(1950);
            var pos=CanvasRoot.PointToScreen(new Point(120,40));
            Note($"Logo screen {pos.X-monitor.Bounds.X} {pos.Y-monitor.Bounds.Y} dpi {System.Windows.Media.VisualTreeHelper.GetDpi(this).DpiScaleY}");
            await Save(false);Note($"Replay={ToastText.Text}");
            await Save(true);Note($"Record={ToastText.Text}");
            Dismiss();await Task.Delay(350);
            await Snap();Note($"Screenshot={ToastText.Text}");
            await Task.Delay(1200);
            Note($"Thumbs={thumbs.Count} files={files.Count}");
            if(Screens.Items.Count>1){
                Screens.SelectedIndex=1;
                await Task.Delay(2450);
                Note($"Switched {monitor}, ready={recorder?.Ready} {recorder?.Encoder}");
                if(recorder?.Ready==true)await Save(false);
            }
            ReplaySwitch.IsChecked=false;ReplayChanged(this,new RoutedEventArgs());
            await Task.Delay(750);Note($"Stopped={recorder==null}");
            using var sound=new Sound(Note);
            sound.Configure(true,false,"");
            using var cancel=new CancellationTokenSource(650);
            await sound.Pump(Stream.Null,cancel.Token);
            Note($"Loopback checked in memory {sound.OutputCount}");
            Note("OK");
        }catch(Exception e){Note(e.ToString());}
        finally{await Quit();}
    }
}
internal partial class StatusWindow
{
    internal bool Passive(){
        const int flags=Transparent|ToolWindow|NoActivate|8; // WS_EX_TOPMOST
        return (GetWindowLong(hwnd,ExStyle)&flags)==flags;
    }
}
