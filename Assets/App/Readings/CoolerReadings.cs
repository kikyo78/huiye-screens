using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Threading;

/// <summary>KANALI sends all its numbers to the cooler every second, and the cooler writes them into its log. This only reads that log: no driver, no administrator rights, nothing is changed on the cooler.</summary>
public class CoolerReadings : ReadingSource
{
    // also asked by CoolerSender from another thread: is the small fan beside the screen still being set every second, and how hot is the CPU?
    static long fanAt = long.MinValue, cpuAt = long.MinValue; static volatile float cpu = float.NaN; static double Age(ref long t) { long x = Interlocked.Read(ref t); return x == long.MinValue ? 999 : (Stopwatch.GetTimestamp() - x) / (double)Stopwatch.Frequency; }
    /// <summary>Seconds since the fan was last set, and since the CPU temperature last came; 999 = never.</summary>
    public static double FanAge => Age(ref fanAt); public static double CpuAge => Age(ref cpuAt); public static float Cpu => cpu;

    Thread reader; volatile bool stop; volatile Process p; DateTime seen; readonly ConcurrentQueue<string> lines = new(); static readonly Regex CpuTemp = new("\"cpu\":\\{[^}]*\"temperature\":([\\d.]+)");
    static readonly string[] Mine = { "CPUTEMP", "CPUCLOCK", "CPUPWR", "CPUVOLTAGE", "GPUVOLTAGE", "GPUFAN", "MBTEMP", "RAMCLOCK", "HDDTEMP", "HDDUSED", "WATERPUMP", "CPUFAN", "COOLERFAN" };
    public override void Read()
    {
        if (reader == null && !Cooler.Installed) throw new Exception("KANALI's adb.exe not found, no CPU temperature from the cooler"); if (reader == null) { reader = new Thread(Follow) { IsBackground = true, Name = "cooler log" }; reader.Start(); }
        while (lines.TryDequeue(out var l)) Take(l); if ((DateTime.UtcNow - seen).TotalSeconds > 15) foreach (var n in Mine) Readings.Set(n, float.NaN);   // old numbers are worse than none
    }
    /// <summary>Keeps reading the log; begins again when the connection was cut.</summary>
    void Follow()
    {
        while (!stop)
        {
            try
            {
                if (Cooler.Find() != "")
                {
                    var q = Cooler.Open("logcat -v raw -T 1 MsgReceiverManager:D TKSMainActivity:D *:S"); p = q; q.ErrorDataReceived += (_, _) => { }; q.BeginErrorReadLine(); string l;
                    while (!stop && (l = q.StandardOutput.ReadLine()) != null)
                    {
                        if (l.StartsWith("setFanSpeed---")) Interlocked.Exchange(ref fanAt, Stopwatch.GetTimestamp());
                        else if (l.StartsWith("---STATE_STATE---")) { var m = CpuTemp.Match(l); if (m.Success && float.TryParse(m.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var t) && t > 0) { cpu = t; Interlocked.Exchange(ref cpuAt, Stopwatch.GetTimestamp()); } } else continue;
                        if (lines.Count < 200) lines.Enqueue(l);
                    }
                }
            }
            catch (Exception) { } finally { Child.End(p); p = null; } for (int i = 0; i < 30 && !stop; i++) Thread.Sleep(100);
        }
    }
    void Take(string l)
    {
        seen = DateTime.UtcNow; if (l.StartsWith("setFanSpeed---")) { if (float.TryParse(l[14..], NumberStyles.Float, CultureInfo.InvariantCulture, out var f)) Readings.Set("COOLERFAN", f); return; }
        void Part(string name, params (string field, string to)[] f) { var m = Regex.Match(l, "\"" + name + "\":\\{([^}]*)\\}"); foreach (var (k, to) in f) { var v = Regex.Match(m.Value, "\"" + k + "\":(-?[\\d.]+)"); if (v.Success && float.TryParse(v.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var x) && (x > 0 || to.EndsWith("FAN"))) Readings.Set(to, x); } }
        Part("cpu", ("temperature", "CPUTEMP"), ("speedAverage", "CPUCLOCK"), ("power", "CPUPWR"), ("voltage", "CPUVOLTAGE")); Part("gpu", ("voltage", "GPUVOLTAGE"), ("fan", "GPUFAN")); Part("memory", ("speed", "RAMCLOCK")); Part("disk", ("temperature", "HDDTEMP"), ("load", "HDDUSED")); Part("motherboard", ("temperature", "MBTEMP"));
        foreach (Match m in Regex.Matches(l, "\"name\":\"([^\"]+)\",\"value\":(\\d+)")) if (float.TryParse(m.Groups[2].Value, out var rpm)) Readings.Set(m.Groups[1].Value.Contains("Pump") ? "WATERPUMP" : "CPUFAN", rpm);
    }
    public override void Close() { stop = true; Child.End(p); reader = null; }
}
