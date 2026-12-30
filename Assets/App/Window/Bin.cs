using System;
using System.Runtime.InteropServices;

/// <summary>The recycle bin of Windows: what the user deletes here can be brought back there.</summary>
public static class Bin
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct Work { public IntPtr window; public uint what; [MarshalAs(UnmanagedType.LPWStr)] public string from, to; public ushort flags; public int aborted; public IntPtr names; [MarshalAs(UnmanagedType.LPWStr)] public string title; }
    [DllImport("shell32", CharSet = CharSet.Unicode)] static extern int SHFileOperationW(ref Work w);
    /// <summary>False: something is still there. Asks only when Windows would delete for good (no bin on this drive).</summary>
    public static bool Put(params string[] paths) { var w = new Work { what = 3, from = string.Join("\0", paths).Replace('/', '\\') + "\0\0", flags = 0x4454 }; return SHFileOperationW(ref w) == 0 && w.aborted == 0; }   // 3: delete; 0x40 undo, 0x10 no question, 4 silent, 0x400 no error box, 0x4000 warn before it is gone for good
}
