using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

/// <summary>Talks to the cooler's small Android computer through adb, the tool KANALI brings along. Only ever to the cooler: a phone that happens to be plugged in is left alone.</summary>
public static class Cooler
{
    public const string Usual = @"C:\Program Files\KANALI", Home = "com.baiyi.homeui.tkcfanhomeui";
    static string kanali; static double lookedAt = -99; static readonly object look = new();
    /// <summary>KANALI's main folder: the one written in settings.json ("adb": KANALI's folder, KANALI.exe or its adb.exe), else the folder of the KANALI that is running, else the usual one. Looked for again every 10 s while adb.exe is not there.</summary>
    public static string Kanali { get { lock (look) { double now = Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency; if (kanali == null || !File.Exists(AdbOf(kanali)) && now - lookedAt > 10) { lookedAt = now; var k = Look(); if (k != kanali) UnityEngine.Debug.Log("KANALI: " + k); kanali = k; } return kanali; } } }
    public static string Adb => AdbOf(Kanali); public static bool Installed => File.Exists(Adb);
    static string AdbOf(string k) => Path.Combine(k, "bin", "adb.exe");
    static string Look()
    {
        string running = ""; try { running = Running(); } catch (Exception) { }
        foreach (var c in new[] { App.I?.S?.adb, running, Usual })
            try { var d = (c ?? "").Trim().Trim('"').TrimEnd('\\', '/'); if (d == "") continue; if (d.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) d = Path.GetDirectoryName(d); if (!File.Exists(AdbOf(d)) && Path.GetFileName(d).Equals("bin", StringComparison.OrdinalIgnoreCase)) d = Path.GetDirectoryName(d); if (File.Exists(AdbOf(d))) return d; } catch (ArgumentException) { }
        return Usual;
    }
    /// <summary>Where the running KANALI.exe is, "" if it is not running. Also works when KANALI runs as administrator.</summary>
    static string Running()
    {
        foreach (var p in Process.GetProcessesByName("KANALI"))
            using (p) try { var h = OpenProcess(0x1000, false, p.Id); if (h == IntPtr.Zero) continue; try { var b = new StringBuilder(1024); int n = b.Capacity; if (QueryFullProcessImageNameW(h, 0, b, ref n)) return b.ToString(); } finally { CloseHandle(h); } } catch (InvalidOperationException) { }   // it ended meanwhile
        return "";
    }
    [DllImport("kernel32", SetLastError = true)] static extern IntPtr OpenProcess(int access, bool inherit, int id);
    [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool QueryFullProcessImageNameW(IntPtr process, int flags, StringBuilder name, ref int size);
    [DllImport("kernel32")] static extern bool CloseHandle(IntPtr handle);
    static string serial = ""; static readonly object gate = new();
    static ProcessStartInfo Info(string args) { var k = Kanali; var i = new ProcessStartInfo(AdbOf(k), args) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true, StandardOutputEncoding = Encoding.UTF8, WorkingDirectory = k }; i.EnvironmentVariables["PATH"] = k + ";" + Environment.GetEnvironmentVariable("PATH"); return i; }   // the files adb needs are in KANALI's main folder
    /// <summary>The server is shared by all programs that use adb, so it must not end with ours: it is started on its own.</summary>
    static void Server() { using var p = Child.Free(Info("start-server")); p.OutputDataReceived += (_, _) => { }; p.ErrorDataReceived += (_, _) => { }; p.BeginOutputReadLine(); p.BeginErrorReadLine(); if (!p.WaitForExit(10000)) try { p.Kill(); } catch (Exception) { } }
    /// <summary>One short command; returns what it printed. Throws when it fails or takes too long.</summary>
    static string Do(string args, int ms)
    {
        var p = Child.Start(Info(args)); var b = new StringBuilder(); var ends = new System.Threading.CountdownEvent(2); try { p.OutputDataReceived += (_, e) => { if (e.Data != null) lock (b) b.AppendLine(e.Data); else ends.Signal(); }; p.ErrorDataReceived += (_, e) => { if (e.Data != null) lock (b) b.AppendLine(e.Data); else ends.Signal(); }; p.BeginOutputReadLine(); p.BeginErrorReadLine(); if (!p.WaitForExit(ms)) throw new TimeoutException("水冷屏没有回应"); ends.Wait(1000); lock (b) { var s = b.ToString().Trim(); if (p.ExitCode != 0) throw new Exception(s.Split('\n')[0]); return s; } } finally { Child.End(p); }
    }
    /// <summary>Serial number of the cooler, "" if it is not there. Known by the program that runs on its screen.</summary>
    public static string Find()
    {
        lock (gate)
        {
            if (!Installed) return ""; Server(); var l = Do("devices", 8000).Split('\n').Select(x => x.Trim().Split('\t')).Where(x => x.Length == 2 && x[1] == "device").Select(x => x[0]).ToArray(); if (l.Contains(serial)) return serial; serial = "";
            foreach (var s in l) try { if (Do("-s " + s + " shell pidof " + Home, 8000).Any(char.IsDigit)) return serial = s; } catch (Exception) { } return "";
        }
    }
    public static string Run(string args, int ms = 10000) => Do("-s " + serial + " " + args, ms);
    /// <summary>A command that goes on running, such as reading the log.</summary>
    public static Process Open(string args) => Child.Start(Info("-s " + serial + " " + args));
}
