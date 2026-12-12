using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;

/// <summary>Talks to the cooler's small Android computer through adb, the tool KANALI brings along. Only ever to the cooler: a phone that happens to be plugged in is left alone.</summary>
public static class Cooler
{
    public const string Kanali = @"C:\Program Files\KANALI", Home = "com.baiyi.homeui.tkcfanhomeui"; public static readonly string Adb = Kanali + @"\bin\adb.exe"; public static bool Installed => File.Exists(Adb);
    static string serial = ""; static readonly object gate = new();
    static ProcessStartInfo Info(string args) { var i = new ProcessStartInfo(Adb, args) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true, StandardOutputEncoding = Encoding.UTF8, WorkingDirectory = Kanali }; i.EnvironmentVariables["PATH"] = Kanali + ";" + Environment.GetEnvironmentVariable("PATH"); return i; }   // the files adb needs are in KANALI's main folder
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
