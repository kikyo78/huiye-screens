using System;
using System.Collections.Generic;
using DaFeiYu;
using UnityEngine;

/// <summary>会动的道具：照片段带的道具轨摆（和她同一帧），松手以后的余摆在这里加。显隐、饭量、米流这些状态都从「哪一段、第几帧」直接算出来，所以冷启动摆到位不用补演。</summary>
public sealed class FishProps
{
    readonly FishBook book; readonly Transform desk, kitchen; readonly Dictionary<string, Transform> roots = new(); readonly Dictionary<FishTrack, Transform> bound = new();
    struct Rest { public Vector3 p, s; public Quaternion r; } readonly Dictionary<Transform, Rest> rest = new();
    readonly Transform bowl, spoon, mound, spoonRice, note, topSheet, blanket, cushion, lid, button, handle, cord, lcd, screen, mug; Transform paddleRice, fallRice, coverT; readonly SkinnedMeshRenderer boxRice; readonly int kLevel = -1, kTilt = -1, kLow = -1; readonly Transform[] ribbon = new Transform[14]; readonly GameObject[] grains;
    FishFaceClip pull, grow, press, steam, bite; readonly FishClip biteLow; public FishCharacter her;   // her：FishActor 填，勺里的饭要知道嘴在哪
    readonly int eCookCloseLatch, eCookCloseRelease, eCookOpenRelease, eCookOpenUnlatch, eCookSteamUnlatch, eCookRiceFlowOff, eCookRiceFlowOn, eCookRiceRelease, eCookServeDrop, eCookServeScoopAtRim, eCookServeShow, eCookSteamRelease, eDeskWriteShow, eDeskPocketHide, eEatBiteChew, eEatBiteSwallow, eEatBiteEmpty;   // 各动作里事件的帧号
    /// <summary>给特效和液晶屏用的状态。</summary>
    public bool Flow { get; private set; } public float LidOpen { get; private set; } public float SteamBurst { get; private set; }
    /// <summary>刚开盖那一大团：1 → 0，半秒里散掉。</summary>
    public float Puff { get; private set; } public float ScoopSteam { get; private set; } public float ButtonGlow { get; private set; }
    /// <summary>她扇热气那一下：x 已经过了几帧（<0 = 没在扇），yzw 在厨房里的位置。</summary>
    public Vector4 Fan { get; private set; } = new(-1, 0, 0, 0);
    public float Rice { get; private set; } public bool NoteUp { get; private set; } public bool HasBowl { get; private set; }
    public Transform Bowl => bowl; public Transform Mug => mug; public Transform Lcd => lcd; public Transform Button => button;

    public FishProps(FishBook b, Transform deskRoom, Transform kitchenRoom)
    {
        book = b; desk = deskRoom; kitchen = kitchenRoom; foreach (var room in new[] { desk, kitchen }) foreach (Transform t in room) roots[t.name] = t;
        bowl = Root("金属碗"); spoon = Root("勺子"); mound = Under(bowl, "RiceMound"); spoonRice = Under(spoon, "SpoonRice"); note = Root("纸条"); topSheet = Under(Root("便签本"), "TopSheet"); blanket = Root("毛毯"); cushion = Root("坐垫"); Covered();
        var ck = Root("电饭煲"); lid = Under(ck, "Lid"); button = Under(ck, "Button"); lcd = Under(ck, "LCD"); for (int i = 0; i < 14; i++) ribbon[i] = Under(ck, $"Ribbon_{i + 1:00}"); var bx = Root("米盒"); cord = Under(bx, "Cord_01"); handle = Under(bx, "Handle");
        foreach (var r in bx ? bx.GetComponentsInChildren<SkinnedMeshRenderer>(true) : new SkinnedMeshRenderer[0]) if (r.name == "Rice") { boxRice = r; kLevel = r.sharedMesh.GetBlendShapeIndex("Level"); kTilt = r.sharedMesh.GetBlendShapeIndex("Tilt40"); kLow = r.sharedMesh.GetBlendShapeIndex("LowContact"); }
        door = Root("门扇"); if (door) { hinge = new Vector2(door.localPosition.x, door.localPosition.z); doorOut = DoorSpan(b.Walk("DeskOut")); doorIn = DoorSpan(b.Walk("DeskIn")); }
        foreach (var c in b.clips) foreach (var k in c.props) { var t = Bind(k); if (t && !rest.ContainsKey(t)) rest[t] = Of(t); } foreach (var t in new[] { bowl, spoon, note, blanket, cushion, mound, lid, cord, door }) if (t && !rest.ContainsKey(t)) rest[t] = Of(t);
        eCookCloseLatch = Ev("cook.close", "Latch"); eCookCloseRelease = Ev("cook.close", "Release"); eCookOpenRelease = Ev("cook.open", "Release"); eCookOpenUnlatch = Ev("cook.open", "Unlatch"); eCookSteamUnlatch = Ev("cook.steam", "Unlatch"); eCookRiceFlowOff = Ev("cook.rice", "FlowOff"); eCookRiceFlowOn = Ev("cook.rice", "FlowOn"); eCookRiceRelease = Ev("cook.rice", "Release"); eCookServeDrop = Ev("cook.serve", "Drop"); eCookServeScoopAtRim = Ev("cook.serve", "ScoopAtRim"); eCookServeShow = Ev("cook.serve", "Show"); eCookSteamRelease = Ev("cook.steam", "Release"); eDeskWriteShow = Ev("desk.write", "Show"); eDeskPocketHide = Ev("desk.pocket", "Hide"); eEatBiteChew = Ev("eat.bite", "Chew"); eEatBiteSwallow = Ev("eat.bite", "Swallow"); eEatBiteEmpty = Ev("eat.bite", "Empty");
        screen = Under(Root("笔记本"), "Screen"); mug = Root("茶杯"); foreach (var r in ribbon) if (r && !rest.ContainsKey(r)) rest[r] = Of(r); pull = Face("cook.rice"); grow = Face("cook.serve"); press = Face("cook.start"); steam = Face("cook.steam"); bite = Face("eat.bite"); biteLow = b.Has("eat.bite.low") ? b.Clip(b.Action("eat.bite.low").clips[0]) : null; if (spoonRice) spoonRice.GetComponent<MeshRenderer>().enabled = true;
        grains = new GameObject[bowl && b.grainMesh ? b.grains.Length : 0]; for (int i = 0; i < grains.Length; i++) { var g = grains[i] = Dress("余粒", bowl, b.grainMesh, mound.GetComponent<MeshRenderer>().sharedMaterial); g.transform.SetLocalPositionAndRotation(b.grains[i].position, b.grains[i].rotation); g.SetActive(false); }
        foreach (var x in new[] { spoonRice }) if (x && !rest.ContainsKey(x)) rest[x] = Of(x); Extra(); Reset();
    }
    static Rest Of(Transform t) => new() { p = t.localPosition, r = t.localRotation, s = t.localScale };
    Transform Root(string n) => roots.TryGetValue(n, out var t) ? t : null;
    static Transform Under(Transform r, string n) { if (!r) return null; foreach (var t in r.GetComponentsInChildren<Transform>(true)) if (t != r && t.name == n) return t; return null; }
    Transform Bind(FishTrack k) { if (bound.TryGetValue(k, out var t)) return t; var r = Root(k.prop); return bound[k] = !r ? null : k.path == "" ? r : r.Find(k.path); }
    FishFaceClip Face(string action) { var a = book.Action(action); var c = a == null || a.clips.Length == 0 ? null : book.Clip(a.clips[0]); return c?.face ? FishFaceClip.Parse(c.face.text) : null; }
    /// <summary>动作里某个事件在第几帧（没有就是 -1）。</summary>
    int Ev(string action, string name) { var c = book.Clip(book.Action(action).clips[0]); if (c != null) foreach (var e in c.events) if (e.name == name) return e.frame; return -1; }
    /// <summary>运行时补的小件：画法（层、渲染层、探针）跟着碗里那座饭山。</summary>
    GameObject Dress(string n, Transform p, Mesh mesh, Material mat)
    {
        var like = mound.GetComponent<MeshRenderer>(); var g = new GameObject(n) { layer = mound.gameObject.layer }; g.transform.SetParent(p, false); g.AddComponent<MeshFilter>().sharedMesh = mesh; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.renderingLayerMask = like.renderingLayerMask; r.lightProbeUsage = like.lightProbeUsage; r.reflectionProbeUsage = like.reflectionProbeUsage; return g;
    }
    /// <summary>盖在身上的那张毯子：网格从 FishBook 来，材质、层跟着叠好的那张。只有一张露面，形态键照片段逐帧写。</summary>
    void Covered()
    {
        if (!blanket || !book.coverMesh) return; var like = blanket.GetComponentInChildren<MeshRenderer>(true); var g = new GameObject("盖毯") { layer = blanket.gameObject.layer }; coverT = g.transform; coverT.SetParent(desk, false); roots["盖毯"] = coverT; cover = g.AddComponent<SkinnedMeshRenderer>(); cover.sharedMesh = book.coverMesh; var ms = new Material[book.coverMesh.subMeshCount]; Array.Fill(ms, like.sharedMaterial); cover.sharedMaterials = ms; cover.localBounds = book.coverMesh.bounds; cover.updateWhenOffscreen = false; cover.forceMatrixRecalculationPerRender = true;
        cover.shadowCastingMode = like.shadowCastingMode; cover.renderingLayerMask = like.renderingLayerMask; cover.lightProbeUsage = like.lightProbeUsage; cover.reflectionProbeUsage = like.reflectionProbeUsage; coverKey = Array.ConvertAll(book.coverKeys, k => book.coverMesh.GetBlendShapeIndex(k)); g.SetActive(false);
        var soft = new MaterialPropertyBlock(); soft.SetFloat("_Occlusion", .9f); soft.SetFloat("_Wrap", CoverWrap); soft.SetColor("_Night", CoverNight); cover.SetPropertyBlock(soft);   // 材质是叠好那张的，遮蔽图也是：原样用在盖着的上面是一道道黑条纹。台灯斜着照，背光的坡几乎没有光：明暗过渡放软、夜里加一点环境光
    }
    const float CoverWrap = .7f; static readonly Color CoverNight = new(.060f, .068f, .082f);
    SkinnedMeshRenderer cover; int[] coverKey = { }; MeshRenderer folded;
    /// <summary>照片段第 f 帧露哪张毯子、盖着的那张捏成什么形状。c 为空或没有毯子轨：叠好的那张放着。</summary>
    void Wrap(FishClip c, float f)
    {
        if (!coverT) return; int w = coverKey.Length + 1, n = c == null ? 0 : c.cover.Length / w; bool on = false; if (n > 0) { int a = Mathf.Clamp((int)f, 0, n - 1), b = Mathf.Min(a + 1, n - 1); on = c.cover[a * w] > .5f; if (on) for (int i = 0; i < coverKey.Length; i++) cover.SetBlendShapeWeight(coverKey[i], Mathf.Lerp(c.cover[a * w + 1 + i], c.cover[(c.cover[b * w] > .5f ? b : a) * w + 1 + i], f - a)); } Show(coverT, on); Show(blanket, !on);
        if (!folded) folded = blanket.GetComponentInChildren<MeshRenderer>(true); var lb = folded.localBounds; var at = desk.InverseTransformPoint(folded.transform.TransformPoint(lb.center)); var m = desk.worldToLocalMatrix * folded.transform.localToWorldMatrix; float Half(int r) => (Mathf.Abs(m[r, 0]) * lb.extents.x + Mathf.Abs(m[r, 1]) * lb.extents.y + Mathf.Abs(m[r, 2]) * lb.extents.z) * .9f; FishLight.Mat = on ? FishLight.NoMat : new Vector4(at.x, at.z, Half(0), Half(2));   // 桌上那一圈接触的暗：盖到身上就没有了
    }
    /// <summary>勺头上的饭团、正在落下的饭团：用碗里那座饭山的网格缩小来顶（道具里没有单独做）。</summary>
    void Extra()
    {
        var blade = Under(Root("饭勺"), "Shamoji"); if (!blade || !mound) return; var src = mound.GetComponent<MeshRenderer>(); var mesh = mound.GetComponent<MeshFilter>().sharedMesh;
        var st = new MaterialPropertyBlock(); st.SetVector("_BaseMap_ST", new Vector4(.44f, .44f, 0, 0)); Transform Make(string n, Transform p) { var t = Dress(n, p, mesh, src.sharedMaterial).transform; t.GetComponent<MeshRenderer>().SetPropertyBlock(st); return t; }   // 饭山缩到四成多，贴图放大回来：一粒还是 9 毫米，和碗里一样
        var c = mesh.bounds.center; paddleRice = Make("勺上的饭", blade); paddleRice.localScale = new Vector3(.46f, .34f, .46f); paddleRice.localRotation = Quaternion.Euler(90, 0, 0); paddleRice.localPosition = new Vector3(0, 1.0f, .045f) - paddleRice.localRotation * Vector3.Scale(c - new Vector3(0, mesh.bounds.extents.y, 0), paddleRice.localScale);
        fallRice = Make("落下的饭", kitchen); fallRice.localScale = Vector3.one * .42f; paddleRice.gameObject.SetActive(false); fallRice.gameObject.SetActive(false);
    }

    // ---------------- 轨 ----------------
    static void Write(Transform t, FishTrack k, float f, float w, in Rest from)
    {
        var x = At(k, f); if (w < 1) x = Mix(from, x, w); t.SetLocalPositionAndRotation(x.p, x.r); t.localScale = x.s;
    }
    static Rest Mix(in Rest a, in Rest b, float u) => new() { p = Vector3.Lerp(a.p, b.p, u), r = Quaternion.Slerp(a.r, b.r, u), s = Vector3.Lerp(a.s, b.s, u) };
    static Rest At(FishTrack k, float f)
    {
        int n = k.data.Length / 10; f = Mathf.Clamp(f, 0, n - 1); int a = (int)f * 10, b = Mathf.Min((int)f + 1, n - 1) * 10; float u = f - (int)f; var d = k.data;
        var p = Vector3.Lerp(new Vector3(d[a], d[a + 1], d[a + 2]), new Vector3(d[b], d[b + 1], d[b + 2]), u); var q = Quaternion.Slerp(new Quaternion(d[a + 3], d[a + 4], d[a + 5], d[a + 6]), new Quaternion(d[b + 3], d[b + 4], d[b + 5], d[b + 6]), u); var s = Vector3.Lerp(new Vector3(d[a + 7], d[a + 8], d[a + 9]), new Vector3(d[b + 7], d[b + 8], d[b + 9]), u);
        return new Rest { p = p, r = q, s = s };
    }
    void Apply(FishClip c, float f, float low = 0)
    {
        foreach (var k in c.props)
        {
            var t = Bind(k); if (!t) continue; float w = 1;
            if (low > 0 && biteLow != null) foreach (var o in biteLow.props) if (o.prop == k.prop && o.path == k.path) { var x = Mix(At(k, f), At(o, f), low); t.SetLocalPositionAndRotation(x.p, x.r); t.localScale = x.s; w = -1; break; }   // 饭低了：勺子和她同一个权重往低位那条混
            if (w >= 0) Write(t, k, f, w, rest[t]);
        }
    }
    /// <summary>一段演完：道具停在它最后那一帧。</summary>
    public void Finish(FishSeg s) { if (s.clip == "") return; var c = book.Clip(s.clip); if (c != null && c.props.Length > 0) { Unswing(); Apply(c, s.Frame(s.t1), s.action == "eat.bite" ? s.Mix(s.t1) : 0); Base(); } if (s.clip == book.Action("eat.leave").clips[0] && bowl) Put(bowl); }   // 推出画面后碗复位到 (−196, −448, 0)
    void Put(Transform t) { if (t && rest.TryGetValue(t, out var r)) { t.SetLocalPositionAndRotation(r.p, r.r); t.localScale = r.s; } }
    /// <summary>全部道具回到刚搭好时的样子（演出重建前调，免得把半路的位置当成静止）。</summary>
    public void Restore() { Reset(); if (paddleRice) paddleRice.gameObject.SetActive(false); if (fallRice) fallRice.gameObject.SetActive(false); foreach (var g in grains) if (g) { if (Application.isPlaying) UnityEngine.Object.Destroy(g); else UnityEngine.Object.DestroyImmediate(g); } foreach (var x in new[] { paddleRice, fallRice, coverT }) if (x) { if (Application.isPlaying) UnityEngine.Object.Destroy(x.gameObject); else UnityEngine.Object.DestroyImmediate(x.gameObject); } }
    void Reset() { foreach (var t in rest.Keys) Put(t); Base(); }
    /// <summary>余摆的底：现在这一刻没有余摆时的角度。</summary>
    /// <summary>有人调了时钟：余摆从什么时候开始荡的，跟着挪。</summary>
    public void Shift(double d) { wob0 += d; wob1 += wob1 < 0 ? -d : d; wob2 += d; }
    /// <summary>把上一帧的余摆撤掉：会动的节点先回到底上，再让道具轨写、再加这一帧的余摆。轨里没有的节点也不会越加越偏。</summary>
    void Unswing() { for (int i = 2; i < 14; i++) if (ribbon[i]) ribbon[i].localRotation = ribbonBase[i]; if (lid) lid.localRotation = lidBase; if (cord) cord.localRotation = cordBase; }
    void Base() { for (int i = 0; i < 14; i++) if (ribbon[i]) ribbonBase[i] = ribbon[i].localRotation; if (lid) lidBase = lid.localRotation; if (cord) cordBase = cord.localRotation; }
    /// <summary>直接就位：全部回到静止，再把这顿饭里已经演过的段落各摆到末帧。</summary>
    public void Seek(FishBrain brain, double t)
    {
        Reset(); wob0 = wob1 = wob2 = -99; if (brain.Meal != null) { foreach (var s in brain.Meal.segs) { if (s.t1 > t || s == brain.Cur) break; Finish(s); } Base(); }
        else if (brain.Asleep) { var a = book.Clip(book.Action("sleep.enter").clips[0]); if (a != null) Apply(a, a.last); } flat = 0;
    }

    // ---------------- 每帧 ----------------
    double wob0 = -99, wob1 = -99, wob2 = -99; float flat; const float Plump = 1.065f;   // flat：坐垫现在的高度缩放（0 = 还没定）；没人坐时比布局里（坐着时）鼓 6.5%
    readonly Quaternion[] ribbonBase = new Quaternion[14]; Quaternion cordBase, lidBase;
    public void Tick(FishBrain brain, double t, float dt, FishClip clip, float f, bool walking)
    {
        if (clip == null && act != "") Seek(brain, t); var s = brain.Cur; var m = brain.Meal; act = clip != null && !walking ? s.action : ""; frame = f; Unswing(); if (act != "" && clip.props.Length > 0) Apply(clip, f, act == "eat.bite" ? s.Mix(t) : 0); Base();
        NoteUp = brain.NoteUp(t); if (note) Show(note, NoteUp || In("desk.pocket", 0, eDeskPocketHide)); if (topSheet) { bool tearing = In("desk.write", 0, 999); Show(topSheet, !(NoteUp || tearing && f >= eDeskWriteShow)); if (!tearing) Put(topSheet); } Wrap(act != "" ? clip : null, f);   // 撕走的那页藏起来；回家以后便签本上又是完整的一页
        // 坐垫：起身、落座照片段压，走开以后停在鼓着的样子
        if (cushion) { var r = rest[cushion].s; bool sat = m == null && !brain.Out || s.action is "desk.rise" or "desk.sit"; float want = act != "" && clip.seat.Length > 0 ? clip.seat[Mathf.Clamp((int)(f + .5f), 0, clip.seat.Length - 1)] : sat ? r.y : r.y * Plump; flat = flat == 0 || act != "" && clip.seat.Length > 0 ? want : Mathf.MoveTowards(flat, want, dt * .1f); cushion.localScale = new Vector3(r.x, flat, r.z); }
        if (door) { float o = DoorOpen(m, t); DoorMoving = o != doorWas; doorWas = o; door.localRotation = rest[door].r * Quaternion.Euler(0, 110 * o, 0); }   // 常态 10°（布局 yaw 100）→ 通行 120°（yaw 210），不超过 125°
        if (kitchen == null || !kitchen.gameObject.activeInHierarchy) return;
        // 盛饭、吃饭
        float level = 0; HasBowl = false; bool empty = false;
        if (m != null && s.place == FishPlace.Kitchen && t < m.kitchenOut)
        {
            // 碗里还剩多少：第 k 口在 F52–62 按 BiteEase 减掉，最后一口剩 0.1，收尾 F194–214 归零，留几粒余饭
            m.Bowl(s, t, out int eaten, out bool served, out empty); if (!served && s.action == "cook.serve" && grow != null) level = grow.Curve("RiceMoundGrow", f / 30);
            if (served) { level = FishMeal.After(eaten, m.bites); if (bite != null && act == "eat.bite") { if (s.from == 31 && s.kind == "eat") level = Mathf.Lerp(level, FishMeal.After(eaten + 1, m.bites), bite.Curve("BiteEase", f / 30)); else if (s.from == 194 && s.kind == "eat") { level *= 1 - bite.Curve("RiceEmptyEase", f / 30); empty = f >= eEatBiteEmpty; } } } if (empty) level = 0; HasBowl = t > m.serve;
        }
        Rice = level; if (mound) { Show(mound, level > .01f); book.Rice(level, out var o, out var k); var r = rest[mound]; mound.localPosition = r.p + o; mound.localScale = Vector3.Scale(r.s, k); } foreach (var g in grains) if (g.activeSelf != empty) g.SetActive(empty);
        if (spoonRice) { bool on = FishMeal.Scoop(act != "" ? clip : null, f, out float end); Show(spoonRice, on); if (on) { float k = 1 - Mathf.SmoothStep(0, 1, (f - end + 10) / 10); var r = rest[spoonRice]; var lip = her.mouth.position + her.profile.CrownForward * .04f; spoonRice.localScale = r.s * k; spoonRice.position = Vector3.Lerp(lip, spoonRice.parent.TransformPoint(r.p), k); } }   // 勺子最近时饭团中心离嘴也有 17 毫米；嘴 F125 开始合、F131 合上：F121 起整团往嘴里缩，合上时正好没了。刮碗底（K-40）那一勺也是 Hide 后 3 帧合上（F111）
        ButtonGlow = In("cook.start", 0, 999) && press != null ? press.Curve("ButtonGlow", f / 30) : 0;
        if (paddleRice) { int a = eCookServeScoopAtRim + 3, d = eCookServeDrop, e = eCookServeShow; Show(paddleRice, In("cook.serve", a, d)); bool fall = In("cook.serve", d, e); if (fall) { float u = (f - d) / (e - d); fallRice.localPosition = Vector3.Lerp(dropFrom, bowl.localPosition + Vector3.up * .34f, u * u * .7f + u * .3f); } else dropFrom = kitchen.InverseTransformPoint(paddleRice.position); Show(fallRice, fall); }
        if (spoon && bowl && !(act != "" && FishMeal.Spoon(clip))) { spoon.localPosition = bowl.localPosition + book.spoonOnBowl.position; spoon.localRotation = book.spoonOnBowl.rotation; }   // 小勺平时搭在碗里，跟着碗走；片段自己带勺子轨时听片段的
        // 米盒：米面跟着前倾走，Level 只用 0.05（倒米时不超过 0.1）
        Flow = In("cook.rice", eCookRiceFlowOn, eCookRiceFlowOff); if (boxRice) { float p = In("cook.rice", 0, 999) && pull != null ? pull.Curve("Pull", f / 30) : 0; boxRice.SetBlendShapeWeight(kLevel, 5); boxRice.SetBlendShapeWeight(kTilt, 100 * p); boxRice.SetBlendShapeWeight(kLow, 5 * p); }   // 倒米时不压暗箱里的米（_Dim 不再写）：米一流箱子就变色，看着像灯暗了；米流靠形状和一点明暗认出来
        LidOpen = lid ? Mathf.Clamp01(Quaternion.Angle(Quaternion.identity, lid.localRotation) / 100) : 0;
        SteamBurst = In("cook.steam", 0, 999) && steam != null ? steam.Curve("SteamPuff", f / 30) : 0; if (act != "cook.steam") puffAt = -1; else if (puffAt < 0 && SteamBurst > .05f) puffAt = f; Puff = puffAt < 0 ? 0 : 1 - Mathf.SmoothStep(0, 1, (f - puffAt - 3) / 14); Fan = new Vector4(-1, 0, 0, 0); if (act == "cook.steam") foreach (var e in clip.events) if (e.name == "SteamFan" && f >= e.frame && f < e.frame + 30) Fan = new Vector4(f - e.frame, e.at.x, e.at.y, e.at.z); int sc = eCookServeScoopAtRim; ScoopSteam = In("cook.serve", sc - 5, sc + 40) ? Mathf.SmoothStep(0, 1, (f - sc + 5) / 5) * Mathf.Exp(-Mathf.Max(0, f - sc - 8) / 12) : 0;
        Wobble(t);
    }
    /// <summary>嚼饭的脸：从咬完第一下嚼开始（F138），嘴一直嚼到两口之间的第一拍快结束，再咽下去、眯眼一笑（F183）。身体照常走片段，脸单独在 Chew…Swallow 之间来回。note 是 gulp 的那一口（后面马上喊烫）照片段自己的嚼法，F194 嘴已经合上。</summary>
    public float ChewFace(FishSeg s, float f, double t)   // 最后一口后面没有停顿，照片段原来的嚼法（mix = 1）
    {
        if (s.action != "eat.bite" || eEatBiteChew < 0 || eEatBiteSwallow < 0) return f; float x; if (s.kind == "chew") { if (t - s.t0 > FishSeg.ChewSec || !s.beats.StartsWith('c')) return 194; x = 194 - eEatBiteChew + (float)(t - s.t0) * 30; } else if (s.from == 31 && f >= eEatBiteChew && s.mix0 < .999f && s.note != "gulp") x = f - eEatBiteChew; else return f;
        const float Span = 37; float end = Span * 5; return x < end ? eEatBiteChew + Mathf.PingPong(x, Span) : Mathf.Min(194, eEatBiteChew + Span + x - end);   // 5 个来回 + 咽 = 56 帧（片段里）+ 148 帧（第一拍）
    }
    // ---------------- 门扇（E3） ----------------
    readonly Transform door; readonly Vector2 hinge, doorOut = new(-1, -1), doorIn = new(-1, -1); const float DoorSwing = 1.2f, DoorLead = .3f; float doorWas; public bool DoorMoving { get; private set; }   // 门开关时她在画外，书桌降到 idleFps，门会一跳一跳：FishLife 看这个，转着的时候按 15 帧画
    /// <summary>根点（房间局部 x、z）到开了 deg 度的门扇的俯视距离：门扇局部 x .012–.870、z 0–.145（扇和黄铜件的包围盒），原点在合页。</summary>
    float DoorGap(Vector2 p, float deg) { float a = (90 + deg) * Mathf.Deg2Rad; var d = p - hinge; float x = d.x * Mathf.Cos(a) - d.y * Mathf.Sin(a), z = d.x * Mathf.Sin(a) + d.y * Mathf.Cos(a); return new Vector2(Mathf.Max(0, Mathf.Max(.012f - x, x - .870f)), Mathf.Max(0, Mathf.Max(-z, z - .145f))).magnitude; }
    /// <summary>一段书桌走位里门扇必须全开的帧（起、止）：门扇停在 10°…120° 之间任何一个角度都离她的根点不到 0.30 BU（REPORT_E3 第 15 条门扇高部的净距）。没有这样的帧返回 (−1, −1)。</summary>
    Vector2 DoorSpan(FishWalk w)
    {
        float a = -1, b = -1; if (w == null) return new Vector2(a, b);
        for (int f = 0; f <= w.last; f++) { var r = w.Root(f); var p = new Vector2(r.x, r.z); for (int deg = 10; deg < 120; deg += 5) if (DoorGap(p, deg) < .30f) { if (a < 0) a = f; b = f; break; } }
        return new Vector2(a, b);
    }
    /// <summary>门扇现在开了几成（0 = 常态 10°，1 = 通行 120°）：这顿饭里 DeskOut、DeskIn 两段走位，要全开的那几帧之前 DoorLead 秒开到底（再往前 DoorSwing 秒起步），之后 DoorLead 秒开始关、DoorSwing 秒关回去。
    /// 要全开的帧落在剪掉的画外段里时，按这一段第一帧 / 最后一帧算（DeskIn 一露面门就是开的，DeskOut 走出画面以后才关）。只看时刻，冷启动、跳时间都不用补演。</summary>
    float DoorOpen(FishMeal m, double t)
    {
        if (m == null) return 0; float best = 0;
        for (int i = 0; i < m.segs.Count; i++)
        {
            var s = m.segs[i]; var span = s.walk == "DeskOut" ? doorOut : s.walk == "DeskIn" ? doorIn : new Vector2(-1, -1); if (span.x < 0 || span.y < s.from || span.x > s.to) continue;
            double a = s.t0 + (Mathf.Max(span.x, s.from) - s.from) / 30.0 / s.speed - DoorLead, b = s.t0 + (Mathf.Min(span.y, s.to) - s.from) / 30.0 / s.speed + DoorLead;
            float o = Mathf.SmoothStep(0, 1, (float)((t - a + DoorSwing) / DoorSwing)) * (1 - Mathf.SmoothStep(0, 1, (float)((t - b) / DoorSwing))); if (o > best) best = o;
        }
        return best;
    }
    Vector3 dropFrom; string act = ""; float frame, puffAt = -1; bool In(string action, float a, float b) => act == action && frame >= a && frame < b;
    static void Show(Transform t, bool on) { if (t && t.gameObject.activeSelf != on) t.gameObject.SetActive(on); }
    /// <summary>她松手以后的自由段：盖子合上弹一下、开到底晃一下，丝带和鲸尾拉绳慢慢荡停。道具轨先写好底，再在底上加角度，不累积。</summary>
    void Wobble(double t)
    {
        if (!lid) return; if (In("cook.open", 0, eCookOpenRelease) || In("cook.steam", 0, eCookSteamRelease) || In("cook.close", 0, eCookCloseRelease)) wob0 = t; if (In("cook.open", 0, eCookOpenUnlatch + 20) || In("cook.steam", 0, eCookSteamUnlatch + 20)) wob1 = t; if (In("cook.close", 0, eCookCloseLatch)) wob1 = -t; if (In("cook.rice", 0, eCookRiceRelease)) wob2 = t;
        float a = (float)(t - wob0), b = (float)(t - Math.Abs(wob1)), c = (float)(t - wob2);
        if (a < 8) for (int i = 2; i < 14; i++) if (ribbon[i]) ribbon[i].localRotation = ribbonBase[i] * Quaternion.Euler(0, 0, 1.3f * Mathf.Exp(-.9f * a) * Mathf.Sin(5.2f * a - .28f * i) * Mathf.Clamp01(a * 4)); else { } else for (int i = 2; i < 14; i++) if (ribbon[i]) ribbon[i].localRotation = ribbonBase[i];
        lid.localRotation = b > 0 && b < 2 ? lidBase * Quaternion.Euler(wob1 < 0 ? -1.6f * Mathf.Exp(-7 * b) * Mathf.Abs(Mathf.Sin(16 * b)) : 2.2f * Mathf.Exp(-3.6f * b) * Mathf.Sin(13 * b), 0, 0) : lidBase;
        if (cord) cord.localRotation = c < 9 && c > 0 ? cordBase * Quaternion.Euler(0, 0, 1.1f * Mathf.Exp(-.55f * c) * Mathf.Sin(2.9f * c)) : cordBase;
    }

    // ---------------- 视线目标 ----------------
    /// <summary>片段事件里的目标名 → 世界里的点。Idle 这类没有目标的返回 false。</summary>
    public bool Find(string name, Transform her, out Vector3 at)
    {
        at = default; switch (name)
        {
            case "Laptop_Look": case "Laptop_Screen": case "Keyboard": if (!screen) return false; at = screen.position; return true;
            case "Cup_Grip": case "Cup_Lip": case "Cup_Rest": case "Steam_Point": case "Mug": if (!mug) return false; at = mug.position + her.up * .09f; return true;
            case "Blanket": if (!blanket) return false; at = blanket.position + her.up * .05f; return true;
            case "Note_Point": case "NoteCard": if (!note) return false; at = note.position + her.up * .08f; return true;
            case "Lap": case "Apron_Pocket": case "Apron.C": at = her.position + her.up * .16f + her.forward * .22f; return true;
            case "Head_FX": at = her.position + her.up * 1.1f + her.forward * .35f; return true;
            case "Window_Look": at = desk.TransformPoint(new Vector3(1.2f, 1.05f, 0)); return true;   // E3 布局的 Window_Look 锚点（大窗）
            case "Window_Side": at = desk.TransformPoint(new Vector3(4.2f, 1.5f, 0)); return true;   // 她右后方那块玻璃（任务单_B2 的坐标表）：D-09 看窗外、雨停
            case "Arch_Look": if (book.arch == Vector3.zero) return false; at = desk.TransformPoint(book.arch); return true;   // 拱门洞口中心（FishCook 从 layout_desk.json 读）：G-18 瞄一眼要去的方向，身体不转，头按视线角的 42% 跟
            case "Book_Look": at = desk.TransformPoint(new Vector3(1.4f, .05f, 2.439f)); return true;   // 地上那本摊开的本子（D-04）
            case "Lamp_Look": at = desk.TransformPoint(frame < 94 ? new Vector3(.726f, .135f, 1.356f) : new Vector3(.415f, 1.16f, 1.437f)); return true;   // 台灯（D-12）：拍之前看灯座，F94 起抬头看灯罩
            case "Sign_Up": at = desk.TransformPoint(new Vector3(0, 1.15f, 2.672f)); return true;   // 拱门边两块木牌（layout_desk.json 的锚点）：H-02 看上牌、看下牌
            case "Sign_Down": at = desk.TransformPoint(new Vector3(0, .80f, 2.672f)); return true;
            case "Monitor_Dir": at = desk.TransformPoint(new Vector3(6, 1.6f, 6)); return true;      // 你主屏的方向（水冷屏前面偏左）
            case "ScreenLeft": at = her.position + her.up * .6f + her.forward - her.right * .9f; return true;
            case "ScreenRight": at = her.position + her.up * .6f + her.forward + her.right * .9f; return true;
            case "Bowl": if (!bowl) return false; at = bowl.position + Vector3.up * .34f; return true;
            case "Steam_Vent": at = kitchen.TransformPoint(new Vector3(.372f, 2.044f, 2.602f)); return true;   // 这三个都是她身前的替身点（F组_看片结论.md）：真的排气阀、米盒在她身后，填真位置眼睛看不到
            case "Rice_Box": at = kitchen.TransformPoint(new Vector3(1.177f, 2.602f, 2.478f)); return true;
            case "Look_Home": at = kitchen.TransformPoint(new Vector3(2.726f, .632f, 3.048f)); return true;
            case "LCD": if (!lcd) return false; at = lcd.position; return true;
            default: return false;
        }
    }
}
