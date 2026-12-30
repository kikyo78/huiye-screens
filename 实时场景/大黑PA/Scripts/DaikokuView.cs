using System;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.Rendering;
using Random = System.Random;

/// <summary>把一个 DaikokuState 画成一帧。不建相机、不用 Transform：全部用 CommandBuffer 画进 672×324 的格子图，再点采样放大上屏。
/// 状态和上一帧一样时只做最后一步。公式和 08_实时/验算.py 逐项对过；位姿、灯、火照 07_发车/渲动.py，碎屑照 合片.py。</summary>
public sealed partial class DaikokuView : IDisposable
{
    const int W = 672, H = 324, CarW = 320, CarH = 200, WideW = 520, WideH = 240, Lamps = 32, Cars = 5;        // 车图盖住 320×200 格，一格 2×2 个点；同时有两台车（闭锁时警车停在近处，另一台开走）要 520×240 才都装得下（警灯升着，最多用到 512×228）；Lamps 同 Daikoku.hlsl
    static readonly float[] Stops = { 1.5f, 7.5f, 12, 20, 32 };                      // 探针的五个位置（a）
    /// <summary>一套光的常数（常数.json）。lamps：一盏 12 个数，头一盏给车投影。</summary>
    class Sky { public string name; public float[] lamps, fog, smoke; public float ev, power, board, dim; }
    /// <summary>一台车这一帧的样子。body：车轴（x 前 y 左 z 上）→ 场景坐标 (a,b,h)。角度是弧度。</summary>
    public struct Pose { public Matrix4x4 body; public float a, b, yaw, front, rear, steer, stop, fire; public Vector4 neon; }

    readonly DaikokuBox box; readonly DaikokuBoard board = new(); readonly CommandBuffer cb = new() { name = "大黑PA" }; readonly Sky[] skies = new Sky[3]; Material car, mix;
    RenderTexture carTex, shade, mirror, smokeShade, grid, tilt, half, glow1, eighth, glow2, final; int key, stage, went = -1, version = -1, aimed = -1; static DaikokuView latest;   // stage：除了人和车流，别的都没变就是同一个数；went：上一张里哪台车在走；latest：全局的着色器参数是谁最后设的
    readonly Vector4[] lampP = new Vector4[Lamps], lampD = new Vector4[Lamps], lampC = new Vector4[Lamps], foot = new Vector4[2], footAt = new Vector4[2], puff = new Vector4[3], neon = new Vector4[4], neonAt = new Vector4[2]; int lampN;
    readonly Pose[] poses = new Pose[Cars]; readonly DaikokuModel[] models = new DaikokuModel[Cars]; readonly bool[] cut = new bool[Cars];   // cut：这台车正穿过屏幕那层玻璃，要沿玻璃切开
    readonly float[] rise = new float[Cars], armTurn = new float[Cars];              // 警灯条抬高了几米、支臂转了几度
   
    const int People = 16; readonly DaikokuFigure[] figures = new DaikokuFigure[People]; readonly Vector4[] figureAt = new Vector4[People], figureDraw = new Vector4[People]; int figureN;
    string going; float[] smokeBox, smokeUp; GraphicsBuffer bits; int bitCount;               // 正在走的那台车：烟的裁剪框、碎屑
    Vector3 O, Rx, Ru, V; Vector2 ua, ub, marks; float far, MW, MH, a0, b0, lean, drop, level, leanL, leanR;   // 坐标和镜头（第 1 节）

    static readonly CustomSampler T车 = CustomSampler.Create("大黑PA 车", true), T影 = CustomSampler.Create("大黑PA 影和倒影", true), T车流 = CustomSampler.Create("大黑PA 车流", true), T合成 = CustomSampler.Create("大黑PA 合成", true), T光晕 = CustomSampler.Create("大黑PA 光晕", true), T出格 = CustomSampler.Create("大黑PA 出格", true), T上屏 = CustomSampler.Create("大黑PA 上屏", true);

    double rainTime; public DaikokuView(DaikokuBox box) => this.box = box;

    /// <summary>drift：防烧屏最多挪几个屏幕像素，0 = 不挪。</summary>
    public void Draw(RenderTexture screen, in DaikokuState s, float drift, float hour, double seconds, bool live)
    {
        if (!box.Ready) return; var active = RenderTexture.active; if (!mix) Setup(); if (aimed != box.Step) Aim();
        int k = box.Cast == null ? s.key : unchecked((s.key ^ DaikokuCrowd.Fill(s, hour, seconds, live, box.Cast, figures)) * 16777619);
        rainTime = live ? seconds : hour * 3600.0; if (Ride(hour, seconds, live, s) > 0 || s.rain > 0) k = unchecked((k ^ (live ? seconds.GetHashCode() : (int)(hour * 3600))) * 16777619);   // 路上有车、天上下雨，就每帧都在动
        if (key != k || version != box.Version || !final.IsCreated()) { bool same = stage == s.key && version == box.Version && latest == this && final.IsCreated() && carTex.IsCreated() && shade.IsCreated() && mirror.IsCreated(); if (latest != this) Aim(); key = k; stage = s.key; version = box.Version; latest = this; Paint(s, same); }
        double t = (DateTime.UtcNow - new DateTime(2026, 1, 1)).TotalSeconds * 2 * Math.PI / 10800;   // 同 FishView.DriftPhase：左右 3 小时一圈，上下 4.1 小时
        mix.SetVector(I.Shift, new Vector4(Mathf.Round(drift * (float)Math.Sin(t)), Mathf.Round(drift * (float)Math.Sin(t / 1.37 + 1.3)), 0, 0));
        T上屏.Begin(); bool srgb = GL.sRGBWrite; GL.sRGBWrite = false; Graphics.Blit(null, screen, mix, 8); GL.sRGBWrite = srgb; T上屏.End();   // final 里已经是屏上的字节，原样写进去
        RenderTexture.active = active;
    }
    public void Dispose()
    {
        foreach (var r in new[] { carTex, shade, mirror, smokeShade, grid, tilt, half, glow1, eighth, glow2, final }) if (r) { r.Release(); UnityEngine.Object.DestroyImmediate(r); }
        UnityEngine.Object.DestroyImmediate(car); UnityEngine.Object.DestroyImmediate(mix); board.Close(); bits?.Dispose(); cb.Release(); FleetClose(); SliceClose(); RainClose(); if (latest == this) latest = null;
    }

    /// <summary>车底氛围灯，默认都不开，关着的时候着色器整段跳过。car：DaikokuShow.Names 里第几台（0 A80、1 FD3S、2 NSX、3 R34，警车没有）；c：灯的颜色，a 是多亮 0–1，0 = 关。每帧都调也行，没变就什么也不做。</summary>
    public void Neon(int car, Color c) { Vector4 v = c.linear * (c.a * 13); if (neon[car] == v) return; neon[car] = v; version = -1; }   // version：下一帧整张重画，不然停着的画面要等尾气换号（两秒）才变

    void Setup()
    {
        car = new Material(Resources.Shader("DaikokuPA/Car")) { hideFlags = HideFlags.DontSave }; mix = new Material(Resources.Shader("DaikokuPA/Mix")) { hideFlags = HideFlags.DontSave };
        carTex = RT(CarW * 2, CarH * 2, RenderTextureFormat.ARGBHalf, "车", 32, 4); shade = RT(W, H, RenderTextureFormat.RG16, "影", 0, 4); mirror = RT(W, H, RenderTextureFormat.ARGBHalf, "倒影", 32); smokeShade = RT(84, 41, RenderTextureFormat.R8, "烟影"); grid = RT(W, H, RenderTextureFormat.ARGBHalf, "格子图"); tilt = RT(W, H, RenderTextureFormat.RGB111110Float, "移轴");
        half = RT(W / 2, H / 2, RenderTextureFormat.ARGBHalf, "亮部"); glow1 = RT(W / 2, H / 2, RenderTextureFormat.ARGBHalf, "小晕"); eighth = RT(84, 41, RenderTextureFormat.ARGBHalf, "亮部小"); glow2 = RT(84, 41, RenderTextureFormat.ARGBHalf, "大晕"); final = RT(W, H, RenderTextureFormat.ARGB32, "终格");
    }
    /// <summary>镜头和跟着画面走的常数。换视角要重来；全局的着色器参数被别人设过也要重来。</summary>
    void Aim()
    {
        var k = box.Const; aimed = box.Step; Array.Clear(skies, 0, skies.Length); going = null; var clear = k.Or("清晰带", 88, 205); mix.SetVector(I.Tilt, new Vector4(clear[0], clear[1], 1.7f, 3.6f));
        O = V3(k["O"]); Rx = V3(k["Rx"]); Ru = V3(k["Ru"]); V = V3(k["V"]); ua = V3(k["ua"]); ub = V3(k["ub"]); far = k["远"][0]; MW = k["MW"][0]; MH = k["MH"][0]; a0 = k["a0"][0]; b0 = k["b0"][0]; lean = k["斜"][0]; drop = k["落"][0]; level = k["平"][0]; leanL = k["框斜"][0]; leanR = k["框斜"][1]; Shader.SetGlobalVector(I.Level, new Vector4(level, leanL, leanR)); marks = new Vector2(k["胎印_a"][0], k["胎印_a"][1]); float u0 = k["u0"][0], u1 = k["u1"][0];
        G(I.O, O, 1 / far); G(I.Rx, Rx, u0); G(I.Ru, Ru, 1 / (u1 - u0)); G(I.V, V, MH); Shader.SetGlobalVector(I.Ua, new Vector4(ua.x, ua.y, a0, lean)); Shader.SetGlobalVector(I.Ub, new Vector4(ub.x, ub.y, b0, drop)); Shader.SetGlobalTexture(I.Unwrap, box.Unwrap);
        var r = k["探_粗糙"]; Shader.SetGlobalVector(I.Rough0, new Vector4(r[0], r[1], r[2], r[3])); Shader.SetGlobalVector(I.Rough1, new Vector4(r[1], r[2], r[3], r[4]));
    }
    static Vector3 V3(float[] v) => new(v[0], v[1], v.Length > 2 ? v[2] : 0);
    static void G(int id, Vector3 v, float w) => Shader.SetGlobalVector(id, new Vector4(v.x, v.y, v.z, w));
    static RenderTexture RT(int w, int h, RenderTextureFormat f, string n, int depth = 0, int msaa = 1) { var t = new RenderTexture(w, h, depth, f, RenderTextureReadWrite.Linear) { name = "大黑PA " + n, antiAliasing = msaa, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave }; t.Create(); return t; }
    Sky Get(string light)
    {
        int i = 0; while (skies[i] != null) { if (skies[i].name == light) return skies[i]; i++; }
        var k = box.Const; return skies[i] = new Sky { name = light, lamps = k["灯_" + light], fog = k["雾_" + light], smoke = k["烟标定_" + light], ev = k["曝光_" + light][0], power = k["灯强_" + light][0], board = k["字亮_" + light][0], dim = k["影强_" + light][0] };
    }

    // ---------------- 一帧 ----------------
    /// <summary>same：只有人或者车流在动。改装车、影子、倒影、烟都还是上一张里的，不重画。</summary>
    void Paint(in DaikokuState s, bool same)
    {
        var A = Get(s.lightA); var B = Get(s.lightB); float m = s.mix, power = Mathf.Lerp(A.power, B.power, m); int second = 0, scene = 0; if (!same) { lampN = 0; AddSky(A, 1 - m); second = lampN; if (m > 0) AddSky(B, m); scene = lampN; }
        int drawn = 0, go = same ? went : -1; float left = 1e9f, right = -1e9f, low = 1e9f, high = -1e9f; if (!same) footAt[0] = footAt[1] = neonAt[0] = neonAt[1] = puff[0] = puff[1] = puff[2] = Vector4.zero;
        for (int i = same ? Cars : 0; i < Cars; i++)
        {
            ref var c = ref s.cars[i]; models[i] = c.visible ? box.Car(c.name) : null; if (!models[i]) continue;
            if (c.frame < 0) poses[i] = Stand(c.a, c.b, c.yaw * Mathf.Deg2Rad, i < 4 ? 1 : 0); else if (box.Motion(c.play ?? c.name) is { } move) { poses[i] = At(move, c.frame); if (Leaves(c)) go = i; } else { models[i] = null; continue; }
            if (i < 4) poses[i].neon = neon[i] * power;   // 跟场景的灯一样调：白天 power 只有 .08，太阳底下看不出来
            var b = models[i].body.bounds; var top = models[i].lampBase ? models[i].lampBase.bounds : b; rise[i] = models[i].lampBase ? models[i].Lift(s.lift, out armTurn[i]) : 0;   // 后八个角是升着的灯条
            float l = 1e9f, r = -1e9f, d = 1e9f, u = -1e9f; cut[i] = false; for (int k = 0; k < 16; k++) { var e = k < 8 ? b : top; var at = poses[i].body.MultiplyPoint3x4(new Vector3((k & 1) > 0 ? e.max.z : e.min.z, (k & 2) > 0 ? -e.max.x : -e.min.x, k < 8 ? (k & 4) > 0 ? e.max.y : 0 : ((k & 4) > 0 ? e.max.y : e.min.y) + rise[i])); var q = Cell(at); var w = World(at); cut[i] |= w.y < Glass(w.x); l = Mathf.Min(l, q.x); r = Mathf.Max(r, q.x); d = Mathf.Min(d, q.y); u = Mathf.Max(u, q.y); }
            if (r > 0 && l < W && u > 0 && d < H) { left = Mathf.Min(left, Mathf.Max(l, 0)); right = Mathf.Max(right, Mathf.Min(r, W)); low = Mathf.Min(low, Mathf.Max(d, 0)); high = Mathf.Max(high, Mathf.Min(u, H)); }   // 只算画面以内的，不然开远了的车会把警车挤出车图
            if (drawn < 2) { ref var p = ref poses[i]; foot[drawn] = new Vector4(p.a, p.b, Mathf.Cos(p.yaw), Mathf.Sin(p.yaw)); footAt[drawn] = new Vector4(b.extents.z * .96f, b.extents.x * .9f, 1 - Mathf.SmoothStep(0, 1, (p.a - 23) / 7) * ((A.name == "夜" ? 1 - m : 0) + (B.name == "夜" ? m : 0)), 0); neonAt[drawn] = p.neon; }
            drawn++; if (i < 4 && c.frame < 0 && s.puff > 0) Puff(i, c.name, s.puff * 1.37f, 1); else if (i < 4 && Leaves(c) && !Smoky(c)) Puff(i, c.name, c.frame / (float)DaikokuShow.Fps, 1); else if (i < 4 && Quiet(c)) Puff(i, c.name, c.frame / (float)DaikokuShow.Fps, Mathf.Clamp01(3 - c.frame / (float)DaikokuShow.Fps));   // 安静开走的：头三秒有一点排气
        }
        for (int i = same ? Cars : 0; i < Cars; i++) if (models[i]) Shine(s, i, power); int shine = lampN;   // 先放湿地上映得出来的灯，再放只照亮地面的
        for (int i = same ? Cars : 0; i < Cars; i++) if (models[i] && s.cars[i].lamps) { float x = models[i].body.bounds.max.z, e = (i < 4 ? 12500 : 1600) * (.4f + .6f * Mathf.Max(0, Mathf.Cos(poses[i].yaw))) * power / (4 * Mathf.PI) * Dawn(s.cars[i]); for (int k = 1; k <= 2; k++) Add(poses[i].body, new Vector3(x + 3.6f * k, 0, 4.6f), new Vector3(.12f, 0, -1), new Vector3(1, .94f, .82f) * (e * (k == 1 ? 1 : .55f)), .8746f, .1254f); }
        went = go; if (!same) { Shader.SetGlobalVectorArray(I.LampP, lampP); Shader.SetGlobalVectorArray(I.LampD, lampD); Shader.SetGlobalVectorArray(I.LampC, lampC); Shader.SetGlobalVector(I.LampsAt, new Vector4(scene, shine, lampN, second)); }
        Shader.SetGlobalVector(I.Mix, new Vector4(m, Mathf.Pow(2, Mathf.Lerp(A.ev, B.ev, m)), s.rain, .5f));
        int cw = drawn > 1 ? WideW : CarW, ch = drawn > 1 ? WideH : CarH; if (drawn > 0 && carTex.width != cw * 2) { carTex.Release(); carTex.width = cw * 2; carTex.height = ch * 2; carTex.Create(); }
        var rect = drawn == 0 ? Vector4.zero : new Vector4(Mathf.Floor((left + right - cw) / 2), Mathf.Floor((low + high - ch) / 2), cw, ch); var all = new Vector4(0, 0, W, H);

        Shader.SetGlobalTexture(I.PlateA, box.Plate(s.lightA)); Shader.SetGlobalTexture(I.PlateB, box.Plate(s.lightB)); Shader.SetGlobalTexture(I.Albedo, box.Albedo); Shader.SetGlobalTexture(I.Pos, box.Position); Shader.SetGlobalTexture(I.Depth, box.Depth); Shader.SetGlobalTexture(I.Normal, box.Normal); cb.Clear();
        Shader.SetGlobalVector(I.FogA, new Vector4(A.fog[0], A.fog[1], A.fog[2], 1) * (A.fog[3] * (1 - m))); Shader.SetGlobalVector(I.FogB, new Vector4(B.fog[0], B.fog[1], B.fog[2], 1) * (B.fog[3] * m)); Shader.SetGlobalVector(I.FogAt, Vector4.Lerp(new Vector4(A.fog[4], A.fog[5]), new Vector4(B.fog[4], B.fog[5]), m));
        Shader.SetGlobalVector(I.Gone, Gone((A.name == "夜" ? 1 - m : 0) + (B.name == "夜" ? m : 0)));
        Cores(A, B, m); if (drawn > 0)
        {
            Shader.SetGlobalTexture(I.ProbeA, box.Probe(s.lightA)); Shader.SetGlobalTexture(I.ProbeB, box.Probe(s.lightB));
            cb.BeginSample(T车); To(carTex, rect); Draw(s, m, 0); Draw(s, m, 1); for (int i = 0; i < Cars; i++) if (models[i] && cut[i]) Slice(s.cars[i].name, poses[i].body, rect); cb.EndSample(T车);
            cb.BeginSample(T影); To(shade, all); if (second > 0) Shadow(s, 0, new Vector4(1, 0, 0, 0)); if (scene > second) Shadow(s, second, new Vector4(0, 1, 0, 0)); To(mirror, all); Draw(s, m, 3); cb.EndSample(T影);
        }
        cb.SetGlobalVector(I.Glass, new Vector4(MW / (3 * Mathf.PI), 0, 0, 0)); cb.BeginSample(T车流); Traffic(s, A, B, power); cb.EndSample(T车流);
        cb.BeginSample(T合成); if (!same) Smoke(s, A, B, go, power); board.Show(s.line1, s.line2); float t = go < 0 ? 0 : s.cars[go].frame / (float)DaikokuShow.Fps;
        mix.SetTexture(I.Normal, box.Normal); mix.SetTexture(I.Marks, box.Marks); mix.SetTexture(I.BoardUV, box.BoardUV); mix.SetTexture(I.Dots, board.tex);
        mix.SetTexture(I.CarTex, carTex); mix.SetTexture(I.Shade, shade); mix.SetTexture(I.Mirror, mirror); mix.SetTexture(I.SmokeShade, smokeShade); if (!same) mix.SetVector(I.CarRect, rect); mix.SetVector(I.Dim, new Vector4(A.dim, B.dim, 0, 0)); mix.SetVectorArray(I.Foot, foot); mix.SetVectorArray(I.FootAt, footAt); mix.SetVectorArray(I.Neon, neonAt); mix.SetVectorArray(I.Puff, puff);
        float letters = Mathf.Lerp(A.board, B.board, m) * s.glow; mix.SetVector(I.BoardGlow, new Vector4(letters, letters * .36f, letters * .012f, 0));
        float flame = 0; Vector4 tongue = default, mark = default;
        if (go >= 0)
        {
            ref var p = ref poses[go]; var move = box.Motion(s.cars[go].name); int f = (int)s.cars[go].frame; mark = new Vector4((p.a + move.尺.后轴 * Mathf.Cos(p.yaw) + .025f - marks.x) / (marks.y - marks.x), (t < move.时间表.射 ? Mathf.Clamp01((t - move.时间表.烧) / 3) : 1) * Mathf.Clamp01((move.时间表.完 - t) / 2.5f), 0, 0);   // 印子跟着后轮往前长；走远以后慢慢淡掉，不然下一台车停上来时会忽然没了
            if (p.fire > .3f) { flame = Rnd(f + .5f, .6f, 1.25f); var e = Tail(s.cars[go].name); Vector2 x = Cell(p.body.MultiplyPoint3x4(e)), y = Cell(p.body.MultiplyPoint3x4(e - new Vector3(.45f * flame, 0, 0))); tongue = new Vector4(x.x, x.y, y.x, y.y); }
        }
        mix.SetVector(I.Mark, mark); mix.SetFloat(I.Flame, flame); mix.SetVector(I.FlameAt, tongue);
        Rain(s.rain, rainTime, Mathf.Pow(2, Mathf.Lerp(A.ev, B.ev, m))); cb.SetRenderTarget(grid); Full(1); if (go >= 0 && bitCount > 0) { mix.SetBuffer(I.Bits, bits); mix.SetVector(I.BitsAt, new Vector4(t, Mathf.Pow(2, -Mathf.Lerp(A.ev, B.ev, m)), 0, 0)); cb.DrawProcedural(Matrix4x4.identity, mix, 2, MeshTopology.Triangles, bitCount * 6); } Crowd(A, B, m);
        cb.EndSample(T合成);

        cb.BeginSample(T光晕); cb.SetGlobalTexture(I.Grid, grid); cb.SetRenderTarget(tilt); Full(10); Drops(s.rain); cb.SetGlobalTexture(I.Grid, tilt); cb.SetRenderTarget(half); Full(3); cb.SetGlobalTexture(I.Half, half); cb.SetRenderTarget(glow1); Full(4); cb.SetRenderTarget(eighth); Full(5); cb.SetGlobalTexture(I.Half, eighth); cb.SetRenderTarget(glow2); Full(6); cb.EndSample(T光晕);
        cb.BeginSample(T出格); mix.SetTexture(I.Glow1, glow1); mix.SetTexture(I.Glow2, glow2); mix.SetTexture(I.LutA, box.Lut(s.lightA)); mix.SetTexture(I.LutB, box.Lut(s.lightB)); mix.SetTexture(I.Final, final); cb.SetRenderTarget(final); Full(7); cb.EndSample(T出格);
        Graphics.ExecuteCommandBuffer(cb);
    }
    void Full(int pass) => cb.DrawProcedural(Matrix4x4.identity, mix, pass, MeshTopology.Triangles, 3);
    void To(RenderTexture r, Vector4 rect) { cb.SetRenderTarget(r); cb.ClearRenderTarget(r.depth > 0, true, Color.clear); cb.SetGlobalVector(I.Rect, rect); }

    // ---------------- 车 ----------------
    /// <summary>pass：0 车身，1 玻璃，2 影，3 倒影（DaikokuCar.shader）。</summary>
    void Draw(in DaikokuState s, float m, int pass)
    {
        for (int i = 0; i < Cars; i++)
        {
            var d = models[i]; if (!d) continue; ref var p = ref poses[i]; bool on = s.cars[i].lamps; cb.SetGlobalVector(I.Glass, new Vector4(MW / (3 * Mathf.PI), cut[i] ? 1 : 0, 0, 0));
            if (pass != 2) { int k = 0; while (k < 3 && p.a > Stops[k + 1]) k++; cb.SetGlobalVector(I.ProbeAt, new Vector4(k * 6, k * 6 + 6, Mathf.Clamp01((p.a - Stops[k]) / (Stops[k + 1] - Stops[k])), m)); }
            if (pass == 1) { Part(d.glass, p.body, 1); if (d.lampCover) Part(d.lampCover, p.body * Up(rise[i]), 1); continue; }
            if (pass != 2)
            {
                cb.SetGlobalTexture(I.Color, d.Skin(s.cars[i].run)); cb.SetGlobalTexture(I.Bump, d.法); cb.SetGlobalTexture(I.Matter, d.质); cb.SetGlobalTexture(I.Glow, d.灯); cb.SetGlobalTexture(I.Beacon, d.警灯 ? d.警灯 : Texture2D.blackTexture);
                float dim = i < 4 ? 1 : s.cars[i].play?[0] == '出' ? Mathf.Lerp(1, .45f, Red(s.cars[i])) : .45f, tail = ((on ? 1.4f : 0) + .9f * p.stop) * dim, stop = ((on ? 1.4f : 0) + 1.6f * p.stop) * dim, turn = Mathf.Cos(s.turn * 2 * Mathf.PI), l = i == 4 && s.siren ? Red(s.cars[i]) : 0;
                cb.SetGlobalVector(I.NeonCar, p.neon); cb.SetGlobalVector(I.GlowHead, new Vector4(.86f, .93f, 1, 0) * (on ? 6.8f * Dawn(s.cars[i]) : 0)); cb.SetGlobalVector(I.GlowTail, new Vector4(1, .012f, .004f, 0) * tail); cb.SetGlobalVector(I.GlowStop, new Vector4(1, .012f, .004f, 0) * stop);
                cb.SetGlobalVector(I.GlowLeft, new Vector4(1, .012f, .006f, 0) * (l * (.21f + 1.23f * Mathf.Max(0, turn)))); cb.SetGlobalVector(I.GlowRight, new Vector4(1, .012f, .006f, 0) * (l * (.21f + 1.23f * Mathf.Max(0, -turn))));
            }
            Part(d.body, p.body, pass); for (int k = 0; k < 4; k++) Part(d.wheel[k], Wheel(p, d.hub[k], k < 2), pass);
            if (d.popL) { Part(d.popL, p.body * Pop(d.hingeL, d.axisL, on ? d.popAngle : 0), pass); Part(d.popR, p.body * Pop(d.hingeR, d.axisR, on ? d.popAngle : 0), pass); }
            if (d.lampBase) { var mid = d.armAt + new Vector3(0, 0, rise[i] / 2); Part(d.lampBase, p.body * Up(rise[i]), pass); cb.SetGlobalFloat(I.Under, .5f); if (d.armA) Part(d.armA, p.body * Pop(mid, Vector3.right, armTurn[i]), pass); if (d.armB) Part(d.armB, p.body * Pop(mid, Vector3.right, -armTurn[i]), pass); cb.SetGlobalFloat(I.Under, 0); }   // 绕 x（车头方向）转正的 = 左边抬起来
        }
    }
    void Part(Mesh mesh, in Matrix4x4 to, int pass) { cb.SetGlobalMatrix(I.Part, to); cb.DrawMesh(mesh, Matrix4x4.identity, car, 0, pass); }
    /// <summary>第 k 盏灯把车压平在路面上的影，写进 to 那个通道。</summary>
    void Shadow(in DaikokuState s, int k, Vector4 to) { cb.SetGlobalFloat(I.Cast, k); cb.SetGlobalVector(I.CastTo, to); Draw(s, 0, 2); }

    /// <summary>停着不动。</summary>
    public static Pose Stand(float a, float b, float yaw, float stop) => new() { a = a, b = b, yaw = yaw, stop = stop, body = Body(a, b, yaw, 0, 0, 0, 0) };
    /// <summary>编排里第 f 帧（带小数）。</summary>
    public static Pose At(DaikokuMotion m, float f)
    {
        const float r = Mathf.Deg2Rad; var p = new Pose { a = Mix(m.a, f), b = Mix(m.b, f), yaw = Mix(m.偏, f) * r, front = Mix(m.前转, f), rear = Mix(m.后转, f), steer = Mix(m.舵, f) * r, stop = Mix(m.刹, f), fire = Mix(m.火, f) }; int end = m.a.Length - 1; if (f > end) p.a += (f - end) * (m.a[end] - m.a[end - 1]);      // 放完了还往前开
        p.body = Body(p.a, p.b, p.yaw, Mix(m.仰, f) * r, Mix(m.倾, f) * r, Mix(m.升, f), m.尺.后轴 * .6f); return p;
    }
    static float Mix(float[] v, float f) { int i = Mathf.Min((int)f, v.Length - 1); return Mathf.Lerp(v[i], v[Mathf.Min(i + 1, v.Length - 1)], f - i); }
    /// <summary>车身：绕支点（后轴前移四成、离地 .30）仰、倾、升，再放到路上。左 = (sin 偏, −cos 偏)，因为 b 朝右。</summary>
    static Matrix4x4 Body(float a, float b, float yaw, float pitch, float roll, float lift, float pivot)
    {
        float cp = Mathf.Cos(pitch), sp = Mathf.Sin(pitch), cr = Mathf.Cos(roll), sr = Mathf.Sin(roll); var m = Rows(cp, -sp * sr, -sp * cr, 0, 0, cr, -sr, 0, sp, cp * sr, cp * cr, 0); var at = new Vector3(pivot, 0, .30f); var t = at - m.MultiplyPoint3x4(at); m.m03 = t.x; m.m13 = t.y; m.m23 = t.z + lift; return Road(a, b, yaw) * m;
    }
    /// <summary>车轮只跟车的位置和朝向走，不跟着车身仰、倾。</summary>
    public static Matrix4x4 Wheel(in Pose p, Vector3 hub, bool front)
    {
        float w = front ? p.front : p.rear, d = front ? p.steer : 0, cw = Mathf.Cos(w), sw = Mathf.Sin(w), cd = Mathf.Cos(d), sd = Mathf.Sin(d); return Road(p.a, p.b, p.yaw) * Rows(cd * cw, sd, cd * sw, hub.x, -sd * cw, cd, -sd * sw, hub.y, -sw, 0, cw, hub.z);
    }
    static Matrix4x4 Road(float a, float b, float yaw) { float c = Mathf.Cos(yaw), s = Mathf.Sin(yaw); return Rows(c, s, 0, a, s, -c, 0, b, 0, 0, 1, 0); }
    /// <summary>跳灯绕铰链抬起（右手系，罗德里格斯公式）。</summary>
    public static Matrix4x4 Pop(Vector3 at, Vector3 k, float degrees) { float c = Mathf.Cos(degrees * Mathf.Deg2Rad), s = Mathf.Sin(degrees * Mathf.Deg2Rad), q = 1 - c; return Rows(c + k.x * k.x * q, k.x * k.y * q - k.z * s, k.x * k.z * q + k.y * s, at.x, k.y * k.x * q + k.z * s, c + k.y * k.y * q, k.y * k.z * q - k.x * s, at.y, k.z * k.x * q - k.y * s, k.z * k.y * q + k.x * s, c + k.z * k.z * q, at.z); }
    static Matrix4x4 Up(float h) => Rows(1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, h);
    static Matrix4x4 Rows(float a, float b, float c, float d, float e, float f, float g, float h, float i, float j, float k, float l) => new() { m00 = a, m01 = b, m02 = c, m03 = d, m10 = e, m11 = f, m12 = g, m13 = h, m20 = i, m21 = j, m22 = k, m23 = l, m33 = 1 };
    /// <summary>排气管口，车轴（渲动.py 的「排」）。</summary>
    static Vector3 Tail(string name) => name switch { "FD3S" => new(-2.16f, -.53f, .20f), "A80" => new(-2.24f, .56f, .21f), "R34" => new(-2.30f, .40f, .21f), _ => new(-2.13f, .577f, .253f) };

    // ---------------- 灯 ----------------
    void AddSky(Sky k, float w) { var v = k.lamps; for (int i = 0; i + 11 < v.Length && lampN < Lamps; i += 12, lampN++) { lampP[lampN] = new Vector4(v[i], v[i + 1], v[i + 2], v[i + 3]); lampD[lampN] = new Vector4(v[i + 4], v[i + 5], v[i + 6], v[i + 7]); lampC[lampN] = new Vector4(v[i + 8] * w, v[i + 9] * w, v[i + 10] * w, v[i + 11]); } }
    /// <summary>车上的一盏灯。位置跟着斜切，方向不跟，和 打光.py 一样。edge：光锥边上的余弦（−2 = 四面都照），soft：从边到全亮的余弦差（0 = 面光）。</summary>
    void Add(in Matrix4x4 body, Vector3 p, Vector3 d, Vector3 c, float edge, float soft)
    {
        if (lampN >= Lamps) return; var q = World(body.MultiplyPoint3x4(p)); var n = body.MultiplyVector(d).normalized; lampP[lampN] = new Vector4(q.x, q.y, q.z, 1); lampD[lampN] = new Vector4(n.x * ua.x + n.y * ub.x, n.x * ua.y + n.y * ub.y, n.z, edge); lampC[lampN++] = new Vector4(c.x, c.y, c.z, soft);
    }
    /// <summary>从玻璃外面开进来的车，头半秒灯光慢慢亮起来：车还没露头，路面不能先整片闪一下。警车开走时警灯在 1.2 秒里暗下去。</summary>
    static float Dawn(in DaikokuCar c) => c.frame >= 0 && c.play != null && (c.play[0] is '入' or '直' or '过') ? Mathf.SmoothStep(0, 1, c.frame / 15) : 1;
    /// <summary>开远了的车：夜里远处没有灯，车身和雾一个颜色，看着像半透明的，再走又从远处那盏灯底下穿过去，车顶白一下。所以车身先没进黑里，只剩尾灯，尾灯再慢慢看不见。四个数是世界的 y（出口往里 23–30 米、35–43 米）。</summary>
    static Vector4 Gone(float night) => Vector4.Lerp(new Vector4(200, 210, 220, 230), new Vector4(33, 39, 44, 52), night);
    static float Red(in DaikokuCar c) => c.frame >= 0 && c.play != null && c.play[0] == '出' ? Mathf.SmoothStep(1, 0, c.frame / 36) : Dawn(c);
    /// <summary>尾灯、大灯、排气火光、警灯：瓦数换成每球面度的瓦数，点光和聚光除以 4π，面光除以 π。尾灯是 1.5 米宽的一条，拆成五段，湿地上的倒影才连成一片。</summary>
    void Shine(in DaikokuState s, int i, float power)
    {
        ref var p = ref poses[i]; ref var c = ref s.cars[i]; var b = models[i].body.bounds; float point = power / (4 * Mathf.PI), tail = i == 4 ? 0 : 11 * power / Mathf.PI * ((c.lamps ? .55f : 0) + 1.15f * p.stop) / 5;   // 警车没踩刹车，打光.py 不给它尾灯光
        if (tail > 0) for (int k = -2; k <= 2; k++) Add(p.body, new Vector3(b.min.z - .04f, k * .3f, .72f), new Vector3(-1, 0, -.45f), new Vector3(1, .02f, .01f) * tail, 0, 0);
        if (c.lamps) for (int k = -1; k <= 1; k += 2) { var head = new Vector3(b.max.z + .25f, k * .6f, .66f); var w = World(p.body.MultiplyPoint3x4(head)); Add(p.body, head, new Vector3(1, -.06f * k, -.075f), new Vector3(1, .93f, .80f) * ((i < 4 ? 1500 : 160) * point * Dawn(c) * Mathf.Clamp01(w.y - Glass(w.x))), .8829f, .1171f); }   // 灯头进了玻璃才亮：还在外面时车身压在玻璃上，正好贴着灯，会爆出一个白圆
        if (p.fire > 0 && c.frame >= 0) Add(p.body, Tail(c.name) + new Vector3(-.25f, 0, .05f), Vector3.down, new Vector3(1, .42f, .10f) * (95 / (4 * Mathf.PI) * p.fire * Rnd((int)c.frame, .6f, 1.2f)), -2, 1);
        if (i < 4 || !s.siren) return; float t = s.turn * 2 * Mathf.PI; var red = new Vector3(1, .02f, .012f) * Red(c); var beam = new Vector3(Mathf.Cos(t), Mathf.Sin(t), -.2f);   // 警灯：三成四面都照，其余是转着的一束，平均还是 340 瓦
        var at = new Vector3(-.1f, 0, 1.95f + rise[i]); Add(p.body, at, Vector3.down, red * (340 * .3f * point), -2, 1); Add(p.body, at, beam, red * (340 * 2.2f * point), .1f, .9f);
    }
    /// <summary>屏幕那层玻璃在世界 x 处的 y（中间一段圆弧，两边 45° 平板）。y 比它小就是在屏幕外面。</summary>
    float Glass(float x) { float r = MW / (3 * Mathf.PI); x = Mathf.Abs(x); return x < r * .70710678f ? r - Mathf.Sqrt(r * r - x * x) : x - r * .41421356f; }
    static float Rnd(float seed, float a, float b) => a + (b - a) * Mathf.Repeat(Mathf.Sin(seed * 12.9898f) * 43758.547f, 1);

    // ---------------- 烟、碎屑、尾气 ----------------
    void Smoke(in DaikokuState s, Sky A, Sky B, int go, float power)
    {
        if (go >= 0 && going != s.cars[go].name) { going = s.cars[go].name; smokeBox = (float[])box.Const["烟框_" + DaikokuBox.Smoked].Clone(); if (smokeBox.Length >= 6) { smokeUp = box.Const.Or("烟_挪", 0, 0); smokeBox[0] += smokeUp[0]; smokeBox[2] += smokeUp[0]; } Bits(box.Motion(going)); }
        if (go < 0 || smokeBox.Length < 6 || !Smoky(s.cars[go])) { Shader.SetGlobalVector(I.SmokeAt, Vector4.zero); return; }
        var a = box.Smoke(s.lightA); var lamp = box.SmokeLamp(); float f = (s.cars[go].frame - smokeBox[4]) / smokeBox[5], last = Mathf.Min(((Texture2DArray)a).depth, ((Texture2DArray)lamp).depth) - 1, k = Mathf.Clamp(f, 0, last); bool any = f > -1 && f < last + 1;
        Shader.SetGlobalTexture(I.SmokeA, a); Shader.SetGlobalTexture(I.SmokeB, box.Smoke(s.lightB)); Shader.SetGlobalTexture(I.SmokeLamp, lamp); Shader.SetGlobalVector(I.SmokeAt, new Vector4(Mathf.Floor(k), Mathf.Min(Mathf.Floor(k) + 1, last), k - Mathf.Floor(k), any ? 1 : 0)); Shader.SetGlobalVector(I.SmokeGain, new Vector4(A.smoke[0], B.smoke[0], 0, 0));
        float ten = Mathf.Clamp(s.cars[go].frame / 10f, 0, smokeUp.Length - 2); int n = (int)ten; float up = Mathf.Lerp(smokeUp[n + 1], smokeUp[Mathf.Min(n + 2, smokeUp.Length - 1)], ten - n);      // 换了视角，烟往上挪几格：起步时跟着排气管，每 10 帧一个数
        Shader.SetGlobalVector(I.SmokeBox, new Vector4(smokeBox[0], H - smokeBox[3] + up, 1 / (smokeBox[2] - smokeBox[0]), 1 / (smokeBox[3] - smokeBox[1])));   // 常数里从左上角数，这里从左下角数
        float stop = poses[go].stop, top = box.Const["烟灯顶_" + DaikokuBox.Smoked][0]; bool on = s.cars[go].lamps; mix.SetVector(I.SmokeTail, new Vector4(1, .02f, .01f, 0) * (top * Mathf.Lerp(A.smoke[1], B.smoke[1], s.mix) * (on ? 1 : 1.15f * stop / (.55f + 1.15f * stop)))); mix.SetVector(I.SmokeHead, new Vector4(1, .93f, .80f, 0) * (on ? top * Mathf.Lerp(A.smoke[2], B.smoke[2], s.mix) : 0));
        if (any) { cb.SetRenderTarget(smokeShade); Full(0); }
    }
    /// <summary>橡胶屑和沙粒：整段的一次算好，每帧只给时间，飞到哪由顶点着色器算。分布同 合片.py 的 碎屑，随机数不是同一串。</summary>
    void Bits(DaikokuMotion m)
    {
        var r = new Random(11); var v = new System.Collections.Generic.List<Vector4>(); float U() => 1 - (float)r.NextDouble(); float N() => Mathf.Sqrt(-2 * Mathf.Log(U())) * Mathf.Cos(2 * Mathf.PI * U());
        for (int i = 0; i < m.帧数; i++)
        {
            float mean = m.屑[i] / m.帧率, yaw = m.偏[i] * Mathf.Deg2Rad, c = Mathf.Cos(yaw), s = Mathf.Sin(yaw), x = m.尺.后轴 - .28f; int n = -1; for (float p = 1, end = Mathf.Exp(-mean); p > end; n++) p *= U();   // 泊松
            for (; n > 0; n--)
            {
                float y = (r.Next(2) * 2 - 1) * .76f + .09f * N(), speed = -1.5f * Mathf.Log(U() * U() * U()) - .25f * m.速[i], to = yaw + .32f * N();
                v.Add(new Vector4(i / (float)m.帧率, m.a[i] + x * c - y * s, m.b[i] + x * s + y * c, U())); v.Add(new Vector4(-speed * Mathf.Cos(to), -speed * Mathf.Sin(to), .4f + 3 * U(), .5f + .5f * U()));
            }
            if (i < m.时间表.射 * m.帧率 || m.速[i] < 2 || m.a[i] > 24) continue; float few = 1; n = -1; for (float end = Mathf.Exp(-.8f); few > end; n++) few *= U();   // 车冲过去卷起来的落叶
            for (; n > 0; n--) { int side = r.Next(2) * 2 - 1; v.Add(new Vector4(i / (float)m.帧率, m.a[i] + m.尺.后轴 - .3f + .3f * N(), m.b[i] + side * (.6f + .9f * U()), 1 + U())); v.Add(new Vector4(.3f * m.速[i] + .6f * N(), side * (.2f + .9f * U()), .25f + .65f * U(), .6f + .4f * U())); }
        }
        bits?.Dispose(); bits = null; bitCount = v.Count / 2; if (bitCount > 0) { bits = new GraphicsBuffer(GraphicsBuffer.Target.Structured, bitCount, 32); bits.SetData(v); }
    }
    /// <summary>这台车现在用不用烘好的烟：烘的是 FD3S，别的车排气口不在那里，烧胎（6.5 秒）以前用下面的三小团。</summary>
    static bool Leaves(in DaikokuCar c) => c.frame >= 0 && (c.play == null || c.play == c.name);   // 正在发车（开进来、开出去的不算）
    static bool Quiet(in DaikokuCar c) => c.play != null && c.frame >= 0 && c.play[0] == '离';   // 闭锁时安静地开走：不烧胎，所以不算 Leaves，胎印、火舌、烟、碎屑都没有
    static bool Smoky(in DaikokuCar c) => c.name == DaikokuBox.Smoked || c.frame >= 6.5f * DaikokuShow.Fps;
    /// <summary>围着看车的剪影人：一人一张小图，画在车和碎屑上面，烟在他们前面。边光的颜色在顶点着色器里按他站的地方有哪些灯来算。他们的影子在合成（第 1 个 Pass）里算，用的是同一组数，整条命令一起执行，所以在这里设也来得及。</summary>
    void Crowd(Sky A, Sky B, float m)
    {
        figureN = 0; if (box.Cast == null) { mix.SetVector(I.PeopleGrid, Vector4.zero); return; }
        for (int i = 0; i < People; i++) if (figures[i].draw >= 0 && figures[i].show > 0)   // 从远到近画
        {
            var f = figures[i];
            float z = Vector3.Dot(World(new Vector3(f.a, f.b, 0)), V); int j = figureN++; for (; j > 0 && figureDraw[j - 1].z > z; j--) { figureAt[j] = figureAt[j - 1]; figureDraw[j] = figureDraw[j - 1]; }
            figureAt[j] = new Vector4(f.a, f.b, f.h, f.show); figureDraw[j] = new Vector4(f.draw, f.flip ? 1 : 0, z, f.lamp);
        }
        mix.SetTexture(I.People, box.People); mix.SetVectorArray(I.PeopleAt, figureAt); mix.SetVectorArray(I.PeopleDraw, figureDraw); mix.SetVector(I.PeopleGrid, new Vector4(box.Cast.列, box.Cast.行, figureN, Mathf.Pow(2, -Mathf.Lerp(A.ev, B.ev, m)))); if (figureN > 0) cb.DrawProcedural(Matrix4x4.identity, mix, 9, MeshTopology.Triangles, figureN * 6);
    }
    /// <summary>排气口冒的三小团尾气，一团活 .9 秒。停着的时候 time 两秒才变一次。show：露多少。</summary>
    void Puff(int i, string name, float time, float show)
    {
        for (int k = 0; k < 3; k++) { float run = time / .9f + k / 3f, seed = Mathf.Floor(run), age = run - seed; var p = Tail(name) + new Vector3(-.1f - .8f * age, .15f * Rnd(seed + k * 3.1f, -1, 1) * age, .28f * age); var q = Cell(poses[i].body.MultiplyPoint3x4(p)); puff[k] = new Vector4(q.x, q.y, (.07f + .26f * age) * W / MW, .30f * (1 - age) * show); }
    }

    // ---------------- 坐标（第 1 节） ----------------
    Vector3 World(Vector3 q) { float x = (q.x - a0) * ua.x + (q.y - b0) * ub.x, y = (q.x - a0) * ua.y + (q.y - b0) * ub.y; return new Vector3(x, y, q.z - lean * y - drop); }
    /// <summary>场景坐标 → 格子（从左下角数）。和 Daikoku.hlsl 的 Unwrap 是同一回事，这里不查表，直接从 u 解弯屏（中间一段圆弧，两边 45° 的平板）。</summary>
    public Vector2 Cell(Vector3 scene)
    {
        var p = World(scene) - O; float k = 1 / (1 - Vector3.Dot(p, V) / far), u = Vector3.Dot(p, Rx) * k, v = Vector3.Dot(p, Ru) * k, r = MW / (3 * Mathf.PI), h = Mathf.Sqrt(.5f), turn = Mathf.Asin(Mathf.Clamp((u - (r - O.y) * Rx.y) / r, -1, 1)) + Mathf.Atan2(Rx.y, Rx.x), x, y, X;
        if (Mathf.Abs(turn) <= Mathf.PI / 4) { x = r * Mathf.Sin(turn); y = r - r * Mathf.Cos(turn); X = turn * r; } else { float side = turn > 0 ? 1 : -1, w = (u - side * h * r * Rx.x - (r - h * r - O.y) * Rx.y) / (h * (side * Rx.x + Rx.y)); x = side * h * (r + w); y = r - h * r + h * w; X = side * (r * Mathf.PI / 4 + w); }
        return new Vector2((X / MW + .5f) * W, (((v - x * Ru.x - (y - O.y) * Ru.y) / Ru.z + (x < 0 ? leanL : leanR) * y + level) / MH + .5f) * H);
    }

    static class I
    {
        static int Id(string s) => Shader.PropertyToID("_Daikoku" + s);
        public static readonly int O = Id("O"), Rx = Id("Rx"), Ru = Id("Ru"), V = Id("V"), Ua = Id("Ua"), Ub = Id("Ub"), Unwrap = Id("Unwrap"), Rough0 = Id("Rough0"), Rough1 = Id("Rough1"), Shift = Id("Shift"), Glass = Id("Glass"), Level = Id("Level"),
            LampP = Id("LampP"), LampD = Id("LampD"), LampC = Id("LampC"), LampsAt = Id("Lamps"), Dim = Id("Dim"), Mix = Id("Mix"), FogA = Id("FogA"), FogB = Id("FogB"), FogAt = Id("FogAt"), ProbeA = Id("ProbeA"), ProbeB = Id("ProbeB"), ProbeAt = Id("ProbeAt"), Depth = Id("Depth"),
            Part = Id("Part"), Under = Id("Under"), Rect = Id("Rect"), Color = Id("Color"), Bump = Id("Bump"), Matter = Id("Matter"), Glow = Id("Glow"), Beacon = Id("Beacon"), GlowHead = Id("GlowHead"), GlowTail = Id("GlowTail"), GlowStop = Id("GlowStop"), GlowLeft = Id("GlowLeft"), GlowRight = Id("GlowRight"), Cast = Id("Cast"), CastTo = Id("CastTo"),
            PlateA = Id("PlateA"), Gone = Id("Gone"), PlateB = Id("PlateB"), Albedo = Id("Albedo"), Normal = Id("Normal"), Pos = Id("Pos"), Marks = Id("Marks"), BoardUV = Id("BoardUV"), Dots = Id("Dots"), CarTex = Id("CarTex"), Shade = Id("Shade"), Mirror = Id("Mirror"), SmokeShade = Id("SmokeShade"), CarRect = Id("CarRect"), Foot = Id("Foot"), FootAt = Id("FootAt"), Neon = Id("Neon"), NeonCar = Id("NeonCar"), Puff = Id("Puff"),
            BoardGlow = Id("BoardGlow"), Mark = Id("Mark"), Flame = Id("Flame"), FlameAt = Id("FlameAt"), Bits = Id("Bits"), BitsAt = Id("BitsAt"), People = Id("People"), PeopleAt = Id("PeopleAt"), PeopleDraw = Id("PeopleDraw"), PeopleGrid = Id("PeopleGrid"), Grid = Id("Grid"), Tilt = Id("Tilt"), Traffic = Id("Traffic"), Taxi = Id("Taxi"), TrafficOn = Id("TrafficOn"), Ride = Id("Ride"), RideAt = Id("RideAt"), Guest = Id("Guest"), GuestAt = Id("GuestAt"), RideLight = Id("RideLight"), Paint = Id("Paint"), Sun = Id("Sun"), Sky = Id("Sky"), SkyAt = Id("SkyAt"), Slice = Id("Slice"), SliceInk = Id("SliceInk"), SliceTo = Id("SliceTo"), SliceLo = Id("SliceLo"), SliceN = Id("SliceN"), SliceTint = Id("SliceTint"), SliceRect = Id("SliceRect"), RainMap = Id("RainMap"), RainBox = Id("RainBox"), RainAt = Id("RainAt"), RainN = Id("RainN"), Drips = Id("Drips"), RoadA = Id("RoadA"), RoadB = Id("RoadB"), RoadC = Id("RoadC"), RoadD = Id("RoadD"), RoadSun = Id("RoadSun"), Half = Id("Half"), Glow1 = Id("Glow1"), Glow2 = Id("Glow2"), LutA = Id("LutA"), LutB = Id("LutB"), Final = Id("Final"),
            SmokeA = Id("SmokeA"), SmokeB = Id("SmokeB"), SmokeLamp = Id("SmokeLamp"), SmokeAt = Id("SmokeAt"), SmokeBox = Id("SmokeBox"), SmokeGain = Id("SmokeGain"), SmokeTail = Id("SmokeTail"), SmokeHead = Id("SmokeHead");
    }
}
