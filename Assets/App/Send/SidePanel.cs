using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Win32.SafeHandles;

/// <summary>
/// The 8.8 inch side screen (USB 1cbe:0088, sold as TURZX / Turing) through WinUSB, the driver Windows brings along.
/// The commands follow phstudy/turing-smart-screen-cli (MIT licence, see 许可.md). Only what is needed to show pictures is used:
/// nothing is stored on the screen, its settings are not changed, and the commands to halt (12) or restart (11) it are never sent.
/// </summary>
public sealed class SidePanel : IDisposable
{
    const int Sync = 10, Png = 102, StopFile = 111, FileState = 112, Rate = 15, Video = 121, VideoState = 122, VideoEnd = 123;
    static readonly Guid Face = new("88BAE032-5A81-49f0-BC3D-A4FF138216D6"); static readonly byte[] Secret = Encoding.ASCII.GetBytes("slv3tuzx");   // the screen expects its headers scrambled with this fixed word; it is the same in every unit

    [StructLayout(LayoutKind.Sequential)] struct InterfaceData { public int size; public Guid guid; public int flags; public IntPtr reserved; }
    [StructLayout(LayoutKind.Sequential, Pack = 1)] struct Pipe { public int type; public byte id; public byte pad; public ushort max; public byte interval; public byte p1, p2, p3; }
    [DllImport("setupapi", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr SetupDiGetClassDevsW(ref Guid g, string e, IntPtr w, int flags); [DllImport("setupapi", SetLastError = true)] static extern bool SetupDiEnumDeviceInterfaces(IntPtr set, IntPtr d, ref Guid g, int n, ref InterfaceData i); [DllImport("setupapi", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool SetupDiGetDeviceInterfaceDetailW(IntPtr set, ref InterfaceData i, IntPtr detail, int size, out int need, IntPtr info); [DllImport("setupapi")] static extern bool SetupDiDestroyDeviceInfoList(IntPtr set);
    [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)] static extern SafeFileHandle CreateFileW(string n, uint access, uint share, IntPtr sec, uint how, uint flags, IntPtr t);
    [DllImport("winusb", SetLastError = true)] static extern bool WinUsb_Initialize(SafeFileHandle f, out IntPtr h); [DllImport("winusb")] static extern bool WinUsb_Free(IntPtr h); [DllImport("winusb", SetLastError = true)] static extern bool WinUsb_QueryPipe(IntPtr h, byte alt, byte n, out Pipe p); [DllImport("winusb", SetLastError = true)] static extern bool WinUsb_SetPipePolicy(IntPtr h, byte pipe, int policy, int size, ref int v);
    [DllImport("winusb", SetLastError = true)] static extern bool WinUsb_WritePipe(IntPtr h, byte pipe, byte[] b, int n, out int done, IntPtr o); [DllImport("winusb", SetLastError = true)] static extern bool WinUsb_ReadPipe(IntPtr h, byte pipe, byte[] b, int n, out int done, IntPtr o); [DllImport("winusb")] static extern bool WinUsb_AbortPipe(IntPtr h, byte pipe);

    /// <summary>The address of the first device of this kind whose address contains the word.</summary>
    static string Find(Guid g, string word)
    {
        var set = SetupDiGetClassDevsW(ref g, null, IntPtr.Zero, 0x12); if (set == new IntPtr(-1)) return ""; try
        {
            var i = new InterfaceData { size = Marshal.SizeOf<InterfaceData>() }; for (int n = 0; SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref g, n, ref i); n++)
            {
                SetupDiGetDeviceInterfaceDetailW(set, ref i, IntPtr.Zero, 0, out int need, IntPtr.Zero); if (need <= 0) continue; var m = Marshal.AllocHGlobal(need); try { Marshal.WriteInt32(m, IntPtr.Size == 8 ? 8 : 6); if (SetupDiGetDeviceInterfaceDetailW(set, ref i, m, need, out _, IntPtr.Zero)) { var p = Marshal.PtrToStringUni(m + 4); if (p.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0) return p; } } finally { Marshal.FreeHGlobal(m); }
            }
            return "";
        } finally { SetupDiDestroyDeviceInfoList(set); }
    }
    const string Known = "vid_1cbe&pid_0088"; static readonly Guid AnyUsb = new("A5DCBF10-6530-11D2-901F-00C04FB951ED");
    public static bool Present => Find(Face, Known) != "";
    /// <summary>A screen of the same maker, but of another size: "1cbe:0092".</summary>
    public static string Unknown { get { var p = Find(AnyUsb, "vid_1cbe&pid_"); int i = p.IndexOf("pid_", StringComparison.OrdinalIgnoreCase); return i < 0 || p.IndexOf(Known, StringComparison.OrdinalIgnoreCase) >= 0 ? "" : "1cbe:" + p.Substring(i + 4, 4); } }

    readonly SafeFileHandle file; readonly IntPtr usb; readonly byte outPipe, inPipe; readonly DES des; bool gone; public readonly string Firmware;
    public SidePanel()
    {
        var path = Find(Face, Known); if (path == "") throw new Exception("没有找到副屏"); file = CreateFileW(path, 0xC0000000, 3, IntPtr.Zero, 3, 0x40000080, IntPtr.Zero); int e = Marshal.GetLastWin32Error(); if (file.IsInvalid) throw new Exception(e is 5 or 32 or 170 ? "副屏正被 TURZX 占用，请先退出 TURZX" : "打不开副屏（" + e + "）");
        if (!WinUsb_Initialize(file, out usb)) { e = Marshal.GetLastWin32Error(); file.Dispose(); throw new Exception(e is 5 or 8 or 32 or 170 ? "副屏正被 TURZX 占用，请先退出 TURZX" : "副屏没有回应（" + e + "）"); }
        for (byte n = 0; WinUsb_QueryPipe(usb, 0, n, out var p); n++) if (p.type == 2) { if ((p.id & 0x80) != 0) inPipe = p.id; else outPipe = p.id; } if (inPipe == 0 || outPipe == 0) { Dispose(); throw new Exception("副屏的接口不认识"); } Wait(outPipe, 2000); Wait(inPipe, 2000);
        des = DES.Create(); des.Mode = CipherMode.CBC; des.Padding = PaddingMode.PKCS7; des.Key = Secret; des.IV = Secret;
        try { Drain(); var r = Ask(Sync); if (r == null || r[0] != Sync) throw new Exception("副屏没有回应"); Firmware = Encoding.ASCII.GetString(r, 8, 32).Split('\0')[0]; } catch { Dispose(); throw; }
    }
    void Wait(byte pipe, int ms) => WinUsb_SetPipePolicy(usb, pipe, 3, 4, ref ms);
    /// <summary>Answers that belong to an earlier program.</summary>
    void Drain() { Wait(inPipe, 60); var b = new byte[512]; for (int i = 0; i < 99 && WinUsb_ReadPipe(usb, inPipe, b, 512, out _, IntPtr.Zero); i++) { } Wait(inPipe, 2000); }

    byte[] whole = new byte[512]; readonly byte[] reply = new byte[512];
    /// <summary>Sends a command, with data if there is any, and returns the answer (the same array every time), or null when none came.</summary>
    byte[] Ask(int command, byte[] data = null, int length = 0, int value = -1)
    {
        if (gone) throw new IOException("副屏已断开"); var h = new byte[500]; h[0] = (byte)command; h[2] = 0x1A; h[3] = 0x6D; BitConverter.GetBytes((int)DateTime.Now.TimeOfDay.TotalMilliseconds).CopyTo(h, 4); if (value >= 0) h[8] = (byte)value; if (data != null) { h[8] = (byte)(length >> 24); h[9] = (byte)(length >> 16); h[10] = (byte)(length >> 8); h[11] = (byte)length; }
        if (whole.Length < 512 + length) whole = new byte[(512 + length) * 3 / 2]; byte[] s; using (var c = des.CreateEncryptor()) s = c.TransformFinalBlock(h, 0, 500);   // a new one each time: Mono's does not go back to its start after use
        Array.Clear(whole, 0, 512); Buffer.BlockCopy(s, 0, whole, 0, s.Length); whole[510] = 161; whole[511] = 26; if (data != null) Buffer.BlockCopy(data, 0, whole, 512, length);
        if (!WinUsb_WritePipe(usb, outPipe, whole, 512 + length, out int done, IntPtr.Zero) || done != 512 + length) { int e = Marshal.GetLastWin32Error(); gone = true; throw new IOException("副屏断开了（" + e + "）", new Win32Exception(e)); }
        // an empty packet follows every answer: pass over it, and over an answer to something else
        for (int i = 0; i < 8 && WinUsb_ReadPipe(usb, inPipe, reply, 512, out int n, IntPtr.Zero); i++) if (n > 8 && reply[0] == command) return reply;
        return null;
    }
    /// <summary>Stops what the screen plays by itself and gets it ready for live pictures. blank: a clear PNG of the size of the screen.</summary>
    public void Begin(byte[] blank, int fps)
    {
        // it tells its name but takes no commands: probably switched off by TURZX when that was closed
        if (Ask(StopFile) == null && Ask(FileState) == null) throw new IOException("副屏不接受指令：请先退出 TURZX，还不行就把副屏的 USB 线重新插一下");
        for (int i = 0; i < 20; i++) { var r = Ask(FileState); if (r != null && r[8] == 0) break; System.Threading.Thread.Sleep(100); } Ask(Png, blank, blank.Length); Ask(Rate, null, 0, fps);
    }
    /// <summary>One encoded picture. Returns how many pieces wait on the screen; waits itself while these are too many.</summary>
    public int Show(byte[] picture, int length)
    {
        var r = Ask(Video, picture, length); int q = r == null || r[0] != Video ? 9 : r[8]; for (int i = 0; q > 3; i++) { if (i > 200) throw new IOException("副屏不再播放"); System.Threading.Thread.Sleep(10); r = Ask(VideoState); if (r == null) throw new IOException("副屏没有回应"); if (r[0] == VideoState) q = r[8]; } return q;
    }
    public void End() { try { Ask(VideoEnd); Ask(StopFile); } catch (Exception) { } }
    public void Dispose() { gone = true; if (usb != IntPtr.Zero) WinUsb_Free(usb); file?.Dispose(); des?.Dispose(); }
}
