using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

/// <summary>验收用的命令行入口，带显卡的 -batchmode（不要 -nographics），先按规矩停屏。
/// 出图：-executeMethod DaikokuShot.Save -hour 22 -car FD3S -seconds 1,11,14.4667,15 -out 目录 [-rain 0…1]。秒数从这台车的编排开头算，每个出两张：…_格.png 672×324、…_屏.png 2240×1080。-car 无 = 空场；-play 入_FD3S = 开进来的那段（直_FD3S：闭锁时直着开进来；过_FD3S：从右边那条道直着穿过去；离_FD3S：闭锁时安静开走），不写就是发车。-lift 0…1 = 警灯条升多少，不写就按时间线（要 -hour 21 到 21.5 才有警车）。
/// 耗时：-executeMethod DaikokuShot.Cost -hour 22 -car FD3S -out 目录，写 耗时.txt。</summary>
public static class DaikokuShot
{
    static string Arg(string name, string or) { var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, "-" + name); return i > 0 && i + 1 < a.Length ? a[i + 1] : or; }
    static float Num(string s) => float.Parse(s, CultureInfo.InvariantCulture);
    /// <summary>这个钟点、这台车走到第 t 秒的样子。板上的时间就是 hour，温度是固定的假数，跑几遍都一样。</summary>
    static DaikokuState At(float hour, string car, float t)
    {
        int i = Array.IndexOf(DaikokuShow.Names, car, 0, 4); var s = DaikokuShow.At(hour, (4 + i) % 4 * 86400.0 + hour * 3600.0 + t, false, Num(Arg("rain", "0")), new DaikokuOptions { cpu = 62, gpu = 41 });   // 不放动画时一天换一台：挑轮到它的那天，灯就跟着对了
        for (int k = 0; k < 4; k++) s.cars[k].visible = k == i; string play = Arg("play", car); int n = play == car ? (int)(DaikokuShow.Drive * DaikokuShow.Fps) : (Resources.Load<TextAsset>("Daikoku/排_" + play) is { } text ? JsonUtility.FromJson<DaikokuMotion>(text.text) : throw new Exception("没有这一段编排：" + play)).帧数;
        if (i >= 0) { s.cars[i].play = play; s.cars[i].frame = Mathf.Min(t * (float)DaikokuShow.Fps, n - 1); }
        if (s.siren) s.turn = t % 1; s.still = i < 0 && !s.siren; s.since = i < 0 ? -1 : play == car || play[0] == '离' ? t : play[0] == '过' ? DaikokuShow.Pass + t : (s.closed ? 24 : 30) + t; s.slot = 240; s.come = 31.5; s.burn = play == car; s.passAt = play[0] == '过' ? DaikokuShow.Pass : -1; if (Arg("lift", null) is { } lift) s.lift = Mathf.Clamp01(Num(lift)); s.key = (hour, car, play, s.still ? 0 : t, s.lift).GetHashCode(); return s;
    }
    static (DaikokuBox, DaikokuView, RenderTexture) Open(DaikokuState s)
    {
        if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) throw new Exception("要带显卡跑，去掉 -nographics");
        UnityEditor.ShaderUtil.allowAsyncCompilation = false;   // 编辑器默认边画边编，头几帧会是占位的青色
        var box = new DaikokuBox(); for (int i = 0; i < 3; i++) { box.Want(s); box.Tidy(true); }   // 三遍：缺白天的话，第二、三遍才去读顶替的黄昏、夜
        var r = new RenderTexture(2240, 1080, 0); r.Create(); return (box, new DaikokuView(box), r);
    }
    static void Read(RenderTexture r, Texture2D t) { var a = RenderTexture.active; RenderTexture.active = r; t.ReadPixels(new Rect(0, 0, t.width, t.height), 0, 0); RenderTexture.active = a; }

    public static void Save()
    {
        float hour = Num(Arg("hour", "22")); string car = Arg("car", "FD3S"), dir = Directory.CreateDirectory(Arg("out", "Shots")).FullName; var seconds = Arg("seconds", "1,11,14.4667,15").Split(',').Select(Num).ToArray();
        var (box, view, r) = Open(At(hour, car, seconds[0])); var big = new Texture2D(2240, 1080, TextureFormat.RGB24, false); var small = new Texture2D(672, 324, TextureFormat.RGB24, false);
        foreach (var t in seconds)
        {
            view.Draw(r, At(hour, car, t), 0, hour, 63_072_000_000 + hour * 3600.0 + t, true); Read(r, big); string f = $"{dir}/{car}_{hour:0.##}点_{t:00.00}秒"; File.WriteAllBytes(f + "_屏.png", big.EncodeToPNG());
            var p = big.GetPixels32(); var q = new Color32[672 * 324]; for (int y = 0; y < 324; y++) for (int x = 0; x < 672; x++) q[(323 - y) * 672 + x] = p[(1079 - (2 * y + 1) * 5 / 3) * 2240 + (2 * x + 1) * 5 / 3];   // 每格取正中的像素，3、3、4 怎么排都落在格子里
            small.SetPixels32(q); File.WriteAllBytes(f + "_格.png", small.EncodeToPNG()); UnityEngine.Debug.Log("大黑PA：出图 " + f);
        }
        Close(box, view, r); Object.DestroyImmediate(big); Object.DestroyImmediate(small);
    }
    public static void Cost()
    {
        float hour = Num(Arg("hour", "22")); string car = Arg("car", "FD3S"), dir = Directory.CreateDirectory(Arg("out", "Shots")).FullName; var (box, view, r) = Open(At(hour, car, 7)); var one = new Texture2D(1, 1, TextureFormat.RGB24, false);
        string Run(string what, string who, float from)   // 300 帧，从 from 秒起每帧走 1/30 秒
        {
            for (int i = 0; i < 20; i++) view.Draw(r, At(hour, who, from), 0, hour, 63_072_000_000 + hour * 3600.0 + from, true); Read(r, one); var all = Stopwatch.StartNew(); var main = new Stopwatch(); double worst = 0;
            for (int i = 0; i < 300; i++) { var s = At(hour, who, from + i / 30f); double was = main.Elapsed.TotalMilliseconds; main.Start(); view.Draw(r, s, 0, hour, 63_072_000_000 + hour * 3600.0 + from + i / 30f, true); main.Stop(); worst = Math.Max(worst, main.Elapsed.TotalMilliseconds - was); }
            Read(r, one); return $"{what}：主线程平均 {main.Elapsed.TotalMilliseconds / 300:F3} ms，最慢一帧 {worst:F3} ms；连显卡画完平均 {all.Elapsed.TotalMilliseconds / 300:F3} ms（显卡不会比它多）";
        }
        string text = SystemInfo.graphicsDeviceName + "\n" + Run("空场", "无", 0) + "\n" + Run(car + " 待机起步", car, 0) + "\n" + Run(car + " 烧胎到弹射", car, 7); File.WriteAllText(dir + "/耗时.txt", text); UnityEngine.Debug.Log("大黑PA：" + text);
        Close(box, view, r); Object.DestroyImmediate(one);
    }
    static void Close(DaikokuBox box, DaikokuView view, RenderTexture r) { view.Dispose(); box.Dispose(); r.Release(); Object.DestroyImmediate(r); }
}
