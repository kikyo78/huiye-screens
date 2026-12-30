using System;
using UnityEngine;

/// <summary>把 DaikokuDash 画到副屏上（480×1920）。素材是 Resources/Daikoku/台_*，异步读，关页时放掉；画法在 DaikokuDash.shader。</summary>
public sealed class DaikokuDashView : IDisposable
{
    static readonly string[] Names = { "引用", "台_层", "台_挡", "台_盘", "台_墨", "台_字", "台_戏", "台_点" }; static DaikokuDashView live;
    readonly ResourceRequest[] loads = Array.ConvertAll(Names, n => Resources.LoadAsync("Daikoku/" + n)); readonly DaikokuDash dash = new(); readonly byte[] dots = new byte[DaikokuDots.W * DaikokuDots.H];
    DaikokuEngine engine; DaikokuDots font; Material mat; static readonly UnityEngine.Profiling.CustomSampler T = UnityEngine.Profiling.CustomSampler.Create("大黑PA 中控", true); RenderTexture one, halo, wide, half; Texture2D board; double last; (bool, int, int, int, int) said; bool ready, missing;
    public DaikokuDashView() => live = this;

    public bool Ready
    {
        get
        {
            if (ready || missing) return ready; foreach (var l in loads) if (!l.isDone) return false;
            for (int i = 0; i < loads.Length; i++) if (!loads[i].asset) { missing = true; Debug.LogError("大黑PA：没有 Resources/Daikoku/" + Names[i]); } if (missing) return false;
            engine = JsonUtility.FromJson<DaikokuEngine>(((TextAsset)loads[6].asset).text); font = JsonUtility.FromJson<DaikokuDots>(((TextAsset)loads[7].asset).text);
            mat = new Material(Resources.Shader("DaikokuPA/Dash")) { hideFlags = HideFlags.DontSave }; mat.SetTexture(I.Layers, (Texture)loads[1].asset); mat.SetTexture(I.Lever, (Texture)loads[2].asset); mat.SetTexture(I.Dial, (Texture)loads[3].asset); mat.SetTexture(I.Ink, (Texture)loads[4].asset); mat.SetTexture(I.Font, (Texture)loads[5].asset);
            board = new Texture2D(DaikokuDots.W, DaikokuDots.H, TextureFormat.R8, false, true) { name = "音响屏", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave }; mat.SetTexture(I.Dots, board);
            one = RT(480, 1920, "台"); halo = RT(120, 480, "台亮部"); half = RT(120, 480, "台晕半"); wide = RT(120, 480, "台晕"); mat.SetTexture(I.One, one); return ready = true;
        }
    }
    static RenderTexture RT(int w, int h, string n) { var t = new RenderTexture(w, h, 0, RenderTextureFormat.RGB111110Float, RenderTextureReadWrite.Linear) { name = "大黑PA " + n, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave }; t.Create(); return t; }

    /// <summary>drift：防烧屏最多挪几个像素，0 = 不挪。每帧都画：指针一直在微微地抖。</summary>
    public void Draw(RenderTexture screen, in DaikokuState s, double seconds, float cpuTemp, float gpuTemp, float cpuUse, float gpuUse, float ramUse, float drift)
    {
        if (!Ready) return; var active = RenderTexture.active; bool srgb = GL.sRGBWrite; GL.sRGBWrite = false;
        dash.Step(s, engine, seconds, (float)(seconds - last), cpuTemp, gpuTemp, cpuUse, gpuUse, ramUse); last = seconds; var say = (dash.sign, dash.minute, dash.cpuLoad, dash.gpuLoad, dash.ramLoad); if (!say.Equals(said) || !board.isReadable) { said = say; dash.Write(font, dots); board.SetPixelData(dots, 0); board.Apply(false); }
        for (int i = 0; i < DaikokuDash.Lamps; i++) lamp[i] = At(dash.lamp, i); for (int i = 0; i < 4; i++) bars[i] = At(dash.bars, i); for (int i = 0; i < 3; i++) digits[i] = At(dash.digits, i);
        mat.SetVectorArray(I.Lamp, lamp); mat.SetVectorArray(I.Bars, bars); mat.SetVectorArray(I.Digits, digits); mat.SetVector(I.Needle, At(dash.needle, 0)); mat.SetVector(I.At, new Vector4(dash.x, dash.y, dash.lever, dash.light));
        T.Begin(); Graphics.Blit(null, one, mat, 0); Graphics.Blit(null, halo, mat, 1); mat.SetTexture(I.Halo, halo); mat.SetVector(I.Step, new Vector4(1, 0)); Graphics.Blit(null, half, mat, 2); mat.SetTexture(I.Halo, half); mat.SetVector(I.Step, new Vector4(0, 1)); Graphics.Blit(null, wide, mat, 2);
        double t = (DateTime.UtcNow - new DateTime(2026, 1, 1)).TotalSeconds * 2 * Math.PI / 10800;   // 同 DaikokuView：左右 3 小时一圈，上下 4.1 小时
        mat.SetTexture(I.Halo, halo); mat.SetTexture(I.Wide, wide); mat.SetVector(I.To, new Vector4(screen.width, screen.height, Mathf.Round(drift * (float)Math.Sin(t)), Mathf.Round(drift * (float)Math.Sin(t / 1.37 + 1.3)))); Graphics.Blit(null, screen, mat, 3); T.End();
        GL.sRGBWrite = srgb; RenderTexture.active = active;
    }
    readonly Vector4[] lamp = new Vector4[DaikokuDash.Lamps], bars = new Vector4[4], digits = new Vector4[3];
    static Vector4 At(float[] v, int i) => new(v[i * 4], v[i * 4 + 1], v[i * 4 + 2], v[i * 4 + 3]);
    public void Dispose()
    {
        if (live == this) live = null; foreach (var l in loads) if (l.isDone) Drop(l.asset); else l.completed += r => { if (live == null) Drop(((ResourceRequest)r).asset); };   // 还在读的停不下来，读完再放；那时页面又开了就留给它
        foreach (var r in new[] { one, halo, wide, half }) if (r) { r.Release(); UnityEngine.Object.DestroyImmediate(r); } if (mat) UnityEngine.Object.DestroyImmediate(mat); if (board) UnityEngine.Object.DestroyImmediate(board);
    }
    static void Drop(UnityEngine.Object o) { if (o && o is not DaikokuRefs) Resources.UnloadAsset(o); }   // 引用两页共用，很小，留着
    static class I
    {
        static int Id(string s) => Shader.PropertyToID("_DaikokuDash" + s);
        public static readonly int Layers = Id("Layers"), Lever = Id("Lever"), Dial = Id("Dial"), Ink = Id("Ink"), Font = Id("Font"), Dots = Id("Dots"), Lamp = Id("Lamp"), Bars = Id("Bars"), Digits = Id("Digits"), Needle = Id("Needle"), At = Id("At"), One = Id("One"), Halo = Id("Halo"), Wide = Id("Wide"), Step = Id("Step"), To = Id("To");
    }
}
