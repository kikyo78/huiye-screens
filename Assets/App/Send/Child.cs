using System;
using System.Diagnostics;
using System.Runtime.InteropServices;

/// <summary>Helper programs (adb, ffmpeg) that end together with this program, even if it crashes or is killed: Windows closes the job they belong to.</summary>
public static class Child
{
    [StructLayout(LayoutKind.Sequential)] struct Basic { public long processTime, jobTime; public uint flags; public UIntPtr min, max; public uint active; public UIntPtr affinity; public uint priority, scheduling; }
    [StructLayout(LayoutKind.Sequential)] struct Limits { public Basic basic; public ulong io0, io1, io2, io3, io4, io5; public UIntPtr processMemory, jobMemory, peakProcess, peakJob; }
    [DllImport("kernel32", CharSet = CharSet.Unicode)] static extern IntPtr CreateJobObjectW(IntPtr security, string name); [DllImport("kernel32")] static extern bool SetInformationJobObject(IntPtr job, int kind, ref Limits l, int size); [DllImport("kernel32")] static extern bool AssignProcessToJobObject(IntPtr job, IntPtr process);
    static IntPtr job; static readonly object gate = new();
    // All programs are started under one lock: Mono hands the open pipes of one start to another one that runs at the same moment, and the reader of the first would then wait for the end of the second.
    // 0x2000: end with this program; 0x1000: what they start themselves does not belong to the job, above all the adb server, which other programs use too.
    public static Process Start(ProcessStartInfo i)
    {
        Process p; lock (gate)
        {
            if (job == IntPtr.Zero) { job = CreateJobObjectW(IntPtr.Zero, null); var l = new Limits(); l.basic.flags = 0x3000; SetInformationJobObject(job, 9, ref l, Marshal.SizeOf<Limits>()); }
            p = Free(i);
        }
        AssignProcessToJobObject(job, p.Handle); return p;
    }
    /// <summary>A program that may go on after this one has ended.</summary>
    public static Process Free(ProcessStartInfo i) { i.UseShellExecute = false; i.CreateNoWindow = true; lock (gate) return Process.Start(i); }
    public static void End(Process p) { if (p == null) return; try { if (!p.HasExited) p.Kill(); } catch (Exception) { } try { p.Dispose(); } catch (Exception) { } }
}
