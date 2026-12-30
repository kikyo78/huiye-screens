using System;
using System.Collections.Generic;
using DaFeiYu;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

/// <summary>演出层：拿 FishBrain 给的「这一段 + 当前时刻」，把她摆成那一帧。每帧顺序：
/// 片段（PlayableGraph 手动推进，最多 4 路交叉淡化）→ 根位移（root.json / 走位 / 站着等的钉根）→ 走位表的叠加（回头、点头、尾巴）→ 尾巴层（L-07 卷尾覆盖、翘尾增量）→ 程序层（呼吸、头颈跟随、尾巴、耳鳍，乘在片段结果上，不烘、不累积）→ 脚底锁定（两骨 IK）→ 道具 →
/// FishCharacter.Tick（头发裙摆、拍尾触地、表情、视线、侧脸、着色）。
/// 片段不带程序层；这里每帧先 Evaluate 把全身骨头重写一遍，所以程序层不用「先还原」。</summary>
public sealed class FishActor : IDisposable
{
    public readonly FishCharacter her; public readonly Transform outer; public readonly FishBook book; public readonly FishProps props;
    readonly Transform desk, kitchen; PlayableGraph graph; AnimationMixerPlayable mixer; const int N = 4;   // 混合器有 2N 路输入：后 N 路给「同一帧、低位那条」（吃饭的勺子高度）用
   
    struct Slot { public FishSeg seg; public float w, w0; public int clip; public bool low; public Vector4 root; public FishFaceClip face; public float gait, beat; }   // gait、beat：叠着的走法几成、第几帧
    readonly Slot[] slots = new Slot[N]; int top = -1; double fadeFrom; float fade; AnimationClipPlayable[] cache; FishFaceClip[] faces; readonly Dictionary<string, int> index = new();
    /// <summary>不过这一帧的头发弹簧：换房间、直接就位时为真。</summary>
    public bool Snapped { get; private set; } public FishSeg Seg => top < 0 ? null : slots[top].seg; public float Frame { get; private set; } public FishClip Clip { get; private set; }
    /// <summary>小屏亮着（0–1）：给 FishLight 的屏幕光用。</summary>
    public float ScreenOn { get; private set; }
    /// <summary>测试用：关掉脚底锁定 / 程序层，量差别。</summary>
    public static bool FootLock = true, Overlay = true;

    public FishActor(FishBook b, FishCharacter h, Transform deskRoom, Transform kitchenRoom)
    {
        book = b; her = h; outer = h.transform.parent; desk = deskRoom; kitchen = kitchenRoom; props = new FishProps(b, deskRoom, kitchenRoom) { her = h }; Bones();
        var all = her.animator.GetComponentsInChildren<Transform>(true); foreach (var c in b.clips) if (c.blend != "") tails[c] = Array.ConvertAll(c.mask, n => Array.Find(all, x => x.name == n)); perk = b.Has("tail.perk") ? b.Clip(b.Action("tail.perk").clips[0]) : null;
        cache = new AnimationClipPlayable[b.clips.Length * N * 2]; low = b.Has("eat.bite.low") ? b.Action("eat.bite.low").clips[0] : ""; faces = new FishFaceClip[b.clips.Length]; for (int i = 0; i < b.clips.Length; i++) { index[b.clips[i].id] = i; if (b.clips[i].face) faces[i] = FishFaceClip.Parse(b.clips[i].face.text); }
        her.animator.runtimeAnimatorController = null; her.animator.applyRootMotion = false; her.animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        graph = PlayableGraph.Create("大肥鱼"); graph.SetTimeUpdateMode(DirectorUpdateMode.Manual); mixer = AnimationMixerPlayable.Create(graph, N * 2); AnimationPlayableOutput.Create(graph, "身体", her.animator).SetSourcePlayable(mixer); graph.Play();
        _ = her.TailPat;   // 拍尾的数据现在就备好：留到第一次拍尾才建，那一帧会多分配 26 KB（按完开始键以后那一下）
        her.face.autoBlink = false; her.face.clipWeight = 1; her.face.expression = FishFace.Expression.Rest; her.gaze.target = look = new GameObject("视线目标").transform; look.SetParent(outer.parent, false);
    }
    readonly string low; double shifted;
    public void Dispose() { if (desk) props.Restore(); if (graph.IsValid()) graph.Destroy(); if (look) { if (Application.isPlaying) UnityEngine.Object.Destroy(look.gameObject); else UnityEngine.Object.DestroyImmediate(look.gameObject); } }

    // ---------------- 骨头 ----------------
    sealed class Bone { public Transform t; public Quaternion bind; }   // bind：绑定姿势下相对角色根的朝向
    Bone chest, head, shoulderL, shoulderR, tail2, tail3, tail4, flukeL, flukeR, tipL, tipR, finL, finR, sprout, spine, tail1; readonly Transform[] thigh = new Transform[2], shin = new Transform[2], foot = new Transform[2], arm = new Transform[2], fore = new Transform[2], hand = new Transform[2]; readonly Vector3[] footBack = new Vector3[2]; Quaternion hipsBind, spineBind, neckBind;   // 后三个：Spine、Tail01 的父骨，Chest 的，Head 的
    void Bones()
    {
        // 先把骨架摆回绑定姿势，取每根骨「头朝上」时的朝向。弹簧系统自己记着绑定姿势（FishDynamics.CaptureBind），不用管
        var root = her.transform; var bind = new Dictionary<Transform, Matrix4x4>();
        foreach (var r in her.GetComponentsInChildren<SkinnedMeshRenderer>(true)) { var bs = r.bones; var bp = r.sharedMesh.bindposes; for (int i = 0; i < bs.Length; i++) if (bs[i] && !bind.ContainsKey(bs[i])) bind[bs[i]] = root.worldToLocalMatrix * r.transform.localToWorldMatrix * bp[i].inverse; }
        foreach (var t in her.animator.GetComponentsInChildren<Transform>(true)) if (bind.TryGetValue(t, out var m)) { var w = root.localToWorldMatrix * m; t.SetPositionAndRotation(w.GetColumn(3), w.rotation); }
        Transform F(string n) => Array.Find(her.animator.GetComponentsInChildren<Transform>(true), t => t.name == n); var inv = Quaternion.Inverse(root.rotation);
        Bone B(string n) { var t = F(n); return t ? new Bone { t = t, bind = inv * t.rotation } : null; }
        chest = B("Chest"); spine = B("Spine"); head = B("Head"); shoulderL = B("Shoulder.L"); shoulderR = B("Shoulder.R"); tail2 = B("Tail02"); tail3 = B("Tail03"); tail4 = B("Tail04"); flukeL = B("Fluke.L"); flukeR = B("Fluke.R"); tipL = B("FlukeTip.L"); tipR = B("FlukeTip.R"); finL = B("Fin.L"); finR = B("Fin.R"); sprout = B("Sprout"); tail1 = B("Tail01"); hipsBind = B("Hips").bind; spineBind = spine.bind; neckBind = B("Neck").bind;
        for (int k = 0; k < 2; k++) { string s = k == 0 ? ".L" : ".R"; thigh[k] = F("Thigh" + s); shin[k] = F("Shin" + s); foot[k] = F("Foot" + s); footBack[k] = Quaternion.Inverse(B("Foot" + s).bind) * Vector3.forward; arm[k] = F("UpperArm" + s); fore[k] = F("Forearm" + s); hand[k] = F("Hand" + s); }
    }
    /// <summary>在骨头自己的身体坐标里加一点角度（俯仰、转、滚；轴向同 P09 的 Joint.Apply，绑定姿势下就是角色根的轴）。躺着、坐着都对。</summary>
    static void Add(Bone b, float pitch, float yaw, float roll) { if (b == null || pitch == 0 && yaw == 0 && roll == 0) return; b.t.rotation = b.t.rotation * (Quaternion.Inverse(b.bind) * Quaternion.Euler(pitch, yaw, roll) * b.bind); }

    /// <summary>走位表的叠加：在父骨静止时的坐标里先转一下，再接片段原来的旋转（Desk_WalkPlan.json overlay.playback 的公式，已换到 Unity 轴）。look 回头、nod 点头都是度。</summary>
    static void Pre(Bone b, Quaternion parentBind, float nod, float look) { var r = Quaternion.Euler(0, look, 0) * Quaternion.Euler(nod, 0, 0); b.t.localRotation = Quaternion.Inverse(parentBind) * r * parentBind * b.t.localRotation; }
    // ---------------- 片段 ----------------
    int Index(FishSeg s, bool past, double t, out float frame, out FishClip c, out FishWalk w)   // past：正在淡出的那一段，接着往前放
    {
        frame = past ? s.Past(t) : s.Frame(t); w = null; string id = s.clip;
        if (s.walk != "") { w = book.Walk(s.walk); int i = Mathf.Clamp((int)(frame + .5f), 0, w.last); id = book.Action(FishBook.Sources[w.src[i]]).clips[0]; }
        c = book.Clip(id); return index[id];
    }
    /// <summary>走路的源帧：两帧之间插值；换段（起步 → 循环 → 停步）和绕圈那一帧不插。</summary>
    static float Src(FishWalk w, float f) { int i = Mathf.Clamp((int)f, 0, w.last), j = Mathf.Min(i + 1, w.last); float a = w.srcFrame[i], b = w.srcFrame[j]; return w.src[i] == w.src[j] && b >= a ? Mathf.Lerp(a, b, f - i) : (f - i < .5f ? a : b); }
    void Switch(FishSeg s, double t)
    {
        bool snap = top < 0 || Snapped || s.snap || slots[top].seg.place != s.place, same = !snap && slots[top].seg.clip != "" && slots[top].seg.clip == s.clip && (Mathf.Abs(slots[top].seg.Frame(slots[top].seg.t1) - s.from) < .6f || s.from == 0 && slots[top].seg.loop && slots[top].seg.Frame(slots[top].seg.t1) > slots[top].seg.to - .6f);   // 同一条接着放，或者循环片段转完一圈又从头放（等饭每圈换一个快慢）
        if (snap) { for (int i = 0; i < N; i++) Unplug(i); Snapped = true; top = 0; fade = 0; }
        else
        {
            int k = -1; for (int i = 0; i < N; i++) if (i != top && (k < 0 || slots[i].w < slots[k].w)) k = i;   // 用最轻的那一路
            float sum = 0; for (int i = 0; i < N; i++) { if (i == k) slots[i].w = 0; sum += slots[i].w; } for (int i = 0; i < N; i++) slots[i].w0 = sum > 0 ? slots[i].w / sum : 0; slots[k].w0 = 0;
            Unplug(k); faceFrom = slots[top].face; faceFromTime = faceTime; top = k; fade = same ? 0 : s.fade;
        }
        slots[top] = new Slot { seg = s, clip = -1 }; fadeFrom = s.snap ? t : Math.Max(s.t0, t - .05); if (Snapped) feet[0] = feet[1] = default;
    }
    FishFaceClip faceFrom; float faceTime, faceFromTime;
    void Unplug(int i) { mixer.DisconnectInput(i); if (slots[i].low) mixer.DisconnectInput(i + N); slots[i] = default; }
    void Plug(int input, int c) { ref var p = ref cache[c * N * 2 + input]; if (!p.IsValid()) { p = AnimationClipPlayable.Create(graph, book.clips[c].body); p.SetApplyFootIK(false); p.SetSpeed(0); } mixer.DisconnectInput(input); mixer.ConnectInput(input, p, 0); }
    int air;   // 正在淡出的那段里还没落地的脚（1 左、2 右）：先不钉，等它落完。下一段提前淡入时，新的一段说两脚着地，旧的那段脚还在往下落
    void Bodies(double t)
    {
        if (t < fadeFrom) { fadeFrom = t; fade = 0; }   // 时钟倒着走又没人告诉我们：当作已经淡完，别把权重算成 0（那样她会弹回绑定姿势）
        float w = fade <= 0 ? 1 : Mathf.SmoothStep(0, 1, (float)((t - fadeFrom) / fade)); Vector4 root = default; float acc = 0; Array.Clear(over, 0, over.Length); air = 0;
        for (int pass = 0; pass < 2; pass++) for (int i = 0; i < N; i++)
        {
            if (slots[i].seg == null || i == top != (pass == 1)) continue; ref var s = ref slots[i]; s.w = i == top ? w : s.w0 * (1 - w);
            if (s.w <= .0005f && i != top) { Unplug(i); continue; }
            int c = Index(s.seg, i != top, t, out float f, out var clip, out var walk); float src = walk != null ? Src(walk, f) : f;
            if (c != s.clip) { Plug(i, c); s.clip = c; s.face = faces[c]; }
            float mix = low != "" && s.seg.action == "eat.bite" ? s.seg.Mix(t) : 0; if (mix > 0) { int d = index[low]; if (!s.low) { Plug(i + N, d); s.low = true; } cache[d * N * 2 + i + N].SetTime(Mathf.Min(src / 30, clip.body.length)); mixer.SetInputWeight(i + N, s.w * mix); } else if (s.low) { mixer.DisconnectInput(i + N); s.low = false; }
            cache[c * N * 2 + i].SetTime(Mathf.Min(src / 30, clip.body.length)); mixer.SetInputWeight(i, s.w * (1 - mix)); s.root = walk != null ? walk.Root(f) : s.seg.pinned ? s.seg.pin : clip.Root(f); if (walk != null && walk.over.Length > 0) { float turn = s.seg.Look(f); for (int n = 0; n < over.Length; n++) over[n] += s.w * walk.Over(f, n) * (n is 0 or 1 or 5 ? turn : 1); } s.gait = walk != null && s.seg.gait != "" ? walk.Gait(f, out s.beat) : 0;
            float k = acc + s.w <= 0 ? 1 : s.w / (acc + s.w); acc += s.w; if (acc == s.w) root = s.root; else { float yaw = Mathf.LerpAngle(root.w, s.root.w, k); root = Vector4.Lerp(root, s.root, k); root.w = yaw; }
            if (i != top && s.w > .3f && clip.feet.Length > 0) air |= 3 & ~clip.Feet(src);
            if (i == top) { Frame = src; Clip = clip; faceTime = props.ChewFace(s.seg, src, t) / 30; }
        }
        outer.SetLocalPositionAndRotation(root, Quaternion.Euler(0, root.w, 0)); graph.Evaluate(0); for (int i = 0; i < N; i++) if (slots[i].gait > 0) Gait(slots[i]);
        var top_ = slots[top].face; her.face.clip = top_; her.face.clipTime = faceTime; if (top_ != null) { top_.from = w < 1 ? faceFrom : null; top_.fromTime = faceFromTime; top_.mix = w; }
        if (w >= 1 && slots[top].gait > 0 && top_ != null) { var g = faces[index[Gaited(slots[top].seg).id]]; g.from = top_; g.fromTime = faceTime; g.mix = slots[top].gait * Mathf.Clamp01((float)Math.Min(t - fadeFrom - fade, slots[top].seg.t1 - t) / .3f); her.face.clip = g; }   // 困着、饱着走的表情整圈不变，按叠的成数从走路自己的表情淡过去。两段交叉淡化那几帧让给上面那句，所以头尾各留 0.3 秒
        // 走位表的叠加：每帧从片段刚写好的值开始，不累积。角色根朝 −Z，她的正前方是 +Z，所以点头、抬尾要反号
        if (over[0] != 0 || over[1] != 0) { Pre(spine, hipsBind, -over[1] * .15f, -over[0] * .15f); Pre(chest, spineBind, -over[1] * .30f, -over[0] * .30f); Pre(head, neckBind, -over[1] * .55f, -over[0] * .55f); } if (over[2] != 0) spine.t.position += outer.up * over[2]; if (over[3] != 0 || over[4] != 0) Pre(tail1, hipsBind, -over[3], -over[4]);
    }

    // ---------------- 两种走路（E1） ----------------
    FishClip Gaited(FishSeg s) => book.Clip(book.Action(s.gait).clips[0]);
    /// <summary>困着走、饱着走：差表（FishClip.Gait）右乘在这一路走路上，每一路按自己占的份量叠，淡出的那段也接着叠，不然手会跳。不多混片段。
    /// 饱着走进出那半秒两只上臂再往外绕最多 8°，袖口才不切围裙（Blender 里左 +8 右 −8；导入时翻了 X 轴，绕 Z 就反号）。</summary>
    void Gait(in Slot s)
    {
        Lay(Gaited(s.seg), s.beat, s.gait * s.w); float a = s.seg.gait == "walk.full" ? 32 * s.gait * (1 - s.gait) * s.w : 0; if (a <= 0) return;
        arm[0].localRotation = Quaternion.Euler(0, 0, -a) * arm[0].localRotation; arm[1].localRotation = Quaternion.Euler(0, 0, a) * arm[1].localRotation;
    }

    // ---------------- 尾巴层（L-07） ----------------
    readonly Dictionary<FishClip, Transform[]> tails = new(); readonly FishClip perk; float tuck;   // tuck：卷尾覆盖现在占多少（0–1），慢扫跟着收
    /// <summary>尾巴片段不进混合器：片段写完骨头以后、程序层的慢扫和拍尾之前，改 mask 里那几根尾骨（A3 的套法）。
    /// 覆盖（卷尾）跟着那一段走：FishSeg.tail 是动作名，从 t0 起放，停留段停 hold 秒，两头各 6 帧淡进淡出。
    /// 增量（翘尾）取每帧相对首帧的变化右乘在当时的尾巴上：被点（FlickAt）、片段里 Face Surprise（G-17 惊醒）那一刻起放 1 秒；睡着、盖着毯子、卷着尾巴时不翘，被点那一刻在走路也不翘。</summary>
    void Tails(FishBrain brain, double t)
    {
        tuck = 0; var s = slots[top].seg;
        if (s.tail != "" && book.Has(s.tail)) { var c = book.Clip(book.Action(s.tail).clips[0]); float f = Held(c, (float)(t - s.t0), s.hold); if (f >= 0 && f <= c.last) { float w = c.blend == "override" ? Mathf.SmoothStep(0, 1, f / 6) * Mathf.SmoothStep(0, 1, (c.last - f) / 6) : 1; Lay(c, f, w); if (c.blend == "override") tuck = w; } }
        if (perk == null || tuck > .01f || brain.Asleep || Clip.cover.Length > 0) return;   // 盖着毯子的片段（躺下、睡着、醒来）不翘
        float x = (float)(t - brain.FlickAt); if (x < 0) x = 99; else if (brain.FlickAt != perkAt) { perkAt = brain.FlickAt; perkWalk = s.walk != "" || brain.Tripping || s.kind == "doze" || s.action is "idle.hugtail" or "cook.sleep"; }   // 被点那一刻在走路：这一下不翘，只弹耳鳍（尾巴贴着后发和裙子摆，翘上去碰得多）；坐着睡、靠着睡、缩着犯困（尾巴绕在身后）、离开坐垫去拍灯看本子也一样。站着被点、翘到一半开始走的照样翘完，不跳
        if (perkWalk) x = 99; x = Mathf.Min(x, Since("Face", "Surprise", t)); if (x * 30 <= perk.last) Lay(perk, x * 30, 1);
    }
    double perkAt = -1e9; bool perkWalk;
    /// <summary>尾巴层放了 x 秒是片段第几帧：过了停留段起点就停住 hold 秒，再从续放那一帧接着往后。</summary>
    static float Held(FishClip c, float x, float hold) { float f = x * 30; if (c.hold.Length == 2 && f > c.hold[0]) f = f < c.hold[0] + hold * 30 ? c.hold[0] : f - hold * 30 + c.hold[1] - c.hold[0]; return f; }
    void Lay(FishClip c, float f, float w)
    {
        if (w <= 0 || !tails.TryGetValue(c, out var bones)) return; int m = bones.Length, a = Mathf.Clamp((int)f, 0, c.last), b = Mathf.Min(a + 1, c.last); float u = Mathf.Clamp01(f - a); var d = c.tail;
        for (int k = 0; k < m; k++)
        {
            var bone = bones[k]; if (!bone) continue; int i = (a * m + k) * 4, j = (b * m + k) * 4; var q = Quaternion.Slerp(new Quaternion(d[i], d[i + 1], d[i + 2], d[i + 3]), new Quaternion(d[j], d[j + 1], d[j + 2], d[j + 3]), u);
            if (c.blend == "override") bone.localRotation = Quaternion.Slerp(bone.localRotation, q, w);
            else if (c.blend == "walk") { bone.localRotation *= Quaternion.Slerp(Quaternion.identity, q, w); int g = (a * m + k) * 3, h = (b * m + k) * 3; var e = c.shift; bone.localPosition += Vector3.Lerp(new Vector3(e[g], e[g + 1], e[g + 2]), new Vector3(e[h], e[h + 1], e[h + 2]), u) * w; }
            else bone.localRotation *= Quaternion.Slerp(Quaternion.identity, Quaternion.Inverse(new Quaternion(d[k * 4], d[k * 4 + 1], d[k * 4 + 2], d[k * 4 + 3])) * q, w);
        }
    }
    /// <summary>这一段里事件 name（target 为空不看目标）过去了几秒；还没到、不在这段里是 99。走位不看（帧号是走位表的）。</summary>
    float Since(string name, string target, double t)
    {
        var s = slots[top].seg; float best = 99; if (s.walk != "") return best;
        foreach (var e in Clip.events) if (e.name == name && (target == null || e.target == target) && e.frame >= s.from && e.frame <= s.to) { float x = (float)(t - s.t0) - (e.frame - s.from) / 30 / s.speed; if (x >= 0 && x < best) best = x; }
        return best;
    }
    /// <summary>收工那两条（D-36 work.exit、D-38 work.finish）小屏几时变暗：双手离开键盘（Release Keyboard 事件）后 4 帧。D-36 是 F24 + 4 = 原来写死的 F28，D-38 是 F62 + 4 = F66。</summary>
    float Dark() { foreach (var e in Clip.events) if (e.name == "Release" && e.target == "Keyboard") return e.frame + 4; return 28; }

    // ---------------- 程序层 ----------------
    readonly float[] over = new float[FishWalk.OverN]; float reading;
    float breath, sway, sleepy, blinkAt = 2, blinkTop = 1, clock, finAt = 9, finSide = 1; int blinkMore; uint rng = 362436069; Quaternion f1 = Quaternion.identity, f2 = Quaternion.identity; readonly Transform look;
    float Rnd() { rng ^= rng << 13; rng ^= rng >> 17; rng ^= rng << 5; return (rng & 0xFFFFFF) / 16777216f; }
    static float Pulse(float x, float a, float b, float c) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0, a, x)) * (1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a + b, a + b + c, x)));
    /// <summary>离拍尾触地还有多久（负数 = 还没拍）。片段里的 TailPat 事件写在触地那一帧，所以提前 0.6 秒就能开始蓄力。</summary>
    float PatTime(FishBrain brain, double t)
    {
        var s = slots[top].seg; if (Snapped) patHit = -1e9; if (s.walk == "") foreach (var e in Clip.events) if (e.name == "TailPat" && e.frame >= s.from && e.frame <= s.to) { float x = (float)(t - s.t0) - (e.frame - s.from) / 30 / s.speed; if (x > -.7f && x < 1.4f) patHit = t - x; }
        if (s.beats != "" && s.Beat(t, out float bx, out _) == 'p') return bx - .7f; float a = (float)(t - patHit), b = (float)(t - brain.PatAt); return Mathf.Abs(a) < 1.4f ? a : Mathf.Abs(b) <= 1.4f ? b : 99;
    }
    double patHit = -1e9;   // 片段里这一下拍尾几时触地：拍到一半换了段（K-31 演完就起身走开）也接着拍完，尾巴不弹回去
    void Layers(FishBrain brain, double t, float dt)
    {
        clock += dt; sleepy = Mathf.Lerp(sleepy, brain.Sleepy(t), Snapped ? 1 : 1 - Mathf.Exp(-dt)); bool curl = Clip.id.StartsWith("G-22", StringComparison.Ordinal) || brain.Asleep; var face = slots[top].face; string kind = slots[top].seg.kind;
        // SleepBreath 是片段给的睡眠呼吸（0 呼到底、1 吸到顶）。片段里有这条曲线就算睡着，坐着打瞌睡的也是；分进、圈、出三段的只在圈里（stay）算。睡着又没有这条曲线的（抖耳、弹尾）按呼到底算，正好接上睡觉循环的首尾
        var st = Clip.stay; bool nap = face != null && face.curves.ContainsKey("SleepBreath") && (st.Length < 2 || Frame >= st[0] && Frame <= st[1]), hush = curl || nap; if (hush) held = To(held, nap ? face.Curve("SleepBreath", faceTime) : 0);   // 慢慢跟：坐着睡被叫醒时帧直接跳到圈尾，胸口不弹一下
        float To(float x, float want) => Snapped ? want : Mathf.MoveTowards(x, want, dt * 2); calm = To(calm, hush ? 1 : 0); float z = Mathf.SmoothStep(0, 1, calm);   // 醒、睡之间用半秒换过去，呼吸、重心、尾巴都不跳
        // 呼吸：清醒 4.2 秒一次，困了慢而深；睡着跟片段给的节奏
        breath += dt / Mathf.Lerp(4.2f, 5.6f, Mathf.InverseLerp(.3f, .8f, sleepy)); breath -= Mathf.Floor(breath); float In(float p) => p < .45f ? Mathf.SmoothStep(0, 1, p / .45f) : 1 - Mathf.SmoothStep(0, 1, (p - .45f) / .55f);
        float b = Mathf.Lerp(In(breath), held, z), late = Mathf.Lerp(In(Mathf.Repeat(breath - .07f, 1)), held, z), amp = Mathf.Lerp(Mathf.Lerp(1.5f, 1.95f, Mathf.InverseLerp(.3f, .8f, sleepy)), 2.4f, z);
        Add(chest, -amp * (b - .4f), 0, 0); Add(head, amp * .62f * (late - .4f), 0, 0); Add(shoulderL, 0, 0, -.9f * b); Add(shoulderR, 0, 0, .9f * b);
        lean = To(lean, hush ? 0 : kind is "base" or "chew" or "wait" or "standby" or "read" or "chin" ? 1 : .3f); if (lean > 0) { float n = Mathf.PerlinNoise(clock * .13f, 3.1f) - .5f, m = Mathf.PerlinNoise(7.7f, clock * .17f) - .5f, k = lean; Add(chest, 0, 1.4f * m * k, 1.8f * n * k); Add(head, 0, -.8f * m * k, -1.1f * n * k); }   // 重心微摆
        if (slots[top].seg.beats != "" && slots[top].seg.Beat(t, out float sx, out float sl) == 's') { float e = Mathf.SmoothStep(0, 1, sx / .5f) * Mathf.SmoothStep(0, 1, (sl - sx) / .6f), q0 = Mathf.Sin(sx * Mathf.PI * 2 * .72f), q1 = Mathf.Sin((sx - .16f) * Mathf.PI * 2 * .72f); Add(spine, 0, 0, 2.6f * e * q0); Add(chest, 0, 1.6f * e * q0, 2.2f * e * q0); Add(head, 0, 0, 4.2f * e * q1); }   // 吃得高兴，左右晃晃，头比身子慢半拍
        if (slots[top].seg.beats != "" && slots[top].seg.Beat(t, out float cx, out float cl) == 'c') Add(head, 1.5f * Mathf.SmoothStep(0, 1, cx / .3f) * Mathf.SmoothStep(0, 1, (cl - .8f - cx) / .4f) * Mathf.Sin(cx * Mathf.PI * 2 * 2), 0, 0);   // 嚼：手挡着嘴，所以头跟着一点一点（一秒两下，和嘴同一个节奏）
        // 在看回答：两手搁在键盘上不动，身子往小屏凑过去，隔十来秒自己点两下头。和「打字」「等回答」一眼分得开
        reading = Snapped ? slots[top].seg.kind == "read" ? 1 : 0 : Mathf.MoveTowards(reading, slots[top].seg.kind == "read" ? 1 : 0, dt * 1.6f); if (reading > 0)
        {
            float e = Mathf.SmoothStep(0, 1, reading), y = Mathf.Repeat(clock, 13.7f), nod = y < 1.1f ? Mathf.Sin(y / 1.1f * Mathf.PI * 2) * Mathf.Sin(y / 1.1f * Mathf.PI) : 0; Vector3 l = hand[0].position, r = hand[1].position; Quaternion lq = hand[0].rotation, rq = hand[1].rotation;
            Add(spine, -9 * e, 0, 0); Add(chest, -9 * e, 0, 0); Add(head, (18 - 5 * Mathf.Max(0, nod)) * e, 0, 5 * e);   // 负 = 往前弯（角色根朝 −Z）；头抬回来一些，还看得见脸
            Reach(0, l, lq); Reach(1, r, rq);
        }
        // 尾巴：慢扫（尾根不动，往尾尖一节比一节晚）+ 拍尾
        sway += dt * .19f; float q = sway * Mathf.PI * 2, tw = (swing = To(swing, hush ? .15f : kind == "walk" ? .4f : 1)) * (1 - .8f * tuck); Add(tail2, 0, 1.6f * tw * Mathf.Sin(q), 0); Add(tail3, 0, 2.4f * tw * Mathf.Sin(q - .7f), 0); Add(tail4, 0, 3 * tw * Mathf.Sin(q - 1.3f), 0); Add(flukeL, 0, 1.5f * tw * Mathf.Sin(q - 1.9f), 0); Add(flukeR, 0, 1.5f * tw * Mathf.Sin(q - 1.9f), 0);   // 卷着尾巴（委屈）慢扫收到两成，几乎不动
        float wind = 0, down = 0, fan = 0, hit = 0, p0 = PatTime(brain, t); if (p0 < 2) { FishTailPat.Beat(p0, out wind, out down, out fan, out hit); FishTailPat.Beat(p0 - .62f, out float w2, out float d2, out float fa2, out float h2); wind += .7f * w2; down += .7f * d2; fan += .7f * fa2; hit = Mathf.Max(hit, h2 * .8f); }
        if (wind + down + fan > 0) { Add(tail2, -.77f * wind + 1.25f * down, 3.8f * (wind + down), 0); Add(tail3, -3.3f * wind + 4.75f * down, 0, 0); Add(tail4, -15.2f * fan + 6.8f * down, 2.5f * fan, 0); float a = 5.6f * fan - 2.92f * down, e = 9 * fan + 3.7f * down; Add(flukeL, 0, 0, a); Add(flukeR, 0, 0, -a); Add(tipL, 0, 0, e); Add(tipR, 0, 0, -e); }
        her.tailContact = hit; her.tailSurfaceY = outer.parent.position.y;
        // 耳鳍：困了往下垂，隔一阵单侧抖一下（坐着睡着也抖，躺着睡的有 G-22 那条）；被点到、片段里 EarUp 事件那一帧（K-31 F9 饭好了竖耳）两侧一弹
        if (clock > finAt + .3f && !curl) { finAt = clock + 10 + 20 * Rnd(); finSide = Rnd() < .5f ? 1 : -1; } float fl = Pulse(clock - finAt, .07f, .02f, .2f) * 11, both = Mathf.Max(Pulse((float)(t - brain.FlickAt), .07f, .04f, .25f), Pulse(Since("EarUp", null, t), .07f, .04f, .25f)) * 14 + (p0 < 2 ? 5 * Mathf.Max(0, down) : 0), droop = -7 * Mathf.InverseLerp(.35f, .9f, sleepy);
        Add(finL, 0, 0, droop + both + (finSide > 0 ? fl : 0)); Add(finR, 0, 0, -(droop + both + (finSide < 0 ? fl : 0))); Add(sprout, 4 * Mathf.InverseLerp(.35f, .9f, sleepy) - both * .4f, 0, 0);
        Eyes(brain, t, dt, hush);
    }
    float calm, held, lean = 1, swing = 1;   // 睡得多沉（0 醒、1 睡）、睡眠呼吸现在的高低、重心微摆和尾巴慢扫各占多少
    /// <summary>看哪里：瞄你 > 片段自己的视线 > 片段事件 LookAt > 这一段该看的东西；头比眼晚约 0.24 秒跟上（取视线角的 42%），片段自己演头部时（HeadLook = 0）不跟。</summary>
    void Eyes(FishBrain brain, double t, float dt, bool curl)
    {
        var g = her.gaze; var s = slots[top].seg; bool you = t >= brain.GlanceFrom && t < brain.GlanceTo && !curl && !Clip.wink; string want = "";
        if (!you && !Clip.gaze) { foreach (var e in Clip.events) if (e.name == "LookAt" && (e.frame >= s.from || s.note == "cut") && e.frame <= Frame && (s.turns < 2 || Frame >= s.ringB || e.frame < s.ringB - 8)) want = e.target; if (want == "") { var a = book.Action(s.action); if (a != null) want = a.look; } }   // 片段没打 LookAt：看动作表里写的（G-25 站着看液晶屏）。还要转圈时，圈尾那几帧的「看回正面」等真出圈再认（G-36 扇风写在圈尾前 3 帧，不然每圈眼睛抽一下）
        if (!you) { if (s.kind == "hold" || brain.AwayGlance && s.kind == "type") want = "Monitor_Dir"; else if (s.kind is "type" or "read") want = "Laptop_Look"; else if (s.kind == "base") { int n = (int)(clock / 9.5f); n = (n * 7 + n / 3) % 5; want = n switch { 0 or 2 => "ScreenRight", 3 => "ScreenLeft", _ => "Idle" }; } else if (s.action == "work.think") want = "Head_FX"; else if (s.kind == "chew") want = s.Beat(t, out _, out _) switch { 'l' => "LCD", 'y' => "Viewer_Eye", 'r' => "Bowl", _ => "Idle" }; }
        if (want == "Viewer_Eye") you = true; Vector3 at = default; bool has = !you && !curl && props.Find(want, outer, out at); bool authored = Clip.gaze && !you && s.kind != "chew";
        g.source = you ? FishGaze.Source.Camera : has && !authored ? FishGaze.Source.Target : FishGaze.Source.Performance; if (s.kind == "read" && has) { float x = Mathf.Repeat(clock * .42f, 1), row = Mathf.Floor(Mathf.Repeat(clock * .42f, 7)), go = x < .84f ? x / .84f : 1 - Mathf.SmoothStep(0, 1, (x - .84f) / .16f); at += outer.right * Mathf.Lerp(-.15f, .08f, go) + outer.up * Mathf.Lerp(.06f, -.06f, row / 6); } if (has) look.position = at;   // 一行行地扫：从左到右，再快快地回到下一行开头（她的右手边是 +right，从她看屏幕左边是 −right）
        if (over[5] != 0 || s.walk != "" && book.Walk(s.walk).over.Length > 0 && !book.Walk(s.walk).kitchen && !you) { g.source = FishGaze.Source.Manual; g.horizontal = over[5] * .01f; g.vertical = her.face.HasClipGaze ? her.face.ClipGaze.y : 0; g.convergence = 0; }   // 走位表里的眼睛（正 = 她的左边），领先头几帧。厨房的走位表没有这一列，眼睛照旧自己慢慢扫
        float hl = 1; var f = slots[top].face; if (f != null && f.curves.ContainsKey("HeadLook")) hl = f.Curve("HeadLook", faceTime); else if (s.kind is "walk" or "move") hl = 0; if (s.kind == "chew") hl = .8f; if (s.kind == "read") hl = .3f; if (you && s.kind is "wait" or "serve" or "cook") hl = Mathf.Max(hl, .7f);
        Quaternion aim = Quaternion.identity; bool turn = (you || has && !authored) && hl > 0;
        if (turn) { Vector3 to = you ? (viewer && !viewer.orthographic ? viewer.transform.position - g.Position : viewer ? -viewer.transform.forward : outer.forward) : at - g.Position, fw = her.profile.CrownForward; var r = Quaternion.Inverse(outer.rotation); var full = Quaternion.FromToRotation(r * fw, r * to.normalized); full.ToAngleAxis(out float ang, out var ax); if (ang > 180) ang -= 360; aim = Quaternion.AngleAxis(Mathf.Clamp(ang * .42f, -24, 24) * hl, ax); }
        float k = Snapped ? 1 : 1 - Mathf.Exp(-dt * 8.5f); f1 = Quaternion.Slerp(f1, aim, k); f2 = Quaternion.Slerp(f2, f1, k); if (f2 != Quaternion.identity) { var w = outer.rotation * f2 * Quaternion.Inverse(outer.rotation); chest.t.rotation = Quaternion.Slerp(Quaternion.identity, w, .22f) * chest.t.rotation; head.t.rotation = Quaternion.Slerp(Quaternion.identity, w, .8f) * head.t.rotation; }
        Blink(dt, curl);
    }
    /// <summary>眨眼：2.5–7 秒一次，单眨 70%、连眨两下 20%、半眨 10%；困了合得久、睁得慢，眼皮常压着一点。片段自己闭着眼时不叠。</summary>
    void Blink(float dt, bool curl)
    {
        float slow = Mathf.Lerp(1, 2.2f, Mathf.InverseLerp(.35f, .85f, sleepy)), x = clock - blinkAt, v = x < 0 ? 0 : Pulse(x, .07f * slow, .025f * slow, .13f * slow) * blinkTop;
        if (slots[top].seg.action == "eat.happy" && Frame is >= 56 and <= 72) { blinkAt = clock + .3f; blinkMore = 0; v = 0; }   // 吃高兴了（K-44）刚从眯眼睁开：别马上又眨一下
        else if (x > .3f * slow) { float r = Rnd(); if (blinkMore > 0) { blinkMore--; blinkAt = clock + .06f; } else { blinkAt = clock + (2.5f + 4.5f * Rnd()) * Mathf.Lerp(1, .8f, sleepy); blinkTop = r < .1f ? .55f : 1; blinkMore = r > .8f ? 1 : 0; } }
        float lid = .30f * Mathf.InverseLerp(.35f, .85f, sleepy); her.face.blink = curl || Clip.wink ? 0 : Mathf.Max(v, lid);
    }

    // ---------------- 脚底锁定 ----------------
    /// <summary>测试用：一共多迈了几小步。</summary>
    public int Steps { get; private set; }
    struct Foot { public bool on; public Vector3 p, off, off0; public Quaternion q; public float turn, turn0, step, rel; } readonly Foot[] feet = new Foot[2]; const float StepSec = .18f;   // p、q：上一帧鞋最后摆在哪（房间局部）。rel：离地以后差值还剩几成没放完（1 → 0，0.2 秒）
    float Yaw(Quaternion q, int k) { var f = q * footBack[k]; return Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg; }
    /// <summary>脚着地的那几帧，鞋底踩着地的那一点不许动：每帧挑鞋底最低的一点，让它留在上一帧的地方（脚跟落地、脚掌滚动、脚尖离地都对），朝向也不拧；根位移和片段对不上的几毫米由整条腿吃掉，离地以后把差值化掉。
    /// 差得太多（走路 15 毫米、站着 5 毫米，或者拧了 24°）就抬脚迈一小步跟上，不在地上搓。走位表自带的脚补偿先加上，这里只管剩下的。</summary>
    void Feet(float dt)
    {
        var s = slots[top].seg; bool walk = s.walk != "", moving = walk || Clip.root.Length > 4; if (!FootLock) return; int mask = moving ? Clip.Feet(Frame) & ~air : 0, n = book.sole.Length / 2; var room = outer.parent; var inv = Quaternion.Inverse(room.rotation);
        for (int k = 0; k < 2; k++)
        {
            ref var f = ref feet[k]; Vector3 p = room.InverseTransformPoint(foot[k].position); var q = inv * foot[k].rotation; float lift = 0; bool down = (mask & (1 << k)) != 0, had = f.p != default; int o = k == 0 ? 9 : 6; p.x += over[o]; p.z += over[o + 1]; q = Quaternion.Euler(0, over[o + 2], 0) * q;
            if (f.step > 0)                                                        // 正在迈这一小步：从旧落点抬起来，落到片段现在的位置
            {
                f.step = Mathf.Max(0, f.step - dt / StepSec); float u = Mathf.SmoothStep(0, 1, f.step); f.off = f.off0 * u; f.turn = f.turn0 * u; lift = Mathf.Sin(f.step * Mathf.PI) * .022f; f.on = false; if (f.step <= 0) { f.on = down; f.off = default; f.turn = 0; }
            }
            else if (down && f.on && had)
            {
                f.turn = Mathf.DeltaAngle(Yaw(q, k), Yaw(f.q, k)); var r = Quaternion.Euler(0, f.turn, 0) * q; Vector3 c = default; float low = 9; for (int i = 0; i < n; i++) { var x = book.sole[k * n + i]; float h = Mathf.Max(p.y + (r * x).y, f.p.y + (f.q * x).y); if (h < low) { low = h; c = x; } }   // 这一帧和上一帧都贴着地的那一点
                f.off = f.p + f.q * c - p - r * c; f.off.y = 0; float far = Mathf.Max(f.off.magnitude / (walk ? .093f : .031f), Mathf.Abs(f.turn) / (walk ? 40 : 24)); if (s.kind == "wait" && s.loop) far *= .4f;   // 靠着锅打盹：身子晃一下脚也不挪，钉得牢一点
                if (far > 1 && (feet[1 - k].step <= .45f || far > 2.4f)) { f.step = 1; f.rel = 0; f.off0 = f.off; f.turn0 = f.turn; f.on = false; Steps++; }
            }
            else { if (f.on && !down) { f.rel = 1; f.off0 = f.off; f.turn0 = f.turn; } f.on = down; f.rel = Mathf.Max(0, f.rel - dt / .2f); float u = Mathf.SmoothStep(0, 1, f.rel); f.off = f.off0 * u; f.turn = f.turn0 * u; }   // 离地：差值两头平着放完，不一帧放掉四成
            q = Quaternion.Euler(0, f.turn, 0) * q; p += f.off; p.y += lift; f.p = p; f.q = q; if (f.off == default && f.turn == 0 && lift == 0 && over[o] == 0 && over[o + 1] == 0 && over[o + 2] == 0) continue; Bend(thigh[k], shin[k], foot[k], room.TransformPoint(p)); foot[k].rotation = room.rotation * q;
        }
    }
    void Reach(int k, Vector3 at, Quaternion q) { Bend(arm[k], fore[k], hand[k], at); hand[k].rotation = q; }
    /// <summary>让 c（脚踝、手腕）到 target：整条腿、整条胳膊对准过去，长短差靠等比伸缩（86%–112%）。不弯膝盖：她站着时腿是直的，直腿差 1 毫米膝盖就要弯十几度，看着会抽一下；伸缩藏在裙子里，鞋是准的。超出范围的部分才弯膝。</summary>
    void Bend(Transform a, Transform b, Transform c, Vector3 target)
    {
        Vector3 A = a.position; var keep = c.rotation; float has = (c.position - A).magnitude, want = (target - A).magnitude; if (has < 1e-4f) return;
        float s = Mathf.Clamp(want / has, .86f, 1.12f); b.localPosition *= s; c.localPosition *= s;
        if (want / has < .86f) { Vector3 B = b.position, C = c.position; float la = (B - A).magnitude, lb = (C - B).magnitude, d = Mathf.Clamp(want, Mathf.Abs(la - lb) + 1e-4f, la + lb - 1e-4f), now = Vector3.Angle(A - B, C - B), to = Mathf.Acos(Mathf.Clamp((la * la + lb * lb - d * d) / (2 * la * lb), -1, 1)) * Mathf.Rad2Deg; var ax = Vector3.Cross(A - B, C - B); if (ax.sqrMagnitude < 1e-9f) ax = outer.right; b.rotation = Quaternion.AngleAxis(to - now, ax.normalized) * b.rotation; }
        a.rotation = Quaternion.FromToRotation(c.position - A, target - A) * a.rotation; c.rotation = keep;
    }

    // ---------------- 每帧 ----------------
    Camera viewer; static readonly Unity.Profiling.ProfilerMarker HerMark = new("Fish.Her");
    /// <summary>brain 已经推进到 t。view：她所在房间的相机（视线、侧脸修形用）。返回她这一帧在不在画面里。</summary>
    public bool Tick(FishBrain brain, double t, float dt, Camera view, bool force = false)
    {
        var s = brain.Cur; viewer = view; Snapped = force; if (s == null) return false; if (brain.Shifted != shifted) { double d = brain.Shifted - shifted; shifted = brain.Shifted; fadeFrom += d; patHit += d; props.Shift(d); }   // 有人调了时钟：自己记的时刻跟着挪
        if (s.place == FishPlace.Gap) { if (top >= 0) { for (int i = 0; i < N; i++) Unplug(i); top = -1; } props.Tick(brain, t, dt, null, 0, false); ScreenOn = 0; return false; }
        if (top < 0 || slots[top].seg.serial != s.serial)
        {
            if (top >= 0 && s.serial != slots[top].seg.serial + 1) Snapped = true;   // 中间有几段没演到（卡住了、页面关了不到一分钟）：不从旧姿势淡过来，盖子、碗、丝带按整条时间线重新摆
            if (top >= 0) props.Finish(slots[top].seg); Switch(s, t); if (Snapped) props.Seek(brain, t);
        }
        var room = s.place == FishPlace.Kitchen ? kitchen : desk; if (outer.parent != room) { outer.SetParent(room, false); look.SetParent(room, false); Layer(room.gameObject.layer); Snapped = true; }
        Bodies(t); Tails(brain, t); if (Overlay) Layers(brain, t, dt); Feet(dt); props.Tick(brain, t, dt, Clip, Frame, s.walk != "");
        float on = s.action.StartsWith("work.", StringComparison.Ordinal) && !(s.action == "work.enter" && Frame < 20) && !(s.action is "work.exit" or "work.finish" && Frame >= Dark()) ? 1 : 0; ScreenOn = Mathf.MoveTowards(ScreenOn, on, dt * 4);
        using (HerMark.Auto()) her.Tick(dt, view, Snapped); return true;
    }
    /// <summary>她在不在画面里（FishCharacter.Shown：物体一直激活，渲染器由 FishView 只在自己 Render 期间打开）。</summary>
    public void Show(bool on) { if (her.Shown != on) her.Shown = on; }
    void Layer(int layer) { foreach (var x in outer.GetComponentsInChildren<Transform>(true)) x.gameObject.layer = layer; }
    /// <summary>测试用：脚底在房间里的位置。</summary>
    public Vector3 FootAt(int k) => outer.parent.InverseTransformPoint(foot[k].position);
}
