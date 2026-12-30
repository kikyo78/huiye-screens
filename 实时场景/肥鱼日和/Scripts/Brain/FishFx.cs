using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

/// <summary>小特效：热气（排气阀、锅口、开盖、扇气、盛饭、碗口、茶杯，都是同一套细而卷的几缕）、米流、等 DeepSeek 时的三个小光点、睡觉时很淡的小气泡。动画都在顶点着色器里，CPU 每帧只写几个数；没有量的发射口关掉渲染器，不占绘制。</summary>
public sealed class FishFx : IDisposable
{
    sealed class Puff { public MeshRenderer r; public Material m; public float amount; public bool desk; }
    readonly Puff pot, scoop, vent, bowl, mug, fan; readonly List<Puff> steam = new(); readonly Camera eye, cam; float gust; readonly MeshRenderer dots, bubbles, grain, button; readonly Material dotMat, bubbleMat, grainMat, buttonMat; readonly List<UnityEngine.Object> made = new(); readonly FishProps props; readonly Transform desk, kitchen;
    readonly Vector4[] dotAt = new Vector4[6], bubAt = new Vector4[6]; readonly float[] dotLit = new float[6], bubLit = new float[6]; Vector3 head; float think, clock, teaHot = 1; bool huffing; double flowOn = -99, flowOff = -99; bool flowing; double epoch = -1, shifted;
    static readonly int Amount = Shader.PropertyToID("_Amount"), Clock = Shader.PropertyToID("_Clock"), Lean = Shader.PropertyToID("_Lean"), Burst = Shader.PropertyToID("_Burst"), Dot = Shader.PropertyToID("_Dot"), Lit = Shader.PropertyToID("_Lit"), FlowId = Shader.PropertyToID("_Flow");

    public FishFx(FishProps p, FishView view)
    {
        now = this; props = p; desk = view.desk; kitchen = view.kitchen; eye = view.eye; cam = view.kitchenCam; var quads = Quads(6); Mesh thin = Veils(3), thick = Veils(5); const float MM = .006195f;
        // 最宽、高、几缕从多宽的口子里出来、往上走的快慢；最浓；几张纱。丝带最前面在 z = 1.28、她站在 1.6–2.1：锅口和开盖那几缕放在 z = 2.0，整片在丝带前面，口子在她头顶以上
        vent = New("排气阀", kitchen, new Vector3(0, 1.60f, -.39f), thin, new Vector4(.32f, .78f, .016f, .30f), 1.25f); pot = New("锅口热气", kitchen, new Vector3(0, 1.24f, 2.0f), thick, new Vector4(.50f, 1.70f, .42f, .24f), .62f);
        scoop = New("盛饭热气", kitchen, new Vector3(20 * MM, 1.22f, 2.3f), thin, new Vector4(.24f, .62f, .14f, .40f), .70f); bowl = New("碗口热气", kitchen, default, thin, new Vector4(.17f, .50f, .16f, .30f), .85f); fan = New("扇开的热气", kitchen, default, thick, new Vector4(.28f, .58f, .10f, .9f), .62f); mug = New("茶杯热气", desk, default, thin, new Vector4(.085f, .235f, .040f, .26f), .62f);   // 矮一点：再高就飘到她脸颊前面了
       
        if (props.Button) { buttonMat = Mat("DaFeiYu/Glow"); button = Node("按键亮", kitchen, props.Button.GetComponent<MeshFilter>().sharedMesh, buttonMat); button.transform.SetParent(props.Button, false); }
        dotMat = Mat("DaFeiYu/Dot"); bubbleMat = Mat("DaFeiYu/Dot"); bubbleMat.SetFloat("_Kind", 1); bubbleMat.SetColor("_Color", new Color(.80f, .92f, 1)); grainMat = Mat("DaFeiYu/Grain");
        dots = Node("三个光点", desk, quads, dotMat); bubbles = Node("小气泡", desk, quads, bubbleMat); grain = Node("米流", kitchen, Grains(240), grainMat);
    }
    public void Dispose() { if (now == this) now = null; WantDepth(eye, false); WantDepth(cam, false); foreach (var o in made) if (o) { if (Application.isPlaying) UnityEngine.Object.Destroy(o); else UnityEngine.Object.DestroyImmediate(o); } made.Clear(); }
    Material Mat(string shader) { var m = new Material(Resources.Shader(shader)) { hideFlags = HideFlags.DontSave }; made.Add(m); return m; }
    MeshRenderer Node(string n, Transform room, Mesh mesh, Material m)
    {
        var g = new GameObject(n) { layer = room.gameObject.layer }; g.transform.SetParent(room, false); g.AddComponent<MeshFilter>().sharedMesh = mesh; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; r.renderingLayerMask = FishView.RenderBit; r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off; r.enabled = false; made.Add(g); return r;
    }
    Puff New(string n, Transform room, Vector3 at, Mesh mesh, Vector4 size, float alpha) { var m = Mat("DaFeiYu/Steam"); m.SetVector("_Size", size); m.SetFloat("_Alpha", alpha); m.SetFloat("_Soft", size.x * .5f); var r = Node(n, room, mesh, m); r.transform.localPosition = at; var p = new Puff { r = r, m = m, desk = room == desk }; steam.Add(p); return p; }
    /// <summary>n 张纱：顶点只存 (横 −1…1, 竖 0…1) 和第几张，形状在着色器里算。横向要密：褶子正好落在格子边上，边缘才是软的。</summary>
    Mesh Veils(int n)
    {
        const int cols = 48, rows = 44;
        var v = new List<Vector3>(); var id = new List<Vector2>(); var t = new List<int>(); for (int k = 0; k < n; k++) for (int y = 0; y <= rows; y++) for (int x = 0; x <= cols; x++) { int a = v.Count, w = cols + 1; v.Add(new Vector3(x * 2f / cols - 1, (float)y / rows, 0)); id.Add(new Vector2(k, 0)); if (x < cols && y < rows) t.AddRange(new[] { a, a + w, a + 1, a + 1, a + w, a + w + 1 }); }
        var m = new Mesh { name = "热气的纱", hideFlags = HideFlags.DontSave }; m.SetVertices(v); m.SetUVs(1, id); m.SetTriangles(t, 0); m.bounds = new Bounds(new Vector3(0, .9f, 0), new Vector3(3, 2.4f, 1)); made.Add(m); return m;
    }
    Mesh Quads(int n)
    {
        var v = new Vector3[n * 4]; var uv = new Vector2[n * 4]; var id = new Vector2[n * 4]; var t = new int[n * 6];
        for (int i = 0; i < n; i++) { for (int k = 0; k < 4; k++) { float x = k is 1 or 2 ? 1 : 0, y = k >= 2 ? 1 : 0; v[i * 4 + k] = new Vector3(x - .5f, y - .5f) * 2; uv[i * 4 + k] = new Vector2(x, y); id[i * 4 + k] = new Vector2(i, 0); } int a = i * 4, b = i * 6; t[b] = a; t[b + 1] = a + 2; t[b + 2] = a + 1; t[b + 3] = a; t[b + 4] = a + 3; t[b + 5] = a + 2; }
        var m = new Mesh { name = "热气片", hideFlags = HideFlags.DontSave, vertices = v, uv = uv, uv2 = id, triangles = t, bounds = new Bounds(Vector3.zero, Vector3.one * 40) }; made.Add(m); return m;   // 顶点在着色器里挪，包围盒给大，别被剔掉
    }
    Mesh Grains(int n)
    {
        // 一粒 8 个点：两头各一个，中间两圈各 3 个、错开半格，每粒绕长轴滚开一点，两头是钝的。长 7.5–9.6、宽 3.4–5.7 毫米，和米箱贴图里的一样大；顺着下落拉长在着色器里做
        var v = new List<Vector3>(); var no = new List<Vector3>(); var id = new List<Vector2>(); var t = new List<int>();
        for (int i = 0; i < n; i++)
        {
            var r = new Vector3(.0163f, .026f, .0143f) * (.85f + .26f * ((i * 37 % 17) / 17f));
            for (int k = 0; k < 8; k++) { float a = i * 2.4f + (k - 1) * Mathf.PI * 2 / 3 + (k > 3 ? Mathf.PI / 3 : 0), w = k is 0 or 7 ? 0 : .99f; var d = new Vector3(w * Mathf.Cos(a), k == 0 ? 1.05f : k < 4 ? .62f : k < 7 ? -.62f : -1.05f, w * Mathf.Sin(a)); v.Add(Vector3.Scale(d, r)); no.Add(new Vector3(d.x / r.x, d.y / r.y, d.z / r.z).normalized); id.Add(new Vector2(i, 0)); }
            for (int k = 0; k < 3; k++) { int q = (k + 1) % 3; foreach (int x in new[] { 0, 1 + q, 1 + k, 1 + k, 1 + q, 4 + k, 4 + k, 1 + q, 4 + q, 7, 4 + k, 4 + q }) t.Add(i * 8 + x); }
        }
        var m = new Mesh { name = "米流", hideFlags = HideFlags.DontSave }; m.SetVertices(v); m.SetNormals(no); m.SetUVs(1, id); m.SetTriangles(t, 0); m.bounds = new Bounds(new Vector3(0, 2.8f, 0), new Vector3(1, 5, 1)); made.Add(m); return m;
    }
    void Put(Puff p, float want, float dt, float rate, bool snap) { p.amount = snap ? want : Mathf.MoveTowards(p.amount, want, dt * rate); bool on = p.amount > .004f; if (p.r.enabled != on) p.r.enabled = on; if (on) { p.m.SetFloat(Amount, p.amount); p.m.SetFloat(Clock, clock); } }

    /// <summary>软粒子要一张深度图：哪台相机前面真有热气，哪台才开，平时不花这份钱。</summary>
    /// 不用相机上的开关去要：那样深度图在描边之前就拷走了，雾把她的描边当成身后的远墙，盖成灰的（只在有热气时）。用一个空 Pass 去要，还是只拷一次，但排在描边之后、热气之前。
    void Depth(Camera c, bool isDesk) { bool on = false; foreach (var p in steam) on |= p.desk == isDesk && p.r.enabled; WantDepth(c, on); }
    /// <summary>这台相机要不要深度图。关页（FishView.FreeDesk、FreeKitchen）和 Dispose 时要摘掉，不然登记表里会留一个。</summary>
    public static void WantDepth(Camera c, bool on) { if (!c) return; need ??= new NeedDepth(); if (on) FishPasses.Add(c, need); else FishPasses.Remove(c, need); }
    static NeedDepth need; static FishFx now; static MaterialPropertyBlock block;
    /// <summary>省时：热气不要 URP 那张整屏深度图，自己按采样读相机的深度，只读热气盖得到的那一小块，写进一张长宽各一半的图（四个通道正好是 2×2 个像素，数和整屏那张逐位一样）。这样雾也能直接读（FishMist.Direct），整屏那一遍拷贝就没有了。测试用：关掉就和以前一样。</summary>
    public static bool HalfDepth = Use; const bool Use = true; const string Key = "_FISH_STEAM_HALF";   // 要长期关掉就改 Use
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void ResetStatics() { HalfDepth = Use; need = null; now = null; Shader.DisableKeyword(Key); }
    /// <summary>每次 Render 前、FishMist.Set 之前调（FishView.RenderWith）：这台相机的热气走哪条路。两台相机先后画，各设各的。深度读不了（FishMist.Readable）就走老路。</summary>
    public static void Pick(Camera c) { if (need == null) return; need.half = HalfDepth && now != null && FishMist.Readable(c); need.ConfigureInput(need.half ? ScriptableRenderPassInput.None : ScriptableRenderPassInput.Depth); if (need.half) Shader.EnableKeyword(Key); else Shader.DisableKeyword(Key); }
    /// <summary>测试用：上一次 Render 热气走的是不是半张深度。</summary>
    public static bool Half => need != null && need.half;
    static readonly int CamDeep = Shader.PropertyToID("_FishCamDeep"), Deep = Shader.PropertyToID("_FishSteamDeep");
    sealed class NeedDepth : ScriptableRenderPass
    {
        public bool half; class Data { public TextureHandle depth; public List<Puff> steam; public bool desk; }
        public NeedDepth() { renderPassEvent = RenderPassEvent.BeforeRenderingTransparents; ConfigureInput(ScriptableRenderPassInput.Depth); }
        public override void RecordRenderGraph(RenderGraph rg, ContextContainer frame)
        {
            if (!half || now == null) return; var res = frame.Get<UniversalResourceData>(); var cd = frame.Get<UniversalCameraData>(); var t = cd.cameraTargetDescriptor;
            var deep = rg.CreateTexture(new TextureDesc((t.width + 1) / 2, (t.height + 1) / 2) { format = GraphicsFormat.R32G32B32A32_SFloat, msaaSamples = MSAASamples.None, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "_FishSteamDeep" });
            using var b = rg.AddRasterRenderPass<Data>("Fish 热气的深度", out var d); d.depth = res.activeDepthTexture; d.steam = now.steam; d.desk = cd.camera == now.eye;
            b.UseTexture(d.depth); b.SetRenderAttachment(deep, 0); b.SetGlobalTextureAfterPass(deep, Deep); b.AllowPassCulling(false);   // URP 画透明那一遍声明了「用到所有全局贴图」，图会活到那时候
            b.SetRenderFunc(static (Data x, RasterGraphContext c) => { (block ??= new MaterialPropertyBlock()).SetTexture(CamDeep, x.depth); foreach (var p in x.steam) if (p.desk == x.desk && p.r.enabled) c.cmd.DrawProcedural(p.r.localToWorldMatrix, p.m, 1, MeshTopology.Triangles, 6, 1, block); });   // 深度放在属性块里，不改材质：这份材质正挂在等着要画的热气上
        }
    }

    public void Tick(FishBrain brain, FishActor actor, double t, float dt, bool here, bool snap, Camera view)
    {
        if (brain.Shifted != shifted) { if (epoch >= 0) epoch += brain.Shifted - shifted; shifted = brain.Shifted; } if (epoch < 0 || t - epoch > 3000 || t < epoch) { epoch = t; } clock = (float)(t - epoch) + 10; var s = brain.Cur; var m = brain.Meal; bool atKitchen = s != null && s.place == FishPlace.Kitchen;
        // 锅：煮的时候排气阀一小股一小股地冒；好了喷一团；盖子开着时锅口慢慢冒
        bool cooking = m != null && t > m.cookStart + 240 && t < m.cookEnd, ready = m != null && t >= m.cookEnd; float puff = cooking ? .55f + .40f * Mathf.Max(0, Mathf.Sin((float)((t - m.cookStart) % 9) * .7f)) : ready && t < m.cookEnd + 2.5 ? 1 : 0;
        double boo = s != null && s.action == "cook.startle" ? t - s.t0 : 9; if (boo < 2.5) puff = 1;   // K-22：她被吓到那一下，F0 开始大喷。量平时就到九成，看得出的是下面 _Burst 那一大团
        // 开盖：SteamPuff 那条曲线一起来先是一大团（_Burst），半秒里散成几缕，之后锅口一直慢慢冒
        Put(vent, puff, dt, 1.2f, snap); if (vent.r.enabled) vent.m.SetFloat(Burst, Mathf.SmoothStep(0, 1, (float)boo / .15f) * (1 - Mathf.SmoothStep(0, 1, ((float)boo - .3f) / 2.2f))); float lidUp = Mathf.SmoothStep(0, 1, (props.LidOpen - .55f) / .3f), open = ready ? lidUp * (.35f + .65f * Mathf.Exp(-(float)(t - m.serve) / 60)) : 0; Put(pot, Mathf.Max(open, props.SteamBurst), dt, props.SteamBurst > open || lidUp < 1 ? 8 : 1.2f, snap);   // 合盖时跟着盖子收，别飘在合上的盖子前面
        if (pot.r.enabled) pot.m.SetFloat(Burst, props.Puff);
        Put(scoop, props.ScoopSteam, dt, 8, snap);
        // 她扇的那两下：手边的几缕被带起来往画面右上飘（画面右 = −x），锅口那几缕跟着偏过去再回来
        float since = props.Fan.x / 30; bool fanning = props.Fan.x >= 0; if (fan.r.enabled != fanning) fan.r.enabled = fanning; if (fanning) { fan.r.transform.localPosition = new Vector3(props.Fan.y + .04f, props.Fan.z - .30f, props.Fan.w + .16f); fan.m.SetFloat(Amount, Mathf.SmoothStep(0, 1, since / .18f) * (1 - Mathf.SmoothStep(0, 1, (since - .30f) / .70f))); fan.m.SetFloat(Clock, clock); fan.m.SetVector(Lean, new Vector3(-.32f, .12f, 0) * Mathf.SmoothStep(0, 1, since / .6f)); }
        gust = Mathf.MoveTowards(gust, fanning && since < .5f ? 1 : 0, dt * (fanning ? 3 : .8f)); if (pot.r.enabled) pot.m.SetVector(Lean, new Vector3(-.42f * Mathf.SmoothStep(0, 1, gust), 0, 0));
        bool lit = props.ButtonGlow > .004f; if (button) { if (button.enabled != lit) button.enabled = lit; if (lit) buttonMat.SetFloat(Amount, props.ButtonGlow); }
        // 吃饱哈一口气（K-42）：饭已经没了，借碗口这一团，从 Breath 那一帧起从嘴边一小团开始，边往碗那边（画面左 = +x）飘边散开，1.7 秒没了。最浓的地方在纱高的三分之一处，所以往下放一点，不然盖在额头上像头顶冒烟
        if (props.Bowl)
        {
            float x = here && s.action == "eat.breath" ? Breath(actor) : -1; bool huff = x >= 0 && x < 1.75f; if (huff != huffing) { huffing = huff; bowl.r.transform.localScale = Vector3.one; bowl.m.SetFloat(Burst, huff ? .5f : 0); bowl.m.SetVector(Lean, huff ? new Vector3(.16f, 0, 0) : Vector3.zero); }
            if (huff) { float k = Mathf.Lerp(.26f, .5f, Mathf.SmoothStep(0, 1, x / 1.2f)); bowl.r.transform.localScale = Vector3.one * k; bowl.r.transform.localPosition = kitchen.InverseTransformPoint(actor.her.mouth.position + actor.her.profile.CrownForward * (.14f + .06f * x)) + new Vector3(.01f + .11f * x, -.03f + .03f * x - .21f * k, 0); Put(bowl, .9f * Mathf.SmoothStep(0, 1, x / .3f) * (1 - Mathf.SmoothStep(0, 1, x - .7f)), dt, 6, snap); }
            else { bowl.r.transform.localPosition = props.Bowl.localPosition + Vector3.up * (.30f + .10f * props.Rice); Put(bowl, props.Rice > .02f ? .40f + .60f * Mathf.Exp(-(float)(t - m.serve) / 70) : 0, dt, .6f, snap); }
        }
        // 碗口的热气正好在液晶屏前面：刚盛好时浓，一分多钟后只剩一两丝
        // 茶：她在的时候一直温着；人走了慢慢变弱
        float tea = m != null ? Mathf.Exp(-(float)(t - m.start) / 90) : s != null && s.action is "sleep.enter" or "sleep.loop" or "sleep.ear" or "sleep.tail" or "sleep.peek" ? 0 : 1; teaHot = snap || tea < teaHot && m != null ? tea : Mathf.MoveTowards(teaHot, tea, dt / (tea < teaHot ? 2 : 20));   // 睡下时脸正好在杯子后面：躺下去的头两秒就让热气停掉
        if (props.Mug) { mug.r.transform.localPosition = props.Mug.localPosition + props.Mug.localRotation * Vector3.up * .100f; float blow = here && s.action == "idle.tea" ? Blow(actor) : 0; mug.m.SetVector(Lean, desk.InverseTransformDirection(actor.outer.forward) * (.22f * blow)); Put(mug, teaHot, dt, 1, snap); }
        Depth(eye, true); Depth(cam, false);
        // 米流
        if (props.Flow != flowing) { flowing = props.Flow; if (flowing) { flowOn = clock; flowOff = 1e6; } else flowOff = clock; } bool rice = atKitchen && (flowing || clock - flowOff < 1 && clock >= flowOff); if (grain.enabled != rice) grain.enabled = rice; if (rice) { grainMat.SetFloat(Clock, clock); grainMat.SetVector(FlowId, new Vector4(4.321f, 1.247f, (float)flowOn, (float)flowOff)); }
        // 三个小光点：在等回答。挂在头旁边，只跟位置、慢半拍，不跟着点头转
        bool want = here && s != null && s.kind == "think"; think = snap ? (want ? 2 : 0) : want ? Mathf.Min(think + dt, 1e3f) : Mathf.Min(think, .3f) - dt; if (think < 0) think = 0; bool bub = here && brain.Asleep;
        if (think > 0 || bub) { var h = actor.her.profile.head.position; head = snap || (head - h).sqrMagnitude > .3f ? h : Vector3.Lerp(head, h, 1 - Mathf.Exp(-dt * 5)); }
        if (dots.enabled != think > 0) dots.enabled = think > 0; if (think > 0 && view)
        {
            Vector3 r = view.transform.right, u = Vector3.up; for (int i = 0; i < 3; i++) { float a = want ? Mathf.Clamp01((think - .25f * i) / .15f) : think / .3f, beat = .55f + .45f * Mathf.Pow(Mathf.Max(0, Mathf.Sin((clock / 1.2f - i * .16f) * Mathf.PI * 2)), 2); dotAt[i] = head + u * .545f + r * (.20f + .115f * i); dotAt[i].w = .026f * Mathf.Lerp(.5f, 1.08f, a); dotLit[i] = a * beat; }
            dotMat.SetVectorArray(Dot, dotAt); dotMat.SetFloatArray(Lit, dotLit);
        }
        // 睡觉：每次呼气冒一个很淡的小气泡，慢慢升、散掉
        if (bubbles.enabled != bub) bubbles.enabled = bub; if (bub && view) { Vector3 r = view.transform.right, crown = head + actor.her.profile.CrownUp * .18f; for (int i = 0; i < 2; i++) { float x = Mathf.Repeat(clock / 6.6f * .5f + i * .5f, 1) * 13.2f, a = Mathf.SmoothStep(0, 1, x / .9f) * (1 - Mathf.SmoothStep(0, 1, (x - 3.6f) / 1.6f)); bubAt[i] = crown + Vector3.up * (.36f + .075f * x) + r * (.10f + .035f * Mathf.Sin(x * 1.4f + i * 2)); bubAt[i].w = .022f + .006f * i + .004f * x; bubLit[i] = x < 5.3f ? a : 0; } bubbleMat.SetVectorArray(Dot, bubAt); bubbleMat.SetFloatArray(Lit, bubLit); }
    }
    // 下面两个只在 here 时调：她在没开的那间屋里时 FishActor 不演，Clip 还是上次的，一次没演过就是 null
    static float Breath(FishActor a) { foreach (var e in a.Clip.events) if (e.name == "Breath") return (a.Frame - e.frame) / 30; return -1; }
    static float Blow(FishActor a) { float b = 0; foreach (var e in a.Clip.events) if (e.name == "Blow") { float x = (a.Frame - e.frame) / 30; b = Mathf.Max(b, Mathf.SmoothStep(0, 1, x / .12f) * (1 - Mathf.SmoothStep(0, 1, (x - .35f) / .4f))); } return b; }
}
