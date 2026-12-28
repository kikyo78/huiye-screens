using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Sockets;
using System.Threading;

/// <summary>
/// The cooler: adb carries the video to it, and a small receiver there (Receiver~) lays it over the original picture.
/// Safety: KANALI and the program on the cooler keep running, because they set the small fan. If the fan is not set for 6 s, if the CPU temperature is missing or reaches 80 °C, sending stops at once and the original picture is back.
/// The receiver ends by itself 3 s after the last picture, so a crash here leaves no picture and no process behind, only a 3 KB file that the next connection replaces.
/// </summary>
public sealed class CoolerSender : Sender
{
    const float Hot = 80; const double Silent = 6; const string Dir = "/data/local/tmp/rainforest"; readonly string receiver; string hotSince = "";
    public CoolerSender(string receiverFile, string logFile) : base("水冷屏", logFile) { receiver = receiverFile; }
    public override string Missing => !Cooler.Installed ? "先打开 KANALI" : CoolerReadings.FanAge > 15 ? "收不到水冷屏数据：打开 KANALI，检查连线" : "";
    protected override string Danger()
    {
        if (CoolerReadings.FanAge > 900) return "正在等水冷屏的风扇数据"; if (CoolerReadings.FanAge > Silent) return "小风扇数据断了，已停止推送"; if (CoolerReadings.CpuAge > Silent || float.IsNaN(CoolerReadings.Cpu)) return "读不到 CPU 温度，已停止推送";
        if (CoolerReadings.Cpu >= Hot) return hotSince = "CPU 太热，已停止推送"; if (hotSince != "" && CoolerReadings.Cpu > Hot - 8) return hotSince; return hotSince = "";   // begins again only when it has cooled down clearly
    }
    protected override void Once(Action shown)
    {
        // the finished program and a test in the Unity editor must not cut each other off
        using var one = new Mutex(false, "huiye-cooler"); bool own; try { own = one.WaitOne(0); } catch (AbandonedMutexException) { own = true; } if (!own) throw new Exception("另一个辉叶正在推送");
        Process rec = null; Encoder enc = null; Socket so = null; string port = ""; bool touched = false; Flag stop = new();
        try
        {
            if (Cooler.Find() == "") throw new Exception("没有找到水冷屏");
            var size = Cooler.Run("shell wm size"); if (!size.Contains("2240x1080") && !size.Contains("1080x2240")) throw new Exception("这款水冷屏还不支持（" + size.Split(' ').Last() + "），只支持 2240×1080"); touched = true; Cooler.Run("shell \"pkill -f rainforest_strea[m]; mkdir -p " + Dir + "\""); Cooler.Run("push \"" + receiver + "\" " + Dir + "/s.jar");
            int left = Until == double.MaxValue ? 0 : Math.Max(1, (int)(Until - Now) + 5); rec = Cooler.Open($"shell \"CLASSPATH={Dir}/s.jar exec app_process / --nice-name=rainforest_stream Stream {left} 2>&1\""); var ready = new ManualResetEventSlim(); string said = "";
            rec.OutputDataReceived += (_, e) => { if (e.Data == null) return; if (e.Data.Trim() == "ready") ready.Set(); else if (said.Length < 400) said += e.Data + " "; }; rec.ErrorDataReceived += (_, _) => { }; rec.BeginOutputReadLine(); rec.BeginErrorReadLine(); if (!ready.Wait(8000)) throw new Exception("接收程序没有启动 " + said);
            // connections left over from a program that was killed
            foreach (var l in Cooler.Run("forward --list").Split('\n')) if (l.Contains("localabstract:rainforest") && l.Split(' ') is { Length: >= 2 } q) Try(() => Cooler.Run("forward --remove " + q[1]));
            port = Cooler.Run("forward tcp:0 localabstract:rainforest").Split('\n').Last().Trim(); so = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp) { NoDelay = true, SendTimeout = 3000 }; so.Connect("127.0.0.1", int.Parse(port)); Write("connected");

            var made = new double[256]; var meter = new Meter(); var head = new byte[8]; var s = so; string broken = null;
            void All(byte[] b, int n) { int o = 0; while (o < n) o += s.Send(b, o, n - o, SocketFlags.None); }
            var acks = new Thread(() => { try { var b = new byte[4]; while (true) { int o = 0; while (o < 4) { int r = s.Receive(b, o, 4 - o, SocketFlags.None); if (r <= 0) throw new IOException("水冷屏断开了"); o += r; } meter.Add(Now - made[b[3]]); } } catch (Exception e) { if (!stop.v) broken = e.Message; } }) { IsBackground = true, Name = "cooler shown" }; acks.Start();   // the cooler reports every picture it has really shown
            enc = new Encoder(2240, 1080, Fps, 16000, (b, n, i) => { made[i & 255] = enc?.Made() ?? Now; Big(head, 0, i); Big(head, 4, n); All(head, 8); All(b, n); }); Line = enc;
            double begin = Now, tell = Now + 10; bool first = false; while (Go)
            {
                Thread.Sleep(50); var d = Danger(); if (d != "") throw new Exception(d); if (broken != null) throw new Exception(broken + " " + said); if (enc.Broken != null) throw new Exception(enc.Broken); if (rec.HasExited) throw new Exception("接收程序退出了 " + said); if (meter.Quiet > (first ? 3 : 8)) throw new Exception("水冷屏没有显示画面");
                if (!meter.Tell(out var n, out var ms)) continue; perSecond = n; delayMs = ms; if (n > 0 && !first) { first = true; shown(); } if (Now > tell) { tell = Now + 10; Write($"{Now - begin:F0} s, {n:F1} per second, delay {ms:F0} ms, fan {CoolerReadings.FanAge:F1} s ago, CPU {CoolerReadings.Cpu}, {WindowsReadings.Left}"); }
            }
        }
        finally
        {
            stop.v = true; Line = null; Try(() => so?.Shutdown(SocketShutdown.Both)); Try(() => so?.Close()); Try(() => enc?.Close());   // the receiver sees the end of the connection and leaves by itself
            if (touched) { Try(() => Cooler.Run("shell \"pkill -f rainforest_strea[m]; rm -rf " + Dir + "\"", 5000)); if (port != "") Try(() => Cooler.Run("forward --remove tcp:" + port, 5000)); } Child.End(rec); Try(one.ReleaseMutex); Write("closed");
        }
    }
    sealed class Flag { public volatile bool v; }
    static void Big(byte[] b, int at, int v) { b[at] = (byte)(v >> 24); b[at + 1] = (byte)(v >> 16); b[at + 2] = (byte)(v >> 8); b[at + 3] = (byte)v; }
}

/// <summary>The 8.8 inch side screen, see SidePanel.</summary>
public sealed class SideSender : Sender
{
    readonly byte[] blank; string missing = ""; double looked = -9;
    public override string Missing { get { if (Now - looked > 4) { looked = Now; missing = SidePanel.Present ? "" : SidePanel.Unknown is var m && m != "" ? "这款副屏还不支持（" + m + "），只支持 8.8 寸 480×1920" : "没有找到副屏"; } return missing; } }
    /// <param name="clear">a clear PNG, 480 x 1920</param>
    public SideSender(byte[] clear, string logFile) : base("副屏", logFile) { blank = clear; }
    protected override void Once(Action shown)
    {
        SidePanel p = null; Encoder enc = null; Flag stop = new(); try
        {
            p = new SidePanel(); p.Begin(blank, 60);   // it may play faster than pictures come: at the same speed they pile up slowly, half a second in four minutes
            Write("connected, " + p.Firmware); var meter = new Meter(); int waiting = 0; var q = p; enc = new Encoder(480, 1920, Fps, 6000, (b, n, i) => { double t = enc?.Made() ?? Now; if (stop.v) return; waiting = q.Show(b, n); meter.Add(Now - t); }); Line = enc;
            double begin = Now, tell = Now + 10; bool first = false; while (Go)
            {
                Thread.Sleep(50); if (enc.Broken != null) throw new Exception(enc.Broken); if (meter.Quiet > 5) throw new Exception("副屏没有接收画面"); if (!meter.Tell(out var n, out var ms)) continue; perSecond = n; delayMs = ms + waiting * 1000f / Fps; if (n > 0 && !first) { first = true; shown(); } if (Now > tell) { tell = Now + 10; Write($"{Now - begin:F0} s, {n:F1} per second, delay {delayMs:F0} ms, waiting {waiting}, {WindowsReadings.Left}"); }
            }
        }
        finally { stop.v = true; Line = null; Try(() => enc?.Close()); Try(() => p?.End()); Try(() => p?.Dispose()); if (p != null) Write("closed"); }
    }
    sealed class Flag { public volatile bool v; }
}
