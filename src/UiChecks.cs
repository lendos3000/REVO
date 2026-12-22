using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;

namespace Revo;
internal partial class Overlay
{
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
