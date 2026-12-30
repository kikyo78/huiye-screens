using System;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using UnityEngine;

/// <summary>The icon at the right end of the task bar. It shows that the program runs while its window is closed: a click opens the window, the right button brings a menu.
/// It has its own thread and its own (never visible) window, so the screens go on while the menu is open.</summary>
public static class Tray
{
    delegate IntPtr Proc(IntPtr w, uint m, IntPtr a, IntPtr b); delegate bool Each(IntPtr w, IntPtr x);
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct Kind { public uint size, style; public Proc proc; public int x, y; public IntPtr instance, icon, cursor, back; public string menu, name; public IntPtr small; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct Data { public uint size; public IntPtr window; public uint id, flags, message; public IntPtr icon; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string tip; public uint state, mask; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string info; public uint version; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string title; public uint infoFlags; public Guid guid; public IntPtr balloon; }
    [StructLayout(LayoutKind.Sequential)] struct Point { public int x, y; } [StructLayout(LayoutKind.Sequential)] struct Msg { public IntPtr w; public uint m; public IntPtr a, b; public uint time; public Point at; public uint more; }
    [DllImport("user32", CharSet = CharSet.Unicode)] static extern ushort RegisterClassExW(ref Kind k); [DllImport("user32", CharSet = CharSet.Unicode)] static extern IntPtr CreateWindowExW(uint ex, string kind, string name, uint style, int x, int y, int w, int h, IntPtr parent, IntPtr menu, IntPtr instance, IntPtr p);
    [DllImport("user32")] static extern IntPtr DefWindowProcW(IntPtr w, uint m, IntPtr a, IntPtr b); [DllImport("user32")] static extern int GetMessageW(out Msg m, IntPtr w, uint a, uint b); [DllImport("user32")] static extern IntPtr DispatchMessageW(ref Msg m); [DllImport("user32")] static extern bool PostMessageW(IntPtr w, uint m, IntPtr a, IntPtr b); [DllImport("user32")] static extern bool DestroyWindow(IntPtr w); [DllImport("user32")] static extern void PostQuitMessage(int c);
    [DllImport("user32", CharSet = CharSet.Unicode)] static extern uint RegisterWindowMessageW(string s); [DllImport("user32", CharSet = CharSet.Unicode)] static extern uint PrivateExtractIconsW(string f, int i, int w, int h, out IntPtr icon, out uint id, uint n, uint flags); [DllImport("user32")] static extern int GetSystemMetrics(int i); [DllImport("shell32", CharSet = CharSet.Unicode)] static extern bool Shell_NotifyIconW(uint what, ref Data d);
    [DllImport("user32")] static extern IntPtr CreatePopupMenu(); [DllImport("user32", CharSet = CharSet.Unicode)] static extern bool AppendMenuW(IntPtr m, uint flags, UIntPtr id, string s); [DllImport("user32")] static extern int TrackPopupMenu(IntPtr m, uint flags, int x, int y, int r, IntPtr w, IntPtr rect); [DllImport("user32")] static extern bool DestroyMenu(IntPtr m); [DllImport("user32")] static extern bool GetCursorPos(out Point p);
    [DllImport("user32")] static extern bool EnumThreadWindows(uint t, Each f, IntPtr x); [DllImport("kernel32")] static extern uint GetCurrentThreadId(); [DllImport("user32", CharSet = CharSet.Unicode)] static extern int GetClassNameW(IntPtr w, StringBuilder s, int n); [DllImport("user32")] static extern bool ShowWindowAsync(IntPtr w, int how); [DllImport("user32")] static extern bool SetForegroundWindow(IntPtr w); [DllImport("user32")] static extern bool IsIconic(IntPtr w); [DllImport("user32", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowW(string kind, string name); [DllImport("user32")] static extern bool AllowSetForegroundWindow(int id);

    const uint Clicked = 0x8001, Open = 1, End = 2; static IntPtr window, mine; static Proc proc; static Data icon; static uint barMade; static Thread thread; static volatile bool leave, there;
    /// <summary>The user chose to end the program in the menu.</summary>
    public static bool Leave => leave;

    static Mutex only; const string Name = "HuiyeTray";
    /// <summary>Opened a second time: the one that runs shows its window, and this one ends before it has touched a screen. (Unity's own check would show "Fatal error".)</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void OnlyOne()
    {
        if (Application.isEditor) return; only = new Mutex(true, "Huiye " + Application.productName, out bool first); if (first) return;
        var w = FindWindowW(Name, Application.productName); AllowSetForegroundWindow(-1); if (w != IntPtr.Zero) PostMessageW(w, Clicked, (IntPtr)1, (IntPtr)0x202); System.Diagnostics.Process.GetCurrentProcess().Kill();
    }

    /// <summary>From Unity's main thread.</summary>
    public static void Begin()
    {
        if (Application.isEditor || thread != null) return; EnumThreadWindows(GetCurrentThreadId(), (w, _) => { var s = new StringBuilder(64); GetClassNameW(w, s, 64); if (s.ToString() != "UnityWndClass") return true; window = w; return false; }, IntPtr.Zero); if (window == IntPtr.Zero) return;
        var exe = System.Diagnostics.Process.GetCurrentProcess().MainModule.FileName; var title = Application.productName; thread = new Thread(() => Run(exe, title)) { IsBackground = true, Name = "tray" }; thread.Start();
    }
    static void Run(string exe, string title)
    {
        proc = Hear; var k = new Kind { size = (uint)Marshal.SizeOf<Kind>(), proc = proc, name = Name }; RegisterClassExW(ref k); mine = CreateWindowExW(0, k.name, title, 0, 0, 0, 0, 0, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero); if (mine == IntPtr.Zero) return;
        int n = GetSystemMetrics(49); PrivateExtractIconsW(exe, 0, n, n, out var i, out _, 1, 0); icon = new Data { size = (uint)Marshal.SizeOf<Data>(), window = mine, id = 1, flags = 7, message = Clicked, icon = i, tip = Window.Title + "：正在运行" }; barMade = RegisterWindowMessageW("TaskbarCreated"); there = Shell_NotifyIconW(0, ref icon);
        while (GetMessageW(out var m, IntPtr.Zero, 0, 0) > 0) DispatchMessageW(ref m);
    }
    static IntPtr Hear(IntPtr w, uint m, IntPtr a, IntPtr b)
    {
        if (m == Clicked) { uint what = (uint)b.ToInt64() & 0xFFFF; if (what == 0x202) Show(); else if (what == 0x205) Menu(); return IntPtr.Zero; }
        if (m == barMade && barMade != 0) { there = Shell_NotifyIconW(0, ref icon); return IntPtr.Zero; }   // the Explorer has started again: its icons are gone
        if (m == 0x10) { Shell_NotifyIconW(2, ref icon); there = false; DestroyWindow(w); return IntPtr.Zero; } if (m == 2) { PostQuitMessage(0); return IntPtr.Zero; }
        return DefWindowProcW(w, m, a, b);
    }
    static void Menu()
    {
        var l = CreatePopupMenu(); AppendMenuW(l, 0, (UIntPtr)Open, "打开" + Window.Title); AppendMenuW(l, 0x800, UIntPtr.Zero, null); AppendMenuW(l, 0, (UIntPtr)End, "退出程序"); GetCursorPos(out var p);
        SetForegroundWindow(mine); int c = TrackPopupMenu(l, 0x102, p.x, p.y, 0, mine, IntPtr.Zero); PostMessageW(mine, 0, IntPtr.Zero, IntPtr.Zero); DestroyMenu(l); if (c == Open) Show(); else if (c == End) leave = true;   // foreground first: else the menu stays open when one clicks beside it
    }
    public static void Show() { if (window == IntPtr.Zero) return; ShowWindowAsync(window, IsIconic(window) ? 9 : 5); SetForegroundWindow(window); }
    /// <summary>Takes the window away. Without the icon it only becomes small: there must be a way back.</summary>
    public static void Hide() => ShowWindowAsync(window, there ? 0 : 6);
    public static void Close() { if (thread == null) return; PostMessageW(mine, 0x10, IntPtr.Zero, IntPtr.Zero); thread.Join(500); thread = null; }
}
