using System;
using DaFeiYu;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

/// <summary>两台相机和合成：水冷屏的「眼睛」（离轴透视，画进 1416×1114×清晰度 的 HDR 图，再按弯屏解析映射到 2240×1080），
/// 副屏厨房（正交，480×1920，1:1）。相机 enabled=false，只在这里手动 Render()；渲染前设全局量和灯、渲染后还原（D4、D9）。
/// 预制体根节点就是本组件；书桌世界在 desk、厨房在 kitchen，各用独立层号；所有渲染器不用第 0 位渲染层。</summary>
public class FishView : MonoBehaviour
{
    public const int DeskLayer = 29, KitchenLayer = 30;   // 只用编号，不改 TagManager（A 6.4）
    public const uint RenderBit = 2, HerBit = 8, LampBit = 16, DynBit = 32;   // 渲染层第 1 位：本世界所有东西（D9：不用第 0 位）；第 3 位：只有她（笔记本屏幕光这类只照她的小灯用）；第 4 位：台灯那盏灯自己（FishEnv 靠它认灯）；第 5 位：会动的道具（和她一起给台灯投影，静止的影子已经烘好）
    public const int ScreenW = 2240, ScreenH = 1080;

    [Header("两个世界（FishSetup.Build 填）")]
    public Camera eye; public Camera kitchenCam; public Transform desk, kitchen;
    public Light deskSun, kitchenSun; public Light[] deskLights = new Light[0], kitchenLights = new Light[0];
    public Shader composite, mistShader;
    [Tooltip("书桌、厨房各放一只（同一个 DaFeiYu 预制体），同一时间只显示她在的那只；接上走动以后并成一只，换房间时换父节点和层")] public FishCharacter deskHer, kitchenHer;
    [Header("眼睛（desk_view.json）")]
    public float lens = 199.01369f, sensor = 36, shiftX = .021648627f, shiftY = -.002844095f;
    public int eyeW = 1416, eyeH = 1114; public float near = 14, far = 30, shadowDistance = 24;
    [Tooltip("弯屏模型空间（毫米，y 上，x 右，z 朝眼睛，折线圆弧最前点为 0）→ 根节点局部（BU）")] public Matrix4x4 screenToRoot = Matrix4x4.identity;
    public float MW = 152.6f, MH = 73.6f;
    public float yawMax = 8, pitchMin = -8, pitchMax = 4;
    [Header("厨房（layout_kitchen.json）")]
    public float kitchenHalf = 4.4604f; public int kitW = 480, kitH = 1920; public float kitchenShadow = 8;
    [Tooltip("房间的光：钟点表、天气、烘焙层合成")] public FishLight lighting;
    [Header("运行时（FishTune.Apply 写）")]
    public float viewYaw, viewPitch, warm, kitchenEv; public float sharpness = 1.25f, maxFps = 15, idleFps = 3, stillFps = 1.5f;
    public float exposure, glow = 1, glowCut = 1.2f, glowSpread = .62f, vignette = .18f; public float driftPx = 6, driftDeg = .1f, driftHours = 3, hourOverride = -1; public Vector2 DriftSign = Vector2.one;   // DriftSign：眼睛转的方向，让远处的视差和整屏平移同向（测试台量出来的）
    [NonSerialized] public float paperHold; public const float PaperYaw = 1;   // 纸条立在桌上时视角往右最多到 +1°（+3° 时「去」字几乎整个出画；0 = 不管，1 = 收到 1°；FishLife 每帧写，慢慢变）
    [NonSerialized] public Vector2 driftDesign;   // 预制体里的漂移量（desk_view.json 的 drift_px、drift_deg），FishTune 没另外设时用它
    public int shadowRes = 2048; public bool kitchenLive = true;
    [Range(0, 2)] public float air = 1;   // 尘埃雾气（FishMist）：0 = 完全不画
    FishMist deskMist, kitchenMist; public FishMist Mist(bool isDesk) => !mistShader ? null : isDesk ? deskMist ??= new FishMist(mistShader) : kitchenMist ??= new FishMist(mistShader);
    [NonSerialized] public bool submit;   // 测试：用 SubmitRenderRequest 代替 Camera.Render()
    [Header("谁要画（FishBox / FishBrain 写）")]
    public bool wantDesk = true, wantKitchen; public bool herOnDesk = true, herInKitchen, moving = true;
    [NonSerialized] public bool busy, door; [NonSerialized] public float busyFps;   // busy：她在走路或动手做饭（FishLife 每帧写）；busyFps：那时她所在的屏每秒至少几帧，0 = 不升（FishTune.Apply 写）
    [NonSerialized] public double fixedClock = -1;     // 测试、录片：固定时刻（秒），−1 用真实时钟（防烧屏漂移）

    public RenderTexture EyePicture => eyePic; public RenderTexture DeskScreen => deskFinal; public RenderTexture KitchenPicture => kitPic; public RenderTexture KitchenScreen => kitFinal;
    public Material Composite { get { if (!mat && composite) mat = new Material(composite) { hideFlags = HideFlags.DontSave }; return mat; } }
    public const int PDesk = 0, PKitchen = 1, PGlowCut = 2, PGlowDown = 3, PUV = 4, PRaw = 5, PGlowUp = 6, PHide = 7, GlowLevels = 5;

    RenderTexture eyePic, deskFinal, kitPic, kitFinal; readonly RenderTexture[] deskGlow = new RenderTexture[GlowLevels], kitGlow = new RenderTexture[GlowLevels]; Material mat;
    /// <summary>柔光的最后一级（测试用）。</summary>
    public RenderTexture DeskGlow => deskGlow[0]; public RenderTexture KitchenGlow => kitGlow[0];
    Vector3 restPos; Quaternion restRot; bool restSet; Vector3 pivot; bool pivotSet;
    struct Cap { public double at, debt, hand; public bool dirty; }   // 每块屏一份：限帧额度 + 「设置刚改过」标记（两块屏分开，谁也不替谁清）
    Cap deskCap = new() { at = -1 }, kitCap = new() { at = -1 };
    const float DirtyFps = 15;   // 设置刚改过时至少按这个帧率重画；不绕过限帧（拖滑块时 App 跑 60 帧，画面仍最多 15 帧，或者页面自己更高的帧率）
    /// <summary>设置改了：两块屏都在下一个额度点重画一次。</summary>
    public void Dirty(bool kitchen = true) { deskCap.dirty = true; if (kitchen) kitCap.dirty = true; }
    /// <summary>手在拖这一页的滑块：头一下马上画，接着每秒 30 帧，停手 2 秒以后回到原来的帧率。厨房关了实时画面时不加帧，免得她动两秒又停住。</summary>
    public void Hand(bool isDesk) { if (isDesk) Hand(ref deskCap); else if (kitchenLive) Hand(ref kitCap); }
    static void Hand(ref Cap c) { double now = Time.unscaledTimeAsDouble; if (now > c.hand) c.debt = 1; c.hand = now + 2; }
    /// <summary>刚要上屏：手里的图是幕后预热时画的，下一次 Draw 马上重画，不等额度（FishBox 预热完调）。</summary>
    public void Fresh() { deskCap = kitCap = new Cap { at = Time.unscaledTimeAsDouble, debt = 1, dirty = true }; }

    // ---------------- 她 ----------------
    /// <summary>每帧一次（FishBox.Tick 调；编辑器出图自己调）：她在哪个房间就推进哪只：动力学 → 表情 → 视线 → 侧脸修形。</summary>
    public void TickHer(float dt, bool snap = false)
    {
        if (FishLife.Tick(this, dt, snap)) return;   // 行为和演出都在里面。她只有一只，跟着换房间；没有动作数据时才走下面两行
        if (wantDesk && herOnDesk && deskHer) deskHer.Tick(dt, eye, snap || !deskHer.Shown);   // 刚走进来的那一帧：头发、裙摆直接落稳，不从上次离开时的速度接着晃
        if (wantKitchen && herInKitchen && kitchenHer) kitchenHer.Tick(dt, kitchenCam, snap || !kitchenHer.Shown);
    }
    /// <summary>她在不在这台相机的房间里：开关她的渲染器（物体一直激活，见 FishCharacter.Shown），注入 Pass 跟着挂或摘（她不在就不白画一张发片 ID）。重复调用没有代价。</summary>
    static FishCharacter Place(FishCharacter her, Camera cam, bool here)
    {
        here &= her; if (her) her.Shown = here;
        if (here) FishCharPasses.Attach(cam); else FishCharPasses.Detach(cam); return here ? her : null;
    }
    static readonly Vector3[] UpDown = { Vector3.up, Vector3.down }; static readonly Color[] upDown = new Color[2];
    static Color Gamma(Color c) => new(Mathf.LinearToGammaSpace(Mathf.Max(c.r, 0)), Mathf.LinearToGammaSpace(Mathf.Max(c.g, 0)), Mathf.LinearToGammaSpace(Mathf.Max(c.b, 0)));
    /// <summary>她的光全部来自这台相机正在用的灯：太阳的方向和颜色、环境 SH 朝上和朝下的亮度（换成 Gamma，和旁边的 Lit 物体同一把尺子）、台灯这类局部灯。
    /// 在 RenderWith 里、灯和 RenderSettings 都设好以后调。写的只有 _Fish* 全局量，别的着色器不读；两台相机各写各的，所以不用还原。</summary>
    void LightHer(FishCharacter her, Camera cam, Light sun, Light[] lights, in SphericalHarmonicsL2 sh, float sunOnHer, float inSun)
    {
        if (!her.noSun) { her.UseLight(sun); if (her.hasSun) her.sunRadiance *= sunOnHer; } her.sunHere = inSun; sh.Evaluate(UpDown, upDown); her.sky = Gamma(upDown[0]); her.ground = Gamma(upDown[1]); her.room = sh; her.hasRoom = true; her.lamps = lights; her.fill = default; her.ApplyShading(cam);   // 台灯从桌面弹上来的暖光在 Lamp 那层的 SH 里
    }
    // 她身上的遮蔽球：骨骼名 + 半径（H = 0.929 BU）。坐着时胯、脚、尾巴贴着桌面，走路时只有脚
    static readonly (string bone, float r)[] BallBones = { ("Hips", .15f), ("Chest", .13f), ("Head", .24f), ("Foot.L", .06f), ("Foot.R", .06f), ("Tail02", .08f), ("Tail04", .06f), ("Hand.L", .035f) };
    readonly Vector4[] balls = new Vector4[8]; Transform[] deskBones, kitchenBones;
    static Transform[] Bones(FishCharacter h) => !h ? null : Array.ConvertAll(BallBones, b => Array.Find(h.GetComponentsInChildren<Transform>(true), t => t.name == b.bone));
    Vector4[] Balls(FishCharacter her, Transform room)
    {
        var l = her == deskHer ? deskBones ??= Bones(deskHer) : kitchenBones ??= Bones(kitchenHer);
        if (her && (l == null || !l[0])) { var o = her == deskHer ? kitchenBones : deskBones; l = o != null && o[0] && o[0].IsChildOf(her.transform) ? o : Bones(her); if (her == deskHer) deskBones = l; else kitchenBones = l; }   // 两个房间合用一只她，预热时记下的厨房那只已经删了：用书桌那份（同一只），没有才重新找（按名字找一遍要分配 33 KB）
        for (int i = 0; i < 8; i++) { if (!her || l == null || !l[i]) { balls[i] = new Vector4(0, -100, 0, .01f); continue; } var p = room.InverseTransformPoint(l[i].position); balls[i] = new Vector4(p.x, p.y, p.z, BallBones[i].r); }
        return balls;
    }
    /// <summary>现在几点（只管光线）：预览钟点或真实时钟（D12）。</summary>
    public float Hour() { if (hourOverride >= 0) return hourOverride; var t = DateTime.Now; return t.Hour + t.Minute / 60f + t.Second / 3600f; }
    /// <summary>测试用：两个房间固定在白天（14:00）/ 夜晚开灯（21:00）。</summary>
    public void SetNight(bool night) { if (lighting) lighting.fixedHour = night ? 21 : 14; }

    // ---------------- 弯屏几何 ----------------
    /// <summary>弯屏上一点（X：离中线的毫米，右为正；h：离中线的毫米，上为正）在根节点局部坐标里的位置。公式同 to_ascii.py / Unwrap.shader。</summary>
    public Vector3 ScreenLocal(float X, float h)
    {
        float r = MW / 6 / (Mathf.PI / 2), t = Mathf.Clamp(X / r, -Mathf.PI / 4, Mathf.PI / 4), e = X - t * r;
        return screenToRoot.MultiplyPoint3x4(new Vector3(r * Mathf.Sin(t) + e * Mathf.Sqrt(.5f), h, r * Mathf.Cos(t) - r - Mathf.Abs(e) * Mathf.Sqrt(.5f)));
    }
    /// <summary>屏幕像素（x 从左、y 从上）在世界里的点。</summary>
    public Vector3 ScreenWorld(float px, float py) => transform.TransformPoint(ScreenLocal((px / ScreenW - .5f) * MW, (.5f - py / ScreenH) * MH));
    Vector3 Pivot()
    {
        if (pivotSet) return pivot; var s = Vector3.zero; int n = 0;
        for (int i = 0; i <= 32; i++) for (int j = 0; j <= 4; j++) { s += ScreenLocal((i / 32f - .5f) * MW, (j / 4f - .5f) * MH); n++; }
        pivot = s / n; pivotSet = true; return pivot;
    }
    /// <summary>Blender 的镜头：焦距 / 传感器宽（= 图宽），偏移以长边为单位（XmasView.Lens，宽高、远近改成参数）。</summary>
    public void Lens()
    {
        float f = lens / sensor * eyeW; var m = Matrix4x4.zero;
        m.m00 = 2 * f / eyeW; m.m11 = 2 * f / eyeH; m.m02 = 2 * shiftX; m.m12 = 2 * shiftY * eyeW / eyeH;
        m.m22 = -(far + near) / (far - near); m.m23 = -2 * far * near / (far - near); m.m32 = -1;
        eye.nearClipPlane = near; eye.farClipPlane = far; eye.projectionMatrix = m;
    }
    /// <summary>防烧屏（D11）：以数小时为周期，整幅画面平移 ±driftPx 像素（离屏面近的东西也动），眼睛再跟着转 ±driftDeg 度（远处多动一点，方向和平移相同）。
    /// 两个方向周期不同，不走回同一条轨迹。返回相位 (−1…1, −1…1)。</summary>
    public Vector2 DriftPhase()
    {
        if (driftPx <= 0 && driftDeg <= 0) return Vector2.zero;
        double t = fixedClock >= 0 ? fixedClock : (DateTime.UtcNow - new DateTime(2026, 1, 1)).TotalSeconds, T = driftHours * 3600;
        return new Vector2((float)Math.Sin(2 * Math.PI * t / T), (float)Math.Sin(2 * Math.PI * t / (T * 1.37) + 1.3));
    }
    /// <summary>世界里一点在屏幕上的像素（x 从左、y 从上）：眼睛到这一点的连线和弯屏的交点。只和眼睛的位置有关，和朝向、取景无关。落在屏外也给出沿平板延长的位置；看不到时返回 NaN。</summary>
    public Vector2 ScreenPx(Vector3 world, Vector3 eyeWorld)
    {
        var inv = (transform.localToWorldMatrix * screenToRoot).inverse; Vector3 E = inv.MultiplyPoint3x4(eyeWorld), d = inv.MultiplyPoint3x4(world) - E;
        float r = MW / 6 / (Mathf.PI / 2), k = r * (Mathf.Sqrt(2) - 1), hw = r * Mathf.Sqrt(.5f); Vector3 q = default; bool ok = false;
        for (int s = -1; s <= 1; s += 2)
        {
            float den = d.z + s * d.x; if (Mathf.Abs(den) < 1e-9f) continue; float l = (k - (E.z + s * E.x)) / den; var p = E + l * d;
            if (l > 0 && (s < 0 ? p.x <= -hw : p.x >= hw)) { q = p; ok = true; }
        }
        float a = d.x * d.x + d.z * d.z, b = 2 * (E.x * d.x + (E.z + r) * d.z), c = E.x * E.x + (E.z + r) * (E.z + r) - r * r, D = b * b - 4 * a * c;
        if (D >= 0) for (int s = 1; s >= -1; s -= 2) { float l = (-b + s * Mathf.Sqrt(D)) / (2 * a); var p = E + l * d; if (l > 0 && Mathf.Abs(p.x) <= hw + 1e-5f && p.z >= -r) { q = p; ok = true; } }
        if (!ok) return new Vector2(float.NaN, float.NaN);
        float X = q.x < -hw ? Mathf.Sqrt(2) * q.x + r - r * Mathf.PI / 4 : q.x > hw ? Mathf.Sqrt(2) * q.x - r + r * Mathf.PI / 4 : Mathf.Atan2(q.x, q.z + r) * r;
        return new Vector2((X / MW + .5f) * ScreenW, (.5f - q.y / MH) * ScreenH);
    }
    /// <summary>视角：眼睛绕弯屏中心转（左右绕竖轴、上下绕眼睛的右方），再把投影放宽平移，让整块屏留在画面里、像素形状不变（XmasView.View，取景改成解析的屏幕轮廓）。
    /// 0° 也走同一条取景，视角从 0 到 0.5° 时不会跳一下缩放；四周留 0.75% 的边，给防烧屏的整屏平移用。</summary>
    public void View()
    {
        if (!restSet) { restPos = eye.transform.localPosition; restRot = eye.transform.localRotation; restSet = true; }
        Lens(); var dr = DriftPhase(); float y = (viewYaw > PaperYaw ? Mathf.Lerp(viewYaw, PaperYaw, paperHold) : viewYaw) + driftDeg * dr.x * DriftSign.x, p = viewPitch + driftDeg * dr.y * DriftSign.y;
        var piv = Pivot(); var q = Quaternion.AngleAxis(y, Vector3.up) * Quaternion.AngleAxis(p, restRot * Vector3.right);
        eye.transform.SetLocalPositionAndRotation(piv + q * (restPos - piv), q * restRot);
        var m = eye.projectionMatrix; var v = eye.worldToCameraMatrix; float x0 = 1e9f, x1 = -1e9f, y0 = 1e9f, y1 = -1e9f;
        void Fit(float X, float h)
        {
            var c = v.MultiplyPoint(transform.TransformPoint(ScreenLocal(X, h))); float w = -c.z; if (w <= 1e-4f) return;
            float nx = (m.m00 * c.x + m.m02 * c.z) / w, ny = (m.m11 * c.y + m.m12 * c.z) / w; x0 = Mathf.Min(x0, nx); x1 = Mathf.Max(x1, nx); y0 = Mathf.Min(y0, ny); y1 = Mathf.Max(y1, ny);
        }
        for (int i = 0; i <= 64; i++) { float t = i / 64f - .5f; Fit(t * MW, -.5f * MH); Fit(t * MW, .5f * MH); Fit(-.5f * MW, t * MH); Fit(.5f * MW, t * MH); }
        float k = Mathf.Min(1.97f / Mathf.Max(x1 - x0, 1e-4f), 1.97f / Mathf.Max(y1 - y0, 1e-4f)), cx = (x0 + x1) / 2, cy = (y0 + y1) / 2;
        // ndc' = k·ndc − k·c；ndc = (m00 x + m02 z)/(−z)，所以 m02' = k·m02 + k·c（z = −w）
        m.m00 *= k; m.m11 *= k; m.m02 = k * m.m02 + k * cx; m.m12 = k * m.m12 + k * cy; eye.projectionMatrix = m;
    }

    // ---------------- 目标 ----------------
    static RenderTexture RT(int w, int h, int depth, RenderTextureFormat f, int aa, string n)
    {
        var t = new RenderTexture(w, h, depth, f, RenderTextureReadWrite.Linear) { antiAliasing = aa, name = n, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave }; t.Create(); return t;
    }
    static void GlowRT(RenderTexture[] g, int w, int h, string n) { for (int i = 0; i < g.Length; i++) { w = Mathf.Max(1, w / 2); h = Mathf.Max(1, h / 2); g[i] = RT(w, h, 0, RenderTextureFormat.ARGBHalf, 1, n); } }   // 1/2、1/4 … 1/32
    static void Free(RenderTexture[] g) { for (int i = 0; i < g.Length; i++) Free(ref g[i]); }
    static void Free(ref RenderTexture t) { if (t) { if (RenderTexture.active == t) RenderTexture.active = null; t.Release(); DestroyImmediate(t); } t = null; }
    // 省时第 3 条：hull 是相机的目标，只给 URP 看大小和 4 个采样，没人往里画；画面由 FishCopyOut 直接拷进返回的那张
    RenderTexture eyeHull, kitHull; FishCopyOut eyeOut, kitOut;
    static RenderTexture Pic(int w, int h, string n, ref RenderTexture hull, ref FishCopyOut o)
    {
        hull = RT(w, h, 24, RenderTextureFormat.ARGBHalf, 4, n + " 空壳"); hull.Release(); var t = RT(w, h, 0, RenderTextureFormat.ARGBHalf, 1, n); o = new FishCopyOut(t); return t;   // 第一次 Render 时 Unity 会把空壳建出来，之后一直占着（和原来那张 4×MSAA 一样大）；这一条省的是时间，显存反而多一张 1 采样的图，两屏合计约 26 MB
    }
    void EnsureDesk()
    {
        int w = Mathf.RoundToInt(eyeW * sharpness), h = Mathf.RoundToInt(eyeH * sharpness);
        if (eyePic && eyePic.width == w && eyePic.height == h) return;
        FreeDesk();
        eyePic = Pic(w, h, "大肥鱼 眼睛", ref eyeHull, ref eyeOut);   // D4：ARGBHalf、4×MSAA、D24S8
        GlowRT(deskGlow, w, h, "大肥鱼 柔光");
        deskFinal = RT(ScreenW, ScreenH, 0, RenderTextureFormat.ARGB32, 1, "大肥鱼 书桌");   // 最终字节（sRGB 编码好的值）
        eye.targetTexture = eyeHull;
    }
    void EnsureKitchen()
    {
        if (kitPic) return;
        kitPic = Pic(kitW, kitH, "大肥鱼 厨房相机", ref kitHull, ref kitOut);
        GlowRT(kitGlow, kitW, kitH, "大肥鱼 厨房柔光");
        kitFinal = RT(kitW, kitH, 0, RenderTextureFormat.ARGB32, 1, "大肥鱼 厨房");
        kitchenCam.targetTexture = kitHull;
    }
    public void FreeDesk() { FishCharPasses.Detach(eye); FishFx.WantDepth(eye, false); deskMist?.Off(); if (!eyePic) return; if (eye) { eye.targetTexture = null; FishPasses.Remove(eye, hide); } eyeOut?.Off(); eyeOut = null; Free(ref eyeHull); Free(ref eyePic); Free(deskGlow); Free(ref deskFinal); }
    public void FreeKitchen() { FishCharPasses.Detach(kitchenCam); FishFx.WantDepth(kitchenCam, false); kitchenMist?.Off(); if (!kitPic) return; if (kitchenCam) kitchenCam.targetTexture = null; kitOut?.Off(); kitOut = null; Free(ref kitHull); Free(ref kitPic); Free(kitGlow); Free(ref kitFinal); }
    void OnDestroy() { deskMist?.Dispose(); kitchenMist?.Dispose(); deskMist = kitchenMist = null; if (eye) FishPasses.Clear(eye); if (kitchenCam) FishPasses.Clear(kitchenCam); FreeDesk(); FreeKitchen(); if (mat) DestroyImmediate(mat); }
    void Update() => FishBox.Idle();   // 关页后保留几分钟再销毁（D20）：没有页面在画时也要有人看钟
    void Awake() => Setup();
    /// <summary>开页时做一次的准备（测试台在编辑器里自己调，编辑状态下不跑 Awake）。</summary>
    public void Setup()
    {
        // 手动 Render() 默认用旧姿态（实测④）：每次 Render 都重算蒙皮矩阵
        foreach (var r in GetComponentsInChildren<SkinnedMeshRenderer>(true)) r.forceMatrixRecalculationPerRender = true;
        deskSkin = Skins(desk); kitchenSkin = Skins(kitchen); Skin(deskSkin, false); Skin(kitchenSkin, false);
        foreach (var h in new[] { deskHer, kitchenHer }) if (h) h.Draw(false);
        foreach (var h in new[] { deskHer, kitchenHer }) if (h && h.animator) h.animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;   // 渲染器关着时姿态也要走，换房间那一帧才是对的
        driftDesign = new Vector2(driftPx, driftDeg);
    }
    // 丝带、拉绳、米面这些蒙皮道具和她一样：只在自己 Render 期间开着，帧末不再白蒙皮一遍（见 FishCharacter.Draw）。要藏哪一件用 SetActive，别动 enabled
    SkinnedMeshRenderer[] deskSkin = new SkinnedMeshRenderer[0], kitchenSkin = new SkinnedMeshRenderer[0];
    static SkinnedMeshRenderer[] Skins(Transform room) => !room ? new SkinnedMeshRenderer[0] : Array.FindAll(room.GetComponentsInChildren<SkinnedMeshRenderer>(true), r => r.enabled && !r.GetComponentInParent<FishCharacter>(true));
    static void Skin(SkinnedMeshRenderer[] l, bool on) { if (Application.isPlaying) foreach (var r in l) if (r) r.enabled = on; }
    /// <summary>开页时在幕后各画一遍，一帧只做一步（FishBox 放占位的那几帧）。两块屏都画，不管现在开着哪一页：先开书桌、后开厨房时，厨房第一帧也是热的。
    /// 第 0 步只做自己的准备：建目标、读钟点表、合成第一张光照贴图。第 1 步画一张空的（相机什么都不看、没有灯），把 URP 在这个进程里第一次跑的开销单独摊在一帧（启动时调过 FishBox.WarmUp 就剩十几毫秒）。然后每个房间：昼没有她 → 她第一次推进（不画）→ 她的件一帧放出一个 → 夜没有她 → 夜有她。返回还有没有下一步。</summary>
    public bool Prewarm(int step)
    {
        if (step == 0) { var old = RenderTexture.active; EnsureDesk(); EnsureKitchen(); View(); Mist(true); Mist(false); if (lighting) lighting.Push(true, this.desk, Hour(), null, Balls(deskHer, this.desk)); RenderTexture.active = old; return true; }
        if (--step == 0) { int mask = eye.cullingMask; eye.cullingMask = 0; try { RenderWith(eye, null, null, new Light[0], shadowDistance, shadowRes); } finally { eye.cullingMask = mask; } return true; }
        int n = deskHer ? deskHer.PartCount : 0, per = n + 4; step--; if (step >= per * 2) return false; bool d = herOnDesk, k = herInKitchen, desk = step < per; int s = step % per; var h = desk ? deskHer : kitchenHer;
        if (s == 1) { if (h) h.Tick(0, desk ? eye : kitchenCam, true); return true; }
        bool grow = s >= 2 && s < 2 + n; if (grow && h) h.Limit = s - 1; float fh = lighting ? lighting.fixedHour : -1; SetNight(s >= 2 + n); herOnDesk = herInKitchen = grow || s == per - 1;
        if (desk) RenderDeskFrame(); else RenderKitchenFrame(); if (grow && h) h.Limit = int.MaxValue; herOnDesk = d; herInKitchen = k; if (lighting) lighting.fixedHour = fh; return true;
    }

    // ---------------- 渲染（设、画、还原） ----------------
    /// <summary>D9：RenderSettings、灯的开关、URP 资产的阴影参数在每次 Render 前设、渲染后还原（try/finally）；本世界的灯只在自己 Render 期间开着。</summary>
    FishLight.State deskNow, kitchenNow;   // 最近一次 Render 用的光，合成要它的曝光和柔光
    void RenderWith(Camera cam, FishCharacter her, Light sun, Light[] lights, float sd, int res)
    {
        FishTone.Push(); var rp = UniversalRenderPipeline.asset; var active = RenderTexture.active;
        var am = RenderSettings.ambientMode; var al = RenderSettings.ambientLight; var ap = RenderSettings.ambientProbe; var ai = RenderSettings.ambientIntensity;
        var rm = RenderSettings.defaultReflectionMode; var rt = RenderSettings.customReflectionTexture; var ri = RenderSettings.reflectionIntensity; var fog = RenderSettings.fog; var oldSun = RenderSettings.sun;
        float osd = rp ? rp.shadowDistance : 0; int occ = rp ? rp.shadowCascadeCount : 0, ores = rp ? rp.mainLightShadowmapResolution : 0;
        try
        {
            // 光：FishLight 按钟点和天气写全局量、摆太阳、定各盏灯的强度；探针是烘焙层的 SH 在她这个位置的值，Lit 物体和她吃同一份。
            // Custom：物体直接用这份探针（线性）。用 Flat 的话引擎会改用 ambientLight（当成 sRGB 再解码一次），物体只吃到 1/3
            bool onDesk = cam == eye; var room = onDesk ? desk : kitchen; var who = her ? her : onDesk ? deskHer : kitchenHer; FishLight.State now = default; var sh = new SphericalHarmonicsL2();
            if (lighting) { now = lighting.Push(onDesk, room, Hour(), her, Balls(her, room)); sh = lighting.Probe(onDesk, room.InverseTransformPoint(who ? who.profile.head.position : room.position)); if (onDesk) deskNow = now; else kitchenNow = now; }
            RenderSettings.ambientMode = AmbientMode.Custom; RenderSettings.ambientProbe = sh; RenderSettings.ambientIntensity = 1;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom; RenderSettings.customReflectionTexture = null; RenderSettings.reflectionIntensity = 1; RenderSettings.fog = false;
            RenderSettings.sun = sun;
            foreach (var l in lights) if (l) l.enabled = l.intensity > 0;   // 关着的灯不占一遍阴影
            if (rp) { rp.shadowDistance = sd; rp.shadowCascadeCount = 1; rp.mainLightShadowmapResolution = res; }
            Skin(cam == eye ? deskSkin : kitchenSkin, true); if (her) { her.Draw(true); LightHer(her, cam, sun, lights, lighting && !lighting.plainHer ? FishLight.ForHer(sh, now.herFill, Mathf.Lerp(.62f, onDesk ? .42f : .55f, now.back.z)) : sh, now.her, lighting ? lighting.InSun(onDesk, room.InverseTransformPoint(her.profile.head.position)) : 1); }
            FishFx.Pick(cam); if (lighting) Mist(onDesk)?.Set(cam, onDesk, room, lighting, now, sh, her ? her.profile.head : null, air);
            (cam == eye ? eyeOut : kitOut)?.On(cam);
            if (submit) { var req = new RenderPipeline.StandardRequest { destination = cam.targetTexture }; RenderPipeline.SubmitRenderRequest(cam, req); } else cam.Render();
        }
        finally
        {
            RenderTexture.active = active; if (her) her.Draw(false); Skin(cam == eye ? deskSkin : kitchenSkin, false); foreach (var l in lights) if (l) l.enabled = false;
            if (rp) { rp.shadowDistance = osd; rp.shadowCascadeCount = occ; rp.mainLightShadowmapResolution = ores; }
            RenderSettings.ambientMode = am; RenderSettings.ambientLight = al; RenderSettings.ambientProbe = ap; RenderSettings.ambientIntensity = ai;
            RenderSettings.defaultReflectionMode = rm; RenderSettings.customReflectionTexture = rt; RenderSettings.reflectionIntensity = ri; RenderSettings.fog = fog; RenderSettings.sun = oldSun;
        }
    }
    /// <summary>书桌一帧：视角 → 眼睛 Render → 合成进 DeskScreen。</summary>
    [NonSerialized] public int deskFrames, kitchenFrames;   // 真正画了几次（测试、限帧统计）
    public void RenderDeskFrame() { RenderDeskEye(); CompositeDesk(); deskFrames++; }
    FishHide hide;
    public void RenderDeskEye()
    {
        EnsureDesk(); View();
        var m = Composite; m.SetVector("_Panel", new Vector4(MW, MH, ScreenW, ScreenH)); m.SetMatrix("_ScreenToWorld", transform.localToWorldMatrix * screenToRoot); (hide ??= new FishHide()).m = m; if (FishHide.On) FishPasses.Add(eye, hide); else FishPasses.Remove(eye, hide);
        RenderWith(eye, Place(deskHer, eye, herOnDesk), deskSun, deskLights, shadowDistance, shadowRes);
    }
    static readonly Vector4 WarmStops = new(.28f, 0, -.60f, 0);   // 冷暖拉到 +1 时红、绿、蓝各加几档曝光；亮度几乎不变（绿不动，红加的和蓝减的差不多抵掉）
    public void CompositeDesk()
    {
        EnsureDesk(); var m = Composite; var active = RenderTexture.active;
        Glow(eyePic, deskGlow); FishTone.Push();
        m.SetTexture("_Glow", deskGlow[0]); m.SetMatrix("_ScreenToWorld", transform.localToWorldMatrix * screenToRoot); m.SetMatrix("_EyeVP", eye.projectionMatrix * eye.worldToCameraMatrix);
        m.SetVector("_Panel", new Vector4(MW, MH, ScreenW, ScreenH)); m.SetVector("_Look", new Vector4(exposure + deskNow.ev, glow * deskNow.glow, vignette, 1)); m.SetVector("_Warm", WarmStops * warm);
        var dr = DriftPhase(); m.SetVector("_Shift", new Vector4(driftPx * dr.x / ScreenW, -driftPx * dr.y / ScreenH, 0, 0));   // 防烧屏：整屏平移（右、下为正）
        Graphics.Blit(eyePic, deskFinal, m, PDesk); RenderTexture.active = active;   // Blit 会把当前目标留在自己的图上：还给外面
    }
    public void RenderKitchenFrame() { RenderKitchenCam(); CompositeKitchen(); kitchenFrames++; }
    public void RenderKitchenCam()
    {
        EnsureKitchen(); kitchenCam.orthographic = true; kitchenCam.orthographicSize = kitchenHalf; kitchenCam.aspect = (float)kitW / kitH;
        // 厨房不画阴影图：她的影子由 FishRoom.hlsl 的 ballSun 投。以前只在她在的时候画，她一进门满屋东西突然多出影子，还多花约 0.3 ms
        kitchenCam.GetUniversalAdditionalCameraData().renderShadows = herInKitchen && lighting && lighting.kitchenShadowMap;
        RenderWith(kitchenCam, Place(kitchenHer, kitchenCam, herInKitchen), kitchenSun, kitchenLights, kitchenShadow, Mathf.Min(shadowRes, 1024));
    }
    public void CompositeKitchen()
    {
        EnsureKitchen(); var m = Composite; var active = RenderTexture.active; Glow(kitPic, kitGlow); FishTone.Push();
        m.SetTexture("_Glow", kitGlow[0]); m.SetVector("_Warm", Vector4.zero); m.SetVector("_Panel", new Vector4(MW, MH, kitW, kitH)); m.SetVector("_Look", new Vector4(exposure + kitchenEv + kitchenNow.ev, glow * kitchenNow.glow, vignette * .6f, 1));
        Graphics.Blit(kitPic, kitFinal, m, PKitchen); RenderTexture.active = active;
    }
    /// <summary>柔光：取亮部降到 1/2，逐级降到 1/32，再一级级混回来。原来在 1/4 上隔着取 9 个点，高光只有一两个像素宽时会漏，出格子状条纹。</summary>
    void Glow(RenderTexture src, RenderTexture[] g)
    {
        var m = Composite; m.SetVector("_GlowCut", new Vector4(glowCut, .5f, glowSpread, 0)); Graphics.Blit(src, g[0], m, PGlowCut);
        for (int i = 1; i < g.Length; i++) Graphics.Blit(g[i - 1], g[i], m, PGlowDown);
        for (int i = g.Length - 1; i > 0; i--) Graphics.Blit(g[i], g[i - 1], m, PGlowUp);
    }

    // ---------------- 限帧 / 降帧 ----------------
    /// <summary>该画这一帧吗：每块屏一份额度（XmasView.Draw 的 capDebt）。fps ≤ 0 或 ≥ 60 时每帧都画。</summary>
    static bool Due(ref Cap c, float fps, bool empty)
    {
        double now = Time.unscaledTimeAsDouble;
        if (empty) { c.at = now; c.debt = 0; c.dirty = false; return true; }   // 还没有任何一张图：马上画
        if (c.dirty) fps = Math.Max(fps, DirtyFps); if (now < c.hand) fps = Math.Max(fps, 30); if (fps <= 0 || fps >= 60) { c.at = now; c.dirty = false; return true; }
        if (c.at >= 0) c.debt = Math.Min(c.debt + (now - c.at) * fps, 2); c.at = now;
        if (c.debt < .98) return false; c.debt = Math.Max(0, c.debt - 1); c.dirty = false; return true;
    }
    /// <summary>D17：她在、画面在动 → maxFps（走路、动手做饭时至少 busyFps）；她在但静止 → stillFps；她不在这块屏 → idleFps。</summary>
    public float DeskRate() => herOnDesk ? HerRate() : door ? Mathf.Max(idleFps, busyFps) : idleFps;   // door：门扇在转（FishLife 每帧写）
    public float KitchenRate() => !kitchenLive ? 0.0001f : herInKitchen ? HerRate() : idleFps;
    float HerRate() => !moving ? stillFps : busy ? Mathf.Max(maxFps, busyFps) : maxFps;
    /// <summary>页面每帧调用：该画就画，然后把最终字节拷到屏上（App 每帧先清黑）。</summary>
    public void DrawDesk(RenderTexture screen)
    {
        if (wantDesk && Due(ref deskCap, DeskRate(), !deskFinal)) RenderDeskFrame();
        Copy(deskFinal, screen);
    }
    public void DrawKitchen(RenderTexture screen)
    {
        if (wantKitchen && Due(ref kitCap, KitchenRate(), !kitFinal)) RenderKitchenFrame();
        Copy(kitFinal, screen);
    }
    public static void Copy(RenderTexture src, RenderTexture screen)
    {
        var a = RenderTexture.active; if (!src) { RenderTexture.active = screen; GL.Clear(false, true, new Color(.05f, .04f, .035f)); RenderTexture.active = a; return; }
        bool s = GL.sRGBWrite; GL.sRGBWrite = false; Graphics.Blit(src, screen); GL.sRGBWrite = s; RenderTexture.active = a;   // 最终字节原样拷（这个 Linear 工程里屏幕 RT 是 sRGB）
    }
}

/// <summary>省时：弯屏在眼睛那张图里两头高、中间低，上、下各有一块永远到不了屏上（低 3° 时占全图两成）。画不透明物体之前先把这两块的深度写成「贴着镜头」，后面的东西到这里都不上色。
/// 往外留了屏高的 12.5%（FishComposite 第 7 遍里的 1.25）：柔光要从屏外借一点亮，雾要隔着几个像素取。只有书桌相机挂。</summary>
public sealed class FishHide : ScriptableRenderPass
{
    /// <summary>测试用：关掉就和以前一样。</summary>
    public static bool On = Use; const bool Use = true;   // 要长期关掉就改 Use
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void ResetStatics() => On = Use;
    public Material m; class Data { public Material m; }
    public FishHide() { renderPassEvent = RenderPassEvent.BeforeRenderingOpaques + 1; }   // 排在发片 ID 后面，紧挨着不透明那一遍
    public override void RecordRenderGraph(RenderGraph rg, ContextContainer frame)
    {
        if (!m) return; var res = frame.Get<UniversalResourceData>();
        using var b = rg.AddRasterRenderPass<Data>("Fish 看不见的边", out var d); d.m = m;
        b.SetRenderAttachment(res.activeColorTexture, 0, AccessFlags.Write); b.SetRenderAttachmentDepth(res.activeDepthTexture, AccessFlags.Write); b.AllowPassCulling(false);
        b.SetRenderFunc(static (Data x, RasterGraphContext c) => c.cmd.DrawProcedural(Matrix4x4.identity, x.m, FishView.PHide, MeshTopology.Triangles, 64 * 6));
    }
}
