global using System;
global using System.Collections.Generic;
global using System.Diagnostics;
global using System.IO;
global using System.Linq;
global using System.Threading;
global using System.Threading.Tasks;
global using System.Runtime.InteropServices;
using System.Drawing;
using System.Text;
using System.Text.Json;
using Microsoft.Win32;
using Screen=System.Windows.Forms.Screen;

namespace Revo;
internal class Options
{
    internal static string Home = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "REVO");
    internal static string FileName => Path.Combine(Home,"settings.json");
    public string Language {get;set;}="en";
    public string Theme {get;set;}="Green";
    public string Storage {get;set;} = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyVideos),"REVO");
    public string Display {get;set;} = "";
    public string Microphone {get;set;} = "";
    public string OutputId {get;set;} = "";
    public string OutputName {get;set;} = "";
    public bool MicOn {get;set;} = false;
    public bool Replay {get;set;} = true;
    public bool NoiseSuppression {get;set;} = true;
    public bool SystemSound {get;set;} = true;
    public bool SeparateTracks {get;set;} = false;
    public int Fps {get;set;} = 60;
    public int Seconds {get;set;} = 300;
    public int Mbps {get;set;} = 16;
    public bool Startup {get;set;} = true;
    internal static Options Read()
    {
        try {
            var o = JsonSerializer.Deserialize<Options>(File.ReadAllText(FileName))!;
            o.Fps=o.Fps==30?30:60;
            o.Seconds=Math.Clamp(o.Seconds,5,300);
            o.Mbps=Math.Clamp(o.Mbps,4,50);
            if(!Path.IsPathFullyQualified(o.Storage)) return new();
            return o;
        } catch {return new();}
    }
    internal void Write()
    {
        Directory.CreateDirectory(Home);
        File.WriteAllText(FileName+".tmp",JsonSerializer.Serialize(this,new JsonSerializerOptions{WriteIndented=true}));
        File.Move(FileName+".tmp",FileName,true);
    }
    internal void ApplyStartup()
    {
        using var key = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run");
        if(Startup) key.SetValue("REVO", "\"" + Environment.ProcessPath + "\" --startup");
        else key.DeleteValue("REVO",false);
    }
    internal string Target(string game,string type,string ext=".mp4")
    {
        string folder=Path.Combine(Storage,game);
        Directory.CreateDirectory(folder);
        return Path.Combine(folder,$"{type} {DateTime.Now:yyyy-MM-dd HH-mm-ss-fff}{ext}");
    }
    internal static void Open(string path) => Process.Start(new ProcessStartInfo(path){UseShellExecute=true});
    internal static void Log(string message)
    {
        try {
            Directory.CreateDirectory(Home);
            var file=Path.Combine(Home,"revo.log");
            if(new FileInfo(file) is {Exists:true,Length:>1000000}) File.Delete(file);
            File.AppendAllText(file,$"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {message}\r\n");
        } catch {}
    }
}

internal record MonitorInfo(string Name, Rectangle Bounds, bool Primary, int Dxgi, int Rotation, IntPtr Handle=default,
    Hardware Owner=Hardware.None,Hardware Adapters=Hardware.None)
{
    internal int Number => int.TryParse(new string(Name.Where(char.IsDigit).ToArray()),out int n)?n:1;
    public override string ToString() => L.T("Monitor")+$" {Number}   ·   {Bounds.Width} × {Bounds.Height}";
    internal static MonitorInfo[] Get()
    {
        var table = Native.Outputs(out var adapters);
        return Screen.AllScreens.Select(s=>{
            var output=table.TryGetValue(s.DeviceName,out var spec)?spec:(-1,1,Hardware.None);
            var r=s.Bounds;
            var h=Native.MonitorFromPoint(new Point(r.X+r.Width/2,r.Y+r.Height/2),0);
            return new MonitorInfo(s.DeviceName,r,s.Primary,output.Item1,output.Item2,h,output.Item3,adapters);
        }).OrderBy(m=>m.Number).ToArray();
    }
}

internal static class Native
{
    [DllImport("user32.dll")] internal static extern IntPtr MonitorFromPoint(Point pt,uint flags);
    [DllImport("user32.dll")] internal static extern bool RegisterHotKey(IntPtr h, int id,uint mods,uint key);
    [DllImport("user32.dll")] internal static extern bool UnregisterHotKey(IntPtr h,int id);
    [DllImport("user32.dll")] internal static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int height,uint flags);
    [DllImport("user32.dll")] internal static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] internal static extern bool IsWindowEnabled(IntPtr h);
    [DllImport("user32.dll")] internal static extern IntPtr WindowFromPoint(Point pt);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    internal static bool MouseDown()=>GetAsyncKeyState(1)<0||GetAsyncKeyState(2)<0||GetAsyncKeyState(4)<0;
    internal static bool IsRevoWindow(IntPtr h)=>h!=IntPtr.Zero&&GetWindowThreadProcessId(h,out var pid)!=0&&pid==Environment.ProcessId;
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out uint id);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr h,StringBuilder t,int size);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h,out Rect r);
    [DllImport("user32.dll")] static extern bool GetWindowInfo(IntPtr h,ref WindowInfo info);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h,StringBuilder name,int size);
    [DllImport("user32.dll")] static extern IntPtr GetShellWindow();
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    delegate bool EachWindow(IntPtr h,IntPtr arg);
    [DllImport("user32.dll")] static extern bool EnumWindows(EachWindow fn,IntPtr arg);
    [DllImport("dxgi.dll")] static extern int CreateDXGIFactory1(ref Guid guid,out IntPtr factory);
    [StructLayout(LayoutKind.Sequential)] struct Rect {public int left,top,right,bottom;}
    [StructLayout(LayoutKind.Sequential)] struct WindowInfo {
        public uint Size;
        public Rect Window,Client;
        public uint Style,ExStyle,Status,BorderX,BorderY;
        public ushort Type,Version;
    }
    internal static bool CoversMonitor(Rectangle client,Rectangle display,double scale)
    {
        int tolerance=(int)Math.Ceiling(2*scale);
        return Math.Abs(client.Left-display.Left)<=tolerance&&Math.Abs(client.Top-display.Top)<=tolerance
            &&Math.Abs(client.Right-display.Right)<=tolerance&&Math.Abs(client.Bottom-display.Bottom)<=tolerance;
    }
    internal static bool Fullscreen(IntPtr h,Rectangle display,double scale)
    {
        // rcClient is in screen pixels. Maximized windows usually retain a title bar or taskbar.
        var info=new WindowInfo{Size=(uint)Marshal.SizeOf<WindowInfo>()};
        const uint visible=0x10000000,minimized=0x20000000;
        if(h==IntPtr.Zero||!GetWindowInfo(h,ref info)||(info.Style&(visible|minimized))!=visible)return false;
        var r=info.Client;
        if(!CoversMonitor(Rectangle.FromLTRB(r.left,r.top,r.right,r.bottom),display,scale)||h==GetShellWindow())return false;
        var name=new StringBuilder(64);
        return GetClassName(h,name,name.Capacity)>0&&name.ToString() is not
            ("Progman" or "WorkerW" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd" or "MultitaskingViewFrame");
    }
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct OutputDesc {
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)] public string Device;
        public Rect Bounds; public int Attached,Rotation; public IntPtr Monitor;
    }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int EnumObject(IntPtr self,uint i,out IntPtr result);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int Describe(IntPtr self,out OutputDesc desc);
    static T Method<T>(IntPtr obj,int id) where T:Delegate => Marshal.GetDelegateForFunctionPointer<T>(Marshal.ReadIntPtr(Marshal.ReadIntPtr(obj),id*IntPtr.Size));
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct AdapterDesc {
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)] public string Name;
        public uint Vendor,Device,Subsystem,Revision;
        public UIntPtr VideoMemory,SystemMemory,SharedMemory;
        public long Luid;
        public uint Flags;
    }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int DescribeAdapter(IntPtr self,out AdapterDesc desc);
    internal static Dictionary<string,(int,int,Hardware)> Outputs(out Hardware adapters)
    {
        adapters=Hardware.None;
        var result=new Dictionary<string,(int,int,Hardware)>(StringComparer.OrdinalIgnoreCase);
        var iid=new Guid("770aae78-f26f-4dba-a829-253c83d1b387");
        IntPtr factory=IntPtr.Zero;
        try {
            if(CreateDXGIFactory1(ref iid,out factory)!=0)return result;
            var next=Method<EnumObject>(factory,12); // IDXGIFactory1.EnumAdapters1
            for(uint a=0;a<32&&next(factory,a,out var adapter)==0;a++){
                try{
                    var owner=Hardware.None;
                    if(Method<DescribeAdapter>(adapter,10)(adapter,out var info)==0&&(info.Flags&2)==0)
                        owner=CapturePlan.Vendor(info.Vendor);
                    // Hybrid laptops can expose a second encoder with no attached outputs.
                    adapters|=owner;
                    var get=Method<EnumObject>(adapter,7);
                    for(uint i=0;i<32&&get(adapter,i,out var output)==0;i++){
                        try {
                            // ddagrab indexes outputs on adapter zero only. WGC uses HMONITOR.
                            if(Method<Describe>(output,7)(output,out var desc)==0&&desc.Attached!=0)
                                result[desc.Device]=(a==0?(int)i:-1,desc.Rotation,owner);
                        }finally{Marshal.Release(output);}
                    }
                }finally{Marshal.Release(adapter);}
            }
        }catch(Exception e){Options.Log(e.Message);}
        finally {if(factory!=IntPtr.Zero)Marshal.Release(factory);}
        return result;
    }

    static readonly Dictionary<string,string> Games = new(StringComparer.OrdinalIgnoreCase){
        ["cs2"]="Counter-Strike 2",["csgo"]="Counter-Strike Global Offensive",["hl"]="Counter-Strike",
        ["Minecraft.Windows"]="Minecraft",["Minecraft"]="Minecraft",["GTA5"]="Grand Theft Auto V",
        ["GTA5_Enhanced"]="Grand Theft Auto V",["VALORANT-Win64-Shipping"]="Valorant",
        ["FortniteClient-Win64-Shipping"]="Fortnite",["RobloxPlayerBeta"]="Roblox",
        ["dota2"]="Dota 2",["r5apex"]="Apex Legends",["TslGame"]="PUBG",
        ["RocketLeague"]="Rocket League",["League of Legends"]="League of Legends",
        ["Overwatch"]="Overwatch 2",["RustClient"]="Rust",["eldenring"]="Elden Ring",
        ["Cyberpunk2077"]="Cyberpunk 2077",["Terraria"]="Terraria",["RDR2"]="Red Dead Redemption 2"
    };
    static readonly HashSet<string> Ignore = new(StringComparer.OrdinalIgnoreCase){
        "explorer","dwm","ShellExperienceHost","StartMenuExperienceHost","SearchHost","TextInputHost",
        "ApplicationFrameHost","chrome","msedge","firefox","opera","browser","discord","Code","REVO",
        "steam","steamwebhelper","NVIDIA Overlay","WindowsTerminal","Taskmgr","LockApp","SystemSettings","Codex"
    };
    internal static string Game(MonitorInfo m)
    {
        string name=L.T("Desktop");
        var foreground=GetForegroundWindow();
        bool Check(IntPtr h,IntPtr unused){
            try{
                if(!IsWindowVisible(h)||IsIconic(h)||!GetWindowRect(h,out var r)||r.right<=r.left||r.bottom<=r.top) return true;
                var area=Rectangle.FromLTRB(r.left,r.top,r.right,r.bottom);
                if(!m.Bounds.Contains(area.Left+area.Width/2,area.Top+area.Height/2)) return true;
                GetWindowThreadProcessId(h,out var pid);
                if(pid==Environment.ProcessId || pid==0) return true;
                using var process=Process.GetProcessById((int)pid);
                string exe=process.ProcessName;
                var title=new StringBuilder(256);
                GetWindowText(h,title,title.Capacity);
                if((exe is "java" or "javaw" or "ApplicationFrameHost") && title.ToString().Contains("Minecraft",StringComparison.OrdinalIgnoreCase)){
                    name="Minecraft";return false;
                }
                if(Games.TryGetValue(exe,out var game)){name=game;return false;}
                if(!Ignore.Contains(exe)&&area.Width>=m.Bounds.Width-4&&area.Height>=m.Bounds.Height-4&&title.Length>0){
                    string safe=new string(exe.Where(c=>!Path.GetInvalidFileNameChars().Contains(c)).Take(65).ToArray()).Trim(' ','.');
                    if(safe.Length>0) name=safe;
                    return false;
                }
                if(area.Width>=m.Bounds.Width*0.9 && area.Height>=m.Bounds.Height*0.9 && !exe.Equals("explorer",StringComparison.OrdinalIgnoreCase)) return false;
            }catch{}
            return true;
        }
        if(Check(foreground,IntPtr.Zero)) EnumWindows(Check,IntPtr.Zero);
        return name;
    }
}
