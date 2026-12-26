using System.Windows.Threading;
using Forms=System.Windows.Forms;

namespace Revo;
internal sealed class PanelFocus(IntPtr origin,long opened)
{
    long? blurred;

    internal bool ShouldHide(long now,IntPtr front,bool inside,bool modal,bool outsideClick)
    {
        // A disabled owner can have a native dialog, even on another thread.
        if(modal){blurred=null;return false;}
        if(outsideClick)return true;
        if(inside){
            origin=IntPtr.Zero;
            blurred=null;
            return false;
        }
        // A game can refuse activation. Its unchanged HWND is not a switch.
        if(front!=IntPtr.Zero&&front==origin){blurred=null;return false;}
        blurred??=now;
        return now-opened>=240&&now-blurred>=80;
    }
}

internal partial class Overlay
{
    readonly DispatcherTimer focusTimer=new(){Interval=TimeSpan.FromMilliseconds(30)};
    PanelFocus? focus;
    bool mouseHeld;

    void WatchPanel(IntPtr origin)
    {
        focus=new PanelFocus(origin,Environment.TickCount64);
        mouseHeld=Native.MouseDown();
        CheckFocus();
        focusTimer.Start();
    }
    void StopWatching()
    {
        focusTimer.Stop();
        focus=null;
    }
    void CheckFocus()
    {
        if(focus==null||!IsVisible||slidingOut||exiting)return;
        // A non-activating overlay or a game can consume a click without
        // sending Deactivated. Check only while the shortcut panel is open.
        bool down=Native.MouseDown();
        bool outside=down&&!mouseHeld&&!Native.IsRevoWindow(Native.WindowFromPoint(Forms.Cursor.Position));
        mouseHeld=down;
        var front=Native.GetForegroundWindow();
        if(focus.ShouldHide(Environment.TickCount64,front,Native.IsRevoWindow(front),
            !Native.IsWindowEnabled(hwnd),outside))Dismiss();
    }
}
