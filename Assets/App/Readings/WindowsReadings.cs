using System;
using System.Linq;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;

/// <summary>CPU load, memory and network from Windows itself.</summary>
public class WindowsReadings : ReadingSource
{
    [DllImport("kernel32")] static extern bool GetSystemTimes(out long idle, out long kernel, out long user);
    [StructLayout(LayoutKind.Sequential)] struct Mem { public uint len, load; public ulong total, free, pt, pf, vt, vf, ex; }
    [DllImport("kernel32")] static extern bool GlobalMemoryStatusEx(ref Mem m);
    long i0, k0, u0, d0, n0; DateTime t0; public static string Network = "";   // name of the network card; empty = all that have a way out
    public static string[] Cards => NetworkInterface.GetAllNetworkInterfaces().Where(x => x.OperationalStatus == OperationalStatus.Up && x.NetworkInterfaceType != NetworkInterfaceType.Loopback).Select(x => x.Name).ToArray();
    public override void Read()
    {
        GetSystemTimes(out var i, out var k, out var u); long all = k - k0 + u - u0; if (k0 != 0 && all > 0) Readings.Set("CPULOAD", 100f * (all - (i - i0)) / all); (i0, k0, u0) = (i, k, u);
        var m = new Mem { len = (uint)Marshal.SizeOf<Mem>() }; if (GlobalMemoryStatusEx(ref m)) { Readings.Set("RAMLOAD", m.load); Readings.Set("RAM", (m.total - m.free) / 1048576f); }
        var s = NetworkInterface.GetAllNetworkInterfaces().Where(x => x.OperationalStatus == OperationalStatus.Up && x.NetworkInterfaceType != NetworkInterfaceType.Loopback && (Network == "" ? x.GetIPProperties().GatewayAddresses.Count > 0 : x.Name == Network)).Select(x => x.GetIPv4Statistics()).ToArray(); long d = s.Sum(x => x.BytesReceived), n = s.Sum(x => x.BytesSent); var t = DateTime.UtcNow; var sec = (float)(t - t0).TotalSeconds;
        if (d0 != 0 && sec > 0) { Readings.Set("DOWNDSPEED", Math.Max(0, d - d0) / 1024f / sec); Readings.Set("UPSPEED", Math.Max(0, n - n0) / 1024f / sec); } (d0, n0, t0) = (d, n, t);
    }
}

/// <summary>Graphics card through the library that comes with the NVIDIA driver.</summary>
public class NvidiaReadings : ReadingSource
{
    [DllImport("nvml", EntryPoint = "nvmlInit_v2")] static extern int Init(); [DllImport("nvml", EntryPoint = "nvmlShutdown")] static extern int Shutdown(); [DllImport("nvml", EntryPoint = "nvmlDeviceGetHandleByIndex_v2")] static extern int Handle(uint i, out IntPtr h);
    [DllImport("nvml", EntryPoint = "nvmlDeviceGetTemperature")] static extern int Temp(IntPtr h, int sensor, out uint t); [DllImport("nvml", EntryPoint = "nvmlDeviceGetUtilizationRates")] static extern int Use(IntPtr h, out ulong u); [DllImport("nvml", EntryPoint = "nvmlDeviceGetPowerUsage")] static extern int Power(IntPtr h, out uint mw); [DllImport("nvml", EntryPoint = "nvmlDeviceGetClockInfo")] static extern int Clock(IntPtr h, int kind, out uint mhz);
    [StructLayout(LayoutKind.Sequential)] struct Mem { public ulong total, free, used; } [DllImport("nvml", EntryPoint = "nvmlDeviceGetMemoryInfo")] static extern int Memory(IntPtr h, out Mem m);
    IntPtr h; bool on;
    public override void Read()
    {
        if (!on) { if (Init() != 0 || Handle(0, out h) != 0) throw new Exception("no NVIDIA card found"); on = true; }
        if (Temp(h, 0, out var t) == 0) Readings.Set("GPUTEMP", t); if (Use(h, out var u) == 0) Readings.Set("GPULOAD", (uint)u); if (Power(h, out var w) == 0) Readings.Set("GPUPWR", w / 1000f); if (Clock(h, 0, out var c) == 0) Readings.Set("GPUCLOCK", c); if (Memory(h, out var m) == 0) { Readings.Set("GPURAM", m.used / 1048576f); Readings.Set("GPURAMLOAD", 100f * m.used / m.total); }
    }
    public override void Close() { if (on) Shutdown(); on = false; }
}
