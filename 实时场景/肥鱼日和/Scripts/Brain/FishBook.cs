using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>片段里的一个事件（.face.json 的 events）。</summary>
[Serializable] public class FishEvent { public int frame; public string name = "", target = ""; public Vector3 at; }   // at：房间局部位置（事件里写了 positionMm 才有）

/// <summary>一个片段的数据：身体片段、表情 json、根位移、道具轨、脚的落地标记。由 FishCook 从 Data~/brain/actions.json 点名的片段生成。</summary>
[Serializable]
public class FishClip
{
    public string id; public AnimationClip body; public TextAsset face; public int last; public bool loop; public int[] safe = { 0 }; public FishEvent[] events = { };
    public int[] stay = { };                   // 分进、圈、出三段的片段（坐着打瞌睡）：圈是哪两帧之间（face.json 顶层的 stay）；空 = 不分段
    public int[] stayExit = { };               // 圈里哪几帧能提前走（face.json 的 stayExit，D-04）：放到最近的一帧，再另起一段从圈尾接
    public bool kitchen;                       // 在哪个房间
    public float[] root = { };                 // 房间局部、Unity 轴向：每帧 x, y, z, yaw（度）；只有一帧 = 原地
    public byte[] feet = { };                  // 每帧：1 左脚着地，2 右脚着地
    public bool gaze;                          // 表情轨里带视线通道（Look*）：视线听片段的
    public bool wink;                          // 两只眼各走各的（偷看）：不叠自动眨眼和困意压下来的眼皮，也不让「看你一眼」把头转走
    public FishTrack[] props = { };
    public float[] seat = { };                 // 坐垫每帧压到多扁（高度缩放；起身、落座才有）
    public float[] cover = { };                // 毯子每帧 1 + 形态键个数 个数：露哪一张（0 叠好的、1 盖着的），盖着那张的各个形态键（0–100，次序见 FishBook.coverKeys）
    // 尾巴层（face.json 顶层的 blend、mask、hold；L-07 两条）：不进混合器，由 FishActor.Tails 叠在当时的尾巴上
    public string blend = "";                  // "override" 用片段的值替换 mask 里这几根骨；"additive" 取每帧相对首帧的变化右乘上去；"walk" 见下；"" = 普通身体片段
    public string[] mask = { };                // 只动这几根骨
    public int[] hold = { };                   // [停在哪帧, 从哪帧续放]：两帧之间是停留段，程序可以停在前一帧任意久
    public float[] tail = { };                 // 每帧 mask.Length × 4 个数：这几根骨的 localRotation（x, y, z, w），同号连续
    // 两种走路（walk.sleepy、walk.full，第三批 E1）：blend = "walk"，mask、tail 同上，只是存的是「比平常走多转多少」，26 帧一圈。也不进混合器，由 FishActor 叠在走路上
    public float[] shift = { };                // 每帧 mask.Length × 3 个数：这几根骨比平常走多挪多少（骨头局部）
    /// <summary>算那张表：每帧 = 平常走（a、pa）的局部旋转求逆 × 这一条（b、pb）的，右乘到当时的骨头上。每帧 names.Length 个，只留有差的骨。FishCook 烘的时候调，离线测试拿 fbx 里的数也调它。</summary>
    public void Gait(string[] names, Quaternion[] a, Vector3[] pa, Quaternion[] b, Vector3[] pb)
    {
        int n = names.Length; var keep = new List<int>(); for (int k = 0; k < n; k++) for (int i = k; i < a.Length; i += n) if (Quaternion.Angle(a[i], b[i]) > .5f || (pb[i] - pa[i]).magnitude > .001f) { keep.Add(k); break; }   // 0.5°、0.16 毫米：真有差的最小 1.2°，导入压缩的零头不算
        int m = keep.Count; blend = "walk"; mask = new string[m]; tail = new float[(last + 1) * m * 4]; shift = new float[(last + 1) * m * 3];
        for (int f = 0; f <= last; f++) for (int k = 0; k < m; k++)
        {
            int i = f * n + keep[k], o = (f * m + k) * 4, p = (f * m + k) * 3; mask[k] = names[keep[k]]; var q = Quaternion.Inverse(a[i]) * b[i]; float s = q.w < 0 ? -1 : 1; tail[o] = q.x * s; tail[o + 1] = q.y * s; tail[o + 2] = q.z * s; tail[o + 3] = q.w * s;   // 都不到 90°，w 取正就同号连续
            var d = pb[i] - pa[i]; shift[p] = d.x; shift[p + 1] = d.y; shift[p + 2] = d.z;
        }
    }
    public Vector4 Root(float f) => Lerp(root, f);
    public static Vector4 Lerp(float[] r, float f)
    {
        int n = r.Length / 4; if (n == 0) return default; f = Mathf.Clamp(f, 0, n - 1); int i = Mathf.Min((int)f, n - 1), j = Mathf.Min(i + 1, n - 1); float u = f - i;
        return new Vector4(Mathf.Lerp(r[i * 4], r[j * 4], u), Mathf.Lerp(r[i * 4 + 1], r[j * 4 + 1], u), Mathf.Lerp(r[i * 4 + 2], r[j * 4 + 2], u), Mathf.LerpAngle(r[i * 4 + 3], r[j * 4 + 3], u));
    }
    public int Feet(float f) => feet.Length == 0 ? 0 : feet[Mathf.Clamp((int)(f + .5f), 0, feet.Length - 1)];
}
/// <summary>一个道具节点的轨：prop = 场景里的道具名（电饭煲、米盒…），path = 相对道具根的路径（"" = 根）。data 每帧 10 个数：位置、四元数、缩放。world = 位置是房间局部的（整件搬动的道具）。</summary>
[Serializable] public class FishTrack { public string prop, path; public bool world; public float[] data; }
/// <summary>一段走位：每帧根位姿，加上这一帧取哪一条走路片段（src 是 Sources 里的第几个）的第几帧。</summary>
[Serializable] public class FishWalk { public string id; public bool kitchen; public int last; public int[] keep = { };   // keep：要演的帧段 [起, 止, 起, 止…]，画面外的剪掉
    public float[] over = { };   // 叠加：每帧 12 个数（Unity 轴向）：回头、点头、呼吸抬高、尾巴抬、尾巴摆、眼睛领先，右脚补 dx dz 转角，左脚补 dx dz 转角。每帧从片段原值开始叠，不累积。厨房的只有两只脚的补偿，前 6 个是 0
    public const int OverN = 12; public float Over(float f, int k) { int n = over.Length / OverN; if (n == 0) return 0; f = Mathf.Clamp(f, 0, n - 1); int i = (int)f, j = Mathf.Min(i + 1, n - 1); return Mathf.Lerp(over[i * OverN + k], over[j * OverN + k], f - i); }
    public float[] root; public byte[] src; public float[] srcFrame; public Vector4 Root(float f) => FishClip.Lerp(root, f);
    /// <summary>叠困着走、饱着走用（书桌的才有）：beat 每帧叠一圈里的第几帧，ease 叠几成。pause：半路停着不动的那一截 [起, 止]（W01 走到拱门前停一下），能换成演别的。</summary>
    public byte[] beat = { }; public float[] ease = { }; public int[] pause = { };
    /// <summary>算上面三样。起步 15 帧平滑加进来，停稳前 15 帧平滑退掉，转身不叠。相位在起步那一帧对一次（源帧 − 12），以后每帧加一，不跟源帧：踩便签本前后跟源帧会重一帧，头顶会折一下。</summary>
    public void Pace()
    {
        beat = new byte[last + 1]; ease = new float[last + 1]; for (int i = 0; i <= last; i++)
        {
            if (src[i] > 3) continue; int j = i; while (j < last && src[j + 1] < 4 && !(src[j] == 2 && src[j + 1] == 0)) j++;   // 一趟：起步、走、踩便签本、停步连着的；停步后面又起步就断开
            int e = j; bool stop = src[j] == 2; if (stop) while (e > i && srcFrame[e] == 15 && srcFrame[e - 1] == 15) e--; if (stop && e + 1 < j && j < last) pause = new[] { e + 1, j };   // 停步片段放完（F15）以后就站着
            for (int k = i; k <= e; k++) { ease[k] = Mathf.SmoothStep(0, 1, (k - i) / 15f) * (stop ? Mathf.SmoothStep(0, 1, (e - k) / 15f) : 1); beat[k] = (byte)((k > i ? beat[k - 1] + 1 : (int)srcFrame[k] + (src[k] == 0 ? 14 : 0)) % 26); }
            i = j;
        }
    }
    /// <summary>第 f 帧叠几成；at：叠差表的第几帧（0–26，26 = 0）。</summary>
    public float Gait(float f, out float at) { at = 0; if (ease.Length == 0) return 0; f = Mathf.Clamp(f, 0, last); int i = (int)f; at = beat[i] + f - i; return Mathf.Lerp(ease[i], ease[Mathf.Min(i + 1, last)], f - i); }
}
/// <summary>动作名 → 片段（换片段只改 actions.json，再跑一次 FishCook）。</summary>
[Serializable] public class FishAction { public string id; public string[] clips = { }; public int from = -1, to = -1; public float fade = .25f, speed = 1; public string anchor = ""; public string note = ""; public string look = ""; public int[] turns = { }; public bool still; }   // look：片段自己没打 LookAt 时看哪（FishProps.Find 的目标名）。turns：[最少, 最多]，分三段的片段（stay）这次圈里转几圈；不写 = 一圈。still：圈里身体不动（G-08），要走时直接跳到圈尾，按原速收

/// <summary>全部动作数据（Resources/FishBrain/FishBook.asset）。行为（FishBrain）只用里面的时长、安全帧、事件；演出（FishActor）用全部。</summary>
[PreferBinarySerialization]
public class FishBook : ScriptableObject
{
    public FishClip[] clips = { }; public FishWalk[] walks = { }; public FishAction[] actions = { };
    public Pose spoonOnBowl = Pose.identity;
    [Tooltip("饭山（Kitchen_Rice.json 的 levels）：每档 8 个数：饭量、位置偏移 xyz（碗局部、BU）、缩放 xyz、饭面高（BU）；从满到空")] public float[] rice = { };
    [Tooltip("吃完以后粘在碗里的几粒饭（碗局部）")] public Pose[] grains = { }; public Mesh grainMesh;
    [Tooltip("盖在身上的那张毯子（Blanket_Covered.fbx）：网格、形态键名的次序")] public Mesh coverMesh; public string[] coverKeys = { };
    [Tooltip("鞋底的点（脚骨局部）：左脚、右脚各一半，脚底锁定看哪一点踩着地")] public Vector3[] sole = { };
    [Tooltip("拱门洞口中心（书桌房间局部，layout_desk.json 的 arch：墙面 x = 0、centre_z、净高一半）：LookAt Arch_Look 看这里；换桌面重跑 FishCook 就跟着挪")] public Vector3 arch;
    /// <summary>走路片段的动作名，FishWalk.src 按这个次序。</summary>
    public static readonly string[] Sources = { "walk.start", "walk.loop", "walk.stop", "walk.pad", "walk.turnL", "walk.turnR" };
    /// <summary>叠在走路上的两种走法（动作名 = FishSeg.gait），烘的时候算差表。</summary>
    public static readonly string[] Gaits = { "walk.sleepy", "walk.full" };
    [Tooltip("运行时用 Shader.Find 取的着色器：在这里引用着，打包时不会漏")] public Shader[] shaders = { };
    /// <summary>碗里还剩 level（0–1）时饭山的位置偏移和缩放：两档之间线性插值。</summary>
    public void Rice(float level, out Vector3 offset, out Vector3 scale)
    {
        offset = Vector3.zero; scale = Vector3.one; int n = rice.Length / 8; if (n == 0) return; int i = 0; while (i < n - 2 && rice[(i + 1) * 8] > level) i++; int a = i * 8, b = Mathf.Min(i + 1, n - 1) * 8; float u = Mathf.InverseLerp(rice[a], rice[b], level);
        offset = Vector3.Lerp(new Vector3(rice[a + 1], rice[a + 2], rice[a + 3]), new Vector3(rice[b + 1], rice[b + 2], rice[b + 3]), u); scale = Vector3.Lerp(new Vector3(rice[a + 4], rice[a + 5], rice[a + 6]), new Vector3(rice[b + 4], rice[b + 5], rice[b + 6]), u);
    }
    Dictionary<string, FishClip> c; Dictionary<string, FishWalk> w; Dictionary<string, FishAction> a;
    void Index()
    {
        c = new(); w = new(); a = new(); foreach (var x in clips) c[x.id] = x; foreach (var x in walks) w[x.id] = x; foreach (var x in actions) a[x.id] = x;
    }
    public FishClip Clip(string id) { if (c == null) Index(); return c.TryGetValue(id, out var x) ? x : null; }
    public FishWalk Walk(string id) { if (c == null) Index(); return w.TryGetValue(id, out var x) ? x : null; }
    public FishAction Action(string id) { if (c == null) Index(); return a.TryGetValue(id, out var x) ? x : null; }
    public bool Has(string action) { var x = Action(action); return x != null && x.clips.Length > 0; }
    public void Reindex() => c = null;
    public static FishBook Load() => Resources.Load<FishBook>("FishBrain/FishBook");
}
