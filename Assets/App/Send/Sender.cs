using System;
using System.IO;
using System.Threading;
using UnityEngine;

/// <summary>Puts the picture of one output onto its real screen, on a thread of its own: connects, watches, cleans up, begins again when the connection was cut. A new kind of screen: derive from this and write Once.</summary>
public abstract class Sender
{
    public enum Stage { Off, Connecting, Showing, Waiting }
    public const int Fps = 30;
    public volatile Stage stage = Stage.Off; public volatile string note = ""; public volatile float perSecond, delayMs; public volatile int breaks;   // what the window shows
    protected volatile bool want, quit; readonly AutoResetEvent wake = new(false); readonly string log, name; Thread boss; long untilBits = BitConverter.DoubleToInt64Bits(double.MaxValue);
    protected double Until { get => BitConverter.Int64BitsToDouble(Interlocked.Read(ref untilBits)); set => Interlocked.Exchange(ref untilBits, BitConverter.DoubleToInt64Bits(value)); } protected static double Now => Encoder.Now;
    protected Sender(string title, string logFile) { name = title; log = logFile; }
    public bool On => want;
    /// <summary>What is wrong with the screen itself, "" = a screen this program knows is connected. Nothing is sent then.</summary>
    public virtual string Missing => "";
    /// <summary>On or off. seconds: end by itself after that time (0 = not).</summary>
    public void Set(bool on, double seconds = 0) { Until = on && seconds > 0 ? Now + seconds : double.MaxValue; want = on; if (on && boss == null) { boss = new Thread(Boss) { IsBackground = true, Name = name }; boss.Start(); } wake.Set(); }

    /// <summary>The encoder of the connection that stands now; pictures go there.</summary>
    volatile Encoder line; Encoder old; protected Encoder Line { set => line = value; }
    /// <summary>Main thread, once a frame after the picture is finished.</summary>
    public void Frame(RenderTexture picture, bool turned = false) { var l = line; if (old != null && old != l) { old.Release(); old = null; } if (l == null) return; old = l; l.Frame(picture, turned); }
    public void Close() { quit = true; want = false; wake.Set(); if (boss != null && !boss.Join(6000)) Write("did not end in time"); boss = null; old?.Release(); old = null; }

    /// <summary>Why nothing may be sent at the moment; "" = all is well.</summary>
    protected virtual string Danger() => "";
    /// <summary>One connection from beginning to end. Returns when it is no longer wanted, throws when something is wrong. shown: call it when the first picture is on the screen.</summary>
    protected abstract void Once(Action shown);
    protected bool Go => want && !quit && Now < Until;
    protected void Write(string s) { try { lock (gate) { if (File.Exists(log) && new FileInfo(log).Length > 1 << 20) { File.Delete(log + ".old"); File.Move(log, log + ".old"); } File.AppendAllText(log, DateTime.Now.ToString("MM-dd HH:mm:ss ") + name + ": " + s + "\n"); } } catch (Exception) { } } static readonly object gate = new();
    void Boss()
    {
        int tries = 0; while (!quit)
        {
            if (Now >= Until) { want = false; Until = double.MaxValue; Write("time is up"); } if (!want) { stage = Stage.Off; note = ""; tries = 0; wake.WaitOne(500); continue; }
            var d = Missing; if (d == "") d = Danger(); if (d != "") { if (note != d) Write("waiting: " + d); stage = Stage.Waiting; note = d; wake.WaitOne(500); continue; }
            stage = Stage.Connecting; if (tries == 0) note = "正在连接"; bool worked = false; string last = note; try { Once(() => { worked = true; stage = Stage.Showing; note = ""; }); } catch (Exception e) { note = e.Message; if (e.Message != last) Write("cut: " + e.Message); } line = null; perSecond = delayMs = 0; if (!Go) continue;
            if (worked) { tries = 0; breaks++; } stage = Stage.Waiting; wake.WaitOne(Math.Min(15000, 1000 << Math.Min(tries++, 4)));
        }
        stage = Stage.Off;
    }
    protected static void Try(Action a) { try { a(); } catch (Exception) { } }

    /// <summary>Counts pictures and their delay; told once a second.</summary>
    protected sealed class Meter
    {
        readonly object gate = new(); int n; double sum, last = Now, told = Now; public void Add(double delay) { lock (gate) { n++; sum += delay; last = Now; } } public double Quiet { get { lock (gate) return Now - last; } }
        public bool Tell(out float perSecond, out float ms) { lock (gate) { double t = Now - told; perSecond = ms = 0; if (t < 1) return false; perSecond = (float)(n / t); ms = n > 0 ? (float)(sum / n * 1000) : 0; n = 0; sum = 0; told = Now; return true; } }
    }
}
