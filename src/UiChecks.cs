using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Revo;
internal partial class Overlay
{
    internal async Task CheckOverlay(string dir)
    {
        static void Check(bool ok,string message){if(!ok)throw new InvalidOperationException(message);}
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

        var results=new List<string>();
        var strip=new RenderTargetBitmap(294*4,88*4,384,384,PixelFormats.Pbgra32);
        int column=0;
        status.Opacity=.02;
        foreach(var display in MonitorInfo.Get()){
            var area=System.Windows.Forms.Screen.AllScreens.Single(s=>s.DeviceName==display.Name).WorkingArea;
            foreach(int mask in new[]{7,3,6,5,1,2,4,0}){
                var next=new CaptureStatus((mask&1)!=0,(mask&2)!=0,(mask&4)!=0);
                status.Update(next,display);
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
                if(mask==7)results.Add($"Display {display.Number}: {scale:P0}, {card.ActualWidth} x {card.ActualHeight} DIP");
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
        status.Close();
        var image=new PngBitmapEncoder();image.Frames.Add(BitmapFrame.Create(strip));
        using(var file=File.Create(Path.Combine(dir,"overlay.png")))image.Save(file);
        File.WriteAllLines(Path.Combine(dir,"overlay.txt"),results.Append("PASS: 8 states, position, focus, topmost and click-through"));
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
