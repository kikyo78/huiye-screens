using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

/// <summary>Where numbers come from. To add a source: derive from ReadingSource (no constructor arguments) and write into Readings.Set; it is found by itself.</summary>
public abstract class ReadingSource { public virtual float Every => 1; public abstract void Read(); public virtual void Close() { } }

/// <summary>All current numbers by name. The names are those of the TURZX themes (CPULOAD, GPUTEMP, RAMLOAD ...), so its themes can use them too. NaN = not known.</summary>
public static class Readings
{
    static readonly Dictionary<string, float> all = new(); static List<(ReadingSource s, float[] next)> sources;
    /// <summary>name -> (what it is called on the screen, unit, decimals). The first twelve are those of KANALI. A line more here, and the number can be chosen in the window.</summary>
    public static readonly Dictionary<string, (string label, string unit, int dec)> Known = new()
    {
        ["CPUTEMP"] = ("CPU 温度", "°C", 0), ["CPUCLOCK"] = ("CPU 频率", " MHz", 0), ["CPULOAD"] = ("CPU 占用", "%", 0), ["CPUVOLTAGE"] = ("CPU 电压", " V", 2), ["GPUTEMP"] = ("GPU 温度", "°C", 0), ["GPUCLOCK"] = ("GPU 频率", " MHz", 0), ["GPULOAD"] = ("GPU 占用", "%", 0), ["GPUVOLTAGE"] = ("GPU 电压", " V", 2),
        ["MBTEMP"] = ("主板温度", "°C", 0), ["RAMCLOCK"] = ("内存频率", " MHz", 0), ["RAMLOAD"] = ("内存占用", "%", 0), ["CLOCK"] = ("日期时间", "", 0),
        ["CPUPWR"] = ("CPU 功耗", " W", 0), ["GPUPWR"] = ("GPU 功耗", " W", 0), ["GPURAMLOAD"] = ("显存占用", "%", 0), ["GPUFAN"] = ("显卡风扇", " rpm", 0), ["CPUFAN"] = ("CPU 风扇", " rpm", 0), ["WATERPUMP"] = ("水泵", " rpm", 0), ["COOLERFAN"] = ("屏幕小风扇", "%", 0), ["HDDTEMP"] = ("硬盘温度", "°C", 0), ["HDDUSED"] = ("硬盘占用", "%", 0), ["UPSPEED"] = ("上传", "", 0), ["DOWNDSPEED"] = ("下载", "", 0), ["DATE"] = ("日期", "", 0), ["DAY"] = ("星期", "", 0),
        ["WEATHERTEMP"] = ("气温", "°C", 0), ["TODAYHITEMP"] = ("今天最高", "°C", 0), ["TODAYLOTEMP"] = ("今天最低", "°C", 0), ["RAINPROB"] = ("降水概率", "%", 0), ["WINDSPEED"] = ("风速", " km/h", 0), ["WINDGUST"] = ("阵风", " km/h", 0)   // WeatherReadings
    };
    public static DateTime? Fixed; static DateTime Now => Fixed ?? DateTime.Now;   // Fixed: for checks
    public static bool Fahrenheit;
    public static float Get(string name) => all.TryGetValue(name, out var v) ? v : float.NaN;
    public static void Set(string name, float v) => all[name] = v;
    public static string Label(string n) => n == "CLOCK" ? Now.ToString("M 月 d 日  ") + Week : Known.TryGetValue(n, out var k) ? k.label : n;
    /// <summary>What a number is called in the window.</summary>
    public static string Name(string n) => n switch { "CLOCK" or "TIME" => "时间", "HOUR" => "小时", "MINUTE" => "分钟", "H1" => "小时十位", "H2" => "小时个位", "M1" => "分钟十位", "M2" => "分钟个位", "CPUMODEL" => "CPU 型号", "GPUMODEL" => "显卡型号", "RAMMODEL" => "内存大小", "DRVLOAD" => "硬盘占用", "RAM" or "RAM_GB" => "已用内存", "GPURAM" => "已用显存", "FPS" => "游戏帧数", "Weather" or "WEATHER" => "天气", "CITY" => "城市", _ when n.StartsWith("RAINH") => n[5..] + " 小时后的钟点", _ when n.Length > 4 && n.StartsWith("RAIN") && char.IsDigit(n[4]) => n[4..] + " 小时后降水概率", "Volume" => "音量", _ => Label(n) };
    /// <summary>The numbers one can choose, in groups.</summary>
    public static readonly (string group, string[] names)[] Choice = { ("CPU", new[] { "CPUTEMP", "CPULOAD", "CPUCLOCK", "CPUPWR", "CPUVOLTAGE", "CPUMODEL" }), ("显卡", new[] { "GPUTEMP", "GPULOAD", "GPUCLOCK", "GPUPWR", "GPUVOLTAGE", "GPURAMLOAD", "GPUMODEL" }), ("内存 · 主板 · 硬盘", new[] { "RAMLOAD", "RAMCLOCK", "RAMMODEL", "MBTEMP", "HDDTEMP", "HDDUSED" }), ("散热", new[] { "WATERPUMP", "CPUFAN", "GPUFAN", "COOLERFAN" }), ("网络", new[] { "DOWNDSPEED", "UPSPEED" }), ("时间", new[] { "TIME", "DATE", "DAY" }), ("天气", new[] { "WEATHER", "WEATHERTEMP", "TODAYHITEMP", "TODAYLOTEMP", "RAINPROB", "WINDSPEED", "WINDGUST", "CITY" }) };
    static string Week => "星期" + "日一二三四五六"[(int)Now.DayOfWeek];
    static string Speed(float kb) => float.IsNaN(kb) ? "--" : kb < 1000 ? kb.ToString("F0") + "KB/s" : (kb / 1024).ToString("F1") + "MB/s";
    /// <summary>For our own pages: value with unit.</summary>
    public static string Show(string n)
    {
        if (n is "CLOCK" or "TIME") return Now.ToString("HH:mm"); if (n == "DATE") return Now.ToString("M 月 d 日"); if (n is "HOUR" or "MINUTE" or "H1" or "H2" or "M1" or "M2" or "CPUMODEL" or "GPUMODEL" or "RAMMODEL") return Text(n); if (n == "DAY") return Week; if (n is "WEATHER" or "Weather" or "CITY") return Words(n); var v = Get(n); if (n is "UPSPEED" or "DOWNDSPEED") return Speed(v); var (_, u, d) = Known.TryGetValue(n, out var k) ? k : ("", "", 0); if (n.EndsWith("TEMP") && Fahrenheit) { v = v * 1.8f + 32; u = "°F"; } return float.IsNaN(v) ? "--" : v.ToString("F" + d, CultureInfo.InvariantCulture) + u;
    }
    /// <summary>For TURZX themes: as TURZX writes it. variant: the part of its name after the underscore, such as h:m or Y-M-D.</summary>
    public static string Text(string n, string variant = "", bool unit = true)
    {
        var now = Now; var en = CultureInfo.InvariantCulture; var v = Get(n);
        switch (n)
        {
            case "HOUR": return now.ToString("HH"); case "MINUTE": return now.ToString("mm"); case "H1": case "H2": case "M1": case "M2": return now.ToString("HHmm")[n[0] == 'H' ? n[1] - '1' : n[1] - '1' + 2].ToString();   // H1 ... M2: single digits, so that each can stand on its own column
            case "TIME": return now.ToString(variant.EndsWith("s") ? "HH:mm:ss" : "HH:mm"); case "DAY": return now.ToString("ddd", en); case "DATE": return now.ToString(variant switch { "D" => "dd", "M" => "MM", "M_en" => "MMM", "Y" => "yyyy", _ => "yyyy-MM-dd" }, en);
            case "CPUMODEL": return Model(SystemInfo.processorType); case "GPUMODEL": return Model(SystemInfo.graphicsDeviceName); case "RAMMODEL": return Mathf.RoundToInt(SystemInfo.systemMemorySize / 1024f) + "G"; case "UPSPEED": case "DOWNDSPEED": return Speed(v); case "Weather": case "WEATHER": case "CITY": return Words(n); case "RAM_GB": return float.IsNaN(Get("RAM")) ? "--" : (Get("RAM") / 1024).ToString("F1", en) + (unit ? "G" : "");
        }
        if (float.IsNaN(v)) return "--"; if (n.EndsWith("TEMP") && Fahrenheit) v = v * 1.8f + 32; if (n.EndsWith("VOLTAGE")) return v.ToString("F2", en) + (unit ? "V" : ""); return v.ToString("F0", en) + (!unit ? "" : n.EndsWith("TEMP") ? "°" : n.EndsWith("LOAD") || n is "Volume" or "HDDUSED" or "RAINPROB" ? "%" : n.EndsWith("CLOCK") || n.StartsWith("RAM") || n == "GPURAM" ? "M" : n.EndsWith("PWR") ? "W" : n.EndsWith("FAN") || n == "WATERPUMP" ? "R" : "");
    }
    static string Words(string n) { var s = n == "CITY" ? WeatherReadings.Place : WeatherReadings.Sky; return s == "" ? "--" : s; }
    static string Model(string s) { foreach (var x in new[] { "AMD ", "NVIDIA ", "GeForce ", "Intel(R) ", "Core(TM) ", "(R)", "(TM)" }) s = s.Replace(x, ""); int i = s.IndexOf("-Core"); if (i > 0) s = s[..s.LastIndexOf(' ', i)]; i = s.IndexOf(" CPU"); return (i > 0 ? s[..i] : s).Trim(); }
    public static void Tick()
    {
        sources ??= PageList.Make<ReadingSource>().ConvertAll(s => (s, new float[1]));
        foreach (var (s, next) in sources) if (Time.realtimeSinceStartup >= next[0]) { next[0] = Time.realtimeSinceStartup + s.Every; try { s.Read(); } catch (Exception e) { Debug.LogException(e); next[0] = float.MaxValue; } }   // a source that fails is left out, the others go on
    }
    public static void Close() { if (sources != null) foreach (var (s, _) in sources) s.Close(); sources = null; all.Clear(); }
}
