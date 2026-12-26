using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Forms=System.Windows.Forms;

namespace Revo;
internal partial class StatusWindow:Window
{
    const int ExStyle=-20,Transparent=0x20,ToolWindow=0x80,NoActivate=0x08000000;
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h,int index);
    [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h,int index,int value);
    IntPtr hwnd,foreground;
    bool fullscreen;
    CaptureStatus state;
    MonitorInfo? monitor;

    internal StatusWindow()
    {
        InitializeComponent();
        SourceInitialized+=(_,_)=>{
            hwnd=new WindowInteropHelper(this).Handle;
            // WPF's layered window must pass clicks through to other processes too.
            SetWindowLong(hwnd,ExStyle,GetWindowLong(hwnd,ExStyle)|Transparent|ToolWindow|NoActivate);
        };
        SizeChanged+=(_,_)=>Place();
        DpiChanged+=(_,_)=>Dispatcher.InvokeAsync(Place);
        Closed+=(_,_)=>hwnd=IntPtr.Zero;
    }

    internal void Update(CaptureStatus next,MonitorInfo target)=>Update(next,target,Native.GetForegroundWindow());
    internal void Update(CaptureStatus next,MonitorInfo target,IntPtr front)
    {
        if(next==default){
            state=default;foreground=IntPtr.Zero;fullscreen=false;
            if(IsVisible)Hide();
            return;
        }
        // Recheck the same HWND too (F11, borderless toggles). No window enumeration or extra timer.
        bool full=Native.Fullscreen(front,target.Bounds,VisualTreeHelper.GetDpi(this).DpiScaleY);
        if(state==next&&monitor==target&&fullscreen==full&&IsVisible){
            if(front!=foreground){
                foreground=front;
                Native.SetWindowPos(hwnd,new IntPtr(-1),0,0,0,0,0x13); // No move, resize or activation.
            }
            return;
        }
        state=next;monitor=target;foreground=front;fullscreen=full;
        MicIcon.Visibility=next.Microphone?Visibility.Visible:Visibility.Collapsed;
        ReplayIcon.Visibility=next.Replay?Visibility.Visible:Visibility.Collapsed;
        RecIcon.Visibility=next.Recording?Visibility.Visible:Visibility.Collapsed;
        if(!IsVisible)Show();
        Place();
    }

    internal void Place()
    {
        if(hwnd==IntPtr.Zero||monitor==null||state==default)return;
        var screen=Forms.Screen.AllScreens.FirstOrDefault(s=>s.DeviceName==monitor.Name)??Forms.Screen.PrimaryScreen;
        if(screen==null)return;
        bool edge=fullscreen&&screen.DeviceName==monitor.Name;
        var r=edge?screen.Bounds:screen.WorkingArea;
        var dpi=VisualTreeHelper.GetDpi(this);
        // Include the 4 DIP glow. Keep 18 DIPs on desktop, lower the card to 10 in fullscreen.
        int x=r.Right-(int)Math.Round((ActualWidth+14)*dpi.DpiScaleX);
        int y=r.Bottom-(int)Math.Round((ActualHeight+(edge?6:14))*dpi.DpiScaleY);
        Native.SetWindowPos(hwnd,new IntPtr(-1),x,y,0,0,0x11); // SizeToContent owns the size.
    }
}
