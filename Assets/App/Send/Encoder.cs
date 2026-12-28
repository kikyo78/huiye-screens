using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Live H.264 from a render texture: the graphics card turns the picture into video format (NV12), ffmpeg encodes it on the card, every finished picture is handed on in order. Used by both screens.</summary>
public sealed class Encoder
{
    public static double Now => Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;
    readonly int w, h, fps, bytes; readonly Process ff; readonly Action<byte[], int, int> done; readonly BlockingCollection<(byte[] d, double t)> full = new(3); readonly ConcurrentQueue<byte[]> free = new(); readonly ConcurrentQueue<double> times = new(); readonly BlockingCollection<int> sizes = new(); volatile bool closed; volatile string broken, said = "";
    /// <summary>null = all is well.</summary>
    public string Broken => broken == null ? null : (broken + " " + said).Trim();

    /// <param name="picture">data, length, number; called on a thread of its own, one after the other</param>
    public Encoder(int width, int height, int rate, int kbit, Action<byte[], int, int> picture)
    {
        w = width; h = height; fps = rate; bytes = w * h * 3 / 2; done = picture; for (int i = 0; i < 4; i++) free.Enqueue(new byte[bytes]); const string Colour = "-color_range tv -colorspace bt709 -color_primaries bt709 -color_trc bt709";
        ff = Child.Start(new ProcessStartInfo(Ffmpeg ?? throw new Exception("没有找到 ffmpeg.exe"), $"-hide_banner -loglevel error -f rawvideo -pix_fmt nv12 {Colour} -s {w}x{h} -r {fps} -i - {Codec} -b:v {kbit}k -maxrate {kbit}k -bufsize {kbit * 4 / fps}k -g {fps * 2} -bf 0 {Colour} -flush_packets 1 -stats_mux_pre:v pipe:2 -stats_mux_pre_fmt:v \"{{size}}\" -f h264 -") { RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true });
        // ffmpeg tells the length of every picture here: so it can be handed on at once, without waiting for the next one
        ff.ErrorDataReceived += (_, e) => { if (e.Data == null) sizes.CompleteAdding(); else if (int.TryParse(e.Data, out var n)) { try { sizes.Add(n); } catch (InvalidOperationException) { } } else if (said.Length < 400) said += e.Data + " "; };
        ff.BeginErrorReadLine(); Run("encoder in", Feed); cutter = Run("encoder out", Cut);
    }
    readonly Thread cutter; Thread Run(string n, Action a) { var t = new Thread(() => { try { a(); if (!closed) broken ??= n + " ended"; } catch (Exception e) { if (!closed) broken ??= e.Message; } }) { IsBackground = true, Name = n }; t.Start(); return t; }
    /// <summary>When no new picture comes for a while (a file dialog is open, a large film is loading), the last one is sent again: the screens would otherwise think the connection is dead. After a minute it stops: then this program hangs, and old numbers are worse than none.</summary>
    void Feed() { using var s = ff.StandardInput.BaseStream; byte[] last = null; int again = 0; while (!full.IsCompleted) { if (full.TryTake(out var x, 400)) { if (last != null) free.Enqueue(last); last = x.d; again = 0; times.Enqueue(x.t); } else if (last == null || closed || ++again > 150) continue; else times.Enqueue(Now); s.Write(last, 0, last.Length); s.Flush(); } }
    /// <summary>When the picture that comes out next was drawn.</summary>
    public double Made() => times.TryDequeue(out var t) ? t : Now;
    void Cut()
    {
        var s = ff.StandardOutput.BaseStream; var b = new byte[1 << 20]; int n = 0; foreach (var size in sizes.GetConsumingEnumerable()) { if (size > b.Length) { if (size > 8 << 20) throw new IOException("picture too large"); b = new byte[size * 2]; } for (int o = 0; o < size;) { int r = s.Read(b, o, size - o); if (r <= 0) return; o += r; } if (closed) return; done(b, size, n++); }
    }

    // ---------- main thread ----------
    RenderTexture nv12; int asked; bool leave; double nextAt; static readonly int Nv = Shader.PropertyToID("_Nv");
    /// <summary>Call once a frame with the finished picture. Leaves pictures out when the encoder is behind. turned: a screen that lies on its side gets its picture turned by 90 degrees.</summary>
    public void Frame(RenderTexture picture, bool turned = false)
    {
        if (closed || asked > 2 || free.IsEmpty) return; double t = Now; if (t < nextAt - .25 / fps) return; nextAt = Math.Max(nextAt + 1.0 / fps, t - .5 / fps);
        if (!nv12) nv12 = new RenderTexture(w, h * 3 / 2, 0, RenderTextureFormat.R8, RenderTextureReadWrite.Linear) { name = "NV12 " + w, filterMode = FilterMode.Point }; var a = RenderTexture.active; Pen.Mat.SetVector(Nv, new Vector4(w, h, turned ? 1 : 0, 0)); Graphics.Blit(picture, nv12, Pen.Mat, 6); RenderTexture.active = a; asked++;
        AsyncGPUReadback.Request(nv12, 0, r => { asked--; if (leave) Release(); if (r.hasError || closed || !free.TryDequeue(out var d)) return; r.GetData<byte>().CopyTo(d); try { if (!full.TryAdd((d, t))) free.Enqueue(d); } catch (InvalidOperationException) { } });
    }
    /// <summary>The texture belongs to the main thread. It stays until the graphics card has answered every copy that was asked for.</summary>
    public void Release() { leave = true; if (asked > 0) return; if (nv12) { nv12.Release(); UnityEngine.Object.Destroy(nv12); nv12 = null; } }
    public void Close() { if (closed) return; closed = true; full.CompleteAdding(); sizes.CompleteAdding(); Child.End(ff); if (cutter != null && Thread.CurrentThread != cutter) cutter.Join(1500); }   // after this no picture is handed on any more

    static string Ffmpeg => new[] { AppDomain.CurrentDomain.BaseDirectory }.Concat((Environment.GetEnvironmentVariable("PATH") ?? "").Split(';')).Where(p => p.Trim() != "").Select(p => { try { return Path.Combine(p.Trim().Trim('"'), "ffmpeg.exe"); } catch (ArgumentException) { return ""; } }).Where(p => p.IndexOf(@"chocolatey\bin", StringComparison.OrdinalIgnoreCase) < 0).FirstOrDefault(File.Exists);   // Chocolatey only has a starter there; ending it would leave the real ffmpeg running
    /// <summary>Encoder of the graphics card; only the NVIDIA one has been tried on the real screens so far.</summary>
    static string Codec = "-c:v h264_nvenc -preset p3 -tune ull -zerolatency 1 -delay 0 -rc cbr -profile:v main -aud 1";
    /// <summary>Main thread, at start.</summary>
    public static void Choose() { var v = SystemInfo.graphicsDeviceVendor.ToLowerInvariant(); if (v.Contains("nvidia")) return; Codec = v.Contains("amd") || v.Contains("ati") ? "-c:v h264_amf -usage ultralowlatency -rc cbr -aud 1" : v.Contains("intel") ? "-c:v h264_qsv -preset veryfast -async_depth 1 -aud 1" : "-c:v libx264 -preset ultrafast -tune zerolatency -x264-params aud=1"; }
}
