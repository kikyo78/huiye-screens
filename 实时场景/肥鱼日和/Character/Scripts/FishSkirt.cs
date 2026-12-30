using System;
using UnityEngine;

namespace DaFeiYu
{
    /// <summary>裙子的骨头和碰撞：从她现在的姿势（骨盆、两条腿、坐垫现在多高、便签纸立在哪）算出 16 条 × 3 节，写到 48 根骨上。FishCharacter.Tick 在弹簧后面调，那时脚已经锁好了。
    /// 预制体里 Uniform 还是原来的网格和 96 根骨；开着的时候才换成 FishUniform.asset（裙子换了权重，藏在裙子里的灯笼裤收瘦两成）和 144 根骨。关掉（on = false，大肥鱼.json 里 skirt）就原样换回去。</summary>
    [DisallowMultipleComponent]
    public sealed unsafe class FishSkirt : MonoBehaviour
    {
        public bool on = true;
        [Header("FishSkirtSetup.Bake 填")]
        public SkinnedMeshRenderer cloth; public Mesh plain, mesh; public Transform[] plainBones, bones, legs, press; public Bounds plainBox; public Transform hips; public TextAsset data;   // legs：左大腿、小腿、脚，右边三个；press（会按到裙子的）：左小臂、左手、右小臂、右手、胸
        const float MM = .006195f, FootLen = .0671706f, Tau = .05f, TauLie = .08f, TauOut = .1f; const int N = FishSkirtSolve.N;
        /// <summary>翻身躺下、翻回来那两段，新算的裙子会沉进坐垫、被切碎：平滑地淡回旧裙子的样子，过了再淡回来。不淡到底：再多就盖住手，G-24 还会露腿。帧号：开始淡、淡满、满到、淡完；most：最多几成。
        /// 盖着毯子的时候整个换回旧样子：毯子是照旧裙子摊开的样子做的，新裙子鼓一点，腰侧的小蝴蝶结会从毯子里戳出来。毯子落下时淡过去，掀开之前淡回来。</summary>
        static readonly (string clip, float a, float b, float c, float d, float most)[] Backs = { ("D-19_FallAsleep", 88, 103, 108, 116, .9f), ("G-24_WakeUp", 82, 90, 97, 105, .8f),
            ("D-19_FallAsleep", 144, 154, 900, 901, 1), ("G-22_Sleep", -2, -1, 900, 901, 1), ("G-22_EarTwitch", -2, -1, 900, 901, 1), ("G-22_TailFlick", -2, -1, 900, 901, 1), ("D-20_HalfWake", -2, -1, 900, 901, 1), ("G-24_WakeUp", -2, -1, 37, 47, 1) };
        public static float Back(string clip, float f) { float o = 0; foreach (var v in Backs) if (v.clip == clip) o = Mathf.Max(o, v.most * Mathf.SmoothStep(0, 1, (f - v.a) / (v.b - v.a)) * Mathf.SmoothStep(0, 1, (v.d - f) / (v.d - v.c))); return o; }
        [Serializable] public struct Old { public int from, to; public float w; public Vector3 p, x, y; } [HideInInspector] public Old[] olds;   // 旧裙子的样子：第 to 根新骨有 w 成跟着 plainBones[from]；p、x、y 是新骨站姿的原点和两根轴，在那根旧骨里看，乘过 w。FishSkirtSetup.Bake 填，按 from 排好
        FishSkirtSolve.State s; float[] map; float back; bool worn, fresh; Transform room, cushion, note;
        static float[] Floats(TextAsset t) { var b = t.bytes; var f = new float[b.Length / 4]; Buffer.BlockCopy(b, 0, f, 0, b.Length); return f; }
        /// <summary>第 j 条第 k 节的骨头在骨盆局部坐标里怎么摆：角度 a（朝下 = 0，往外为正）、上端 (r,z)。x 沿着这一节往下，y 朝外。</summary>
        public static (Vector3 p, Quaternion q) Pose(int j, float a, float r, float z)
        {
            float t = j * Mathf.PI / N, h = (a - 90) * Mathf.Deg2Rad / 2, si = Mathf.Sin(2 * t), co = Mathf.Cos(2 * t); var turn = new Quaternion(0, Mathf.Sin(t + Mathf.PI / 4), 0, -Mathf.Cos(t + Mathf.PI / 4));
            return (new Vector3(-r * si, z - FishSkirtSolve.Waist, r * co - FishSkirtSolve.AY) * MM, turn * new Quaternion(0, 0, Mathf.Sin(h), Mathf.Cos(h)));
        }
        void Wear(bool w)
        {
            worn = w; cloth.sharedMesh = w ? mesh : plain; var b = plainBones; if (w) { b = new Transform[plainBones.Length + bones.Length]; plainBones.CopyTo(b, 0); bones.CopyTo(b, plainBones.Length); }
            cloth.bones = b; var box = plainBox; if (w) box.Expand(.3f); cloth.localBounds = box; fresh = true; if (!w || map != null) return;
            var f = Floats(data); int n = FishSkirtSolve.Head; fixed (float* p = s.J) for (int i = 0; i < n; i++) p[i] = f[i]; map = f[n..];
        }
        Vector3 Loc(Vector3 w) { var v = hips.InverseTransformPoint(w) / MM; return new Vector3(-v.x, -v.z, v.y + FishSkirtSolve.Waist); }   // 房间 → 骨盆站姿坐标，毫米
        public void Tick(float dt, bool snap, FishDynamics spring, string clip = null, float frame = 0)
        {
            if (on != worn) Wear(on); if (!on) return; if (!(dt >= 0)) dt = 0;
            var r = transform.parent ? transform.parent.parent : null; if (r != room) { room = r; cushion = r ? r.Find("坐垫") : null; note = r ? r.Find("纸条") : null; snap = true; }
            fixed (FishSkirtSolve.State* p = &s) fixed (float* m = map)
            {
                var q = room ? Quaternion.Inverse(room.rotation) * hips.rotation : hips.rotation; Vector3 x = q * Vector3.left, y = q * Vector3.back, z = q * Vector3.up, h = (room ? room.InverseTransformPoint(hips.position) : hips.position) / MM;
                p->D[0] = -x.x; p->D[1] = -y.x; p->D[2] = -z.x; p->D[3] = -x.z; p->D[4] = -y.z; p->D[5] = -z.z; p->D[6] = x.y; p->D[7] = y.y; p->D[8] = z.y; p->H[0] = -h.x; p->H[1] = -h.z; p->H[2] = h.y;
                int n = 0; void Row(Vector3 a, Vector3 b, int count, int parts) { for (int i = 0; i < count; i++) { var c = Vector3.LerpUnclamped(a, b, (float)i / parts); s.C[n++] = c.x; s.C[n++] = c.y; s.C[n++] = c.z; } }
                for (int k = 0; k < 6; k += 3) { var foot = legs[k + 2]; Vector3 a = Loc(legs[k].position), b = Loc(legs[k + 1].position), c = Loc(foot.position); Row(a, b, 7, 6); Row(b, c, 5, 5); Row(c, Loc(foot.position + foot.up * FootLen), 4, 3); }
                for (int i = 0; i < FishSkirtSolve.Out; i++) { var b = press[i < 8 ? i / 4 * 2 + (i % 4 == 3 ? 1 : 0) : 4]; var c = Loc(b.position + b.rotation * new Vector3(-p->G[i * 4], p->G[i * 4 + 1], p->G[i * 4 + 2]) * MM); p->O[i * 3] = c.x; p->O[i * 3 + 1] = c.y; p->O[i * 3 + 2] = c.z; }
                for (int i = 0; i < 4; i++) { var b = legs[i / 2 * 3 + i % 2]; var c = Loc(b.position + b.rotation * new Vector3(-p->Fw[i * 3], p->Fw[i * 3 + 1], p->Fw[i * 3 + 2]) * MM) - Loc(b.position); p->Fr[i * 3] = c.x; p->Fr[i * 3 + 1] = c.y; p->Fr[i * 3 + 2] = c.z; }
                var w = spring && spring.enabled ? spring.swing : null; float W(int a, int b, float most) { float v = w == null ? 0 : (w[a] + w[b]) / 2; return float.IsFinite(v) ? Mathf.Clamp(v, -most, most) : 0; }   // 弹簧没开就不摆
                for (int j = 0; j < N; j++) { int a = j / 2, b = (a + j % 2) % 8; p->dyn[j * 3] = W(a, b, 3.1f); p->dyn[j * 3 + 1] = p->dyn[j * 3 + 2] = W(a + 8, b + 8, 4.7f); }
                p->Note[7] = 0; if (note && note.gameObject.activeSelf)   // 便签纸竖着、底边离地 6 毫米以内才算挡板；拿在手里的不算
                {
                    Vector3 at = room.InverseTransformPoint(note.position) / MM, side = room.InverseTransformDirection(note.right); float l = Mathf.Max(Mathf.Sqrt(side.x * side.x + side.z * side.z), 1e-6f); p->Note[0] = -at.x; p->Note[1] = -at.z; p->Note[2] = -side.x / l; p->Note[3] = -side.z / l; p->Note[4] = 26.2f; p->Note[5] = 9.2f; p->Note[6] = 24.5f;
                    p->Note[7] = Mathf.SmoothStep(0, 1, (6 - at.y) / 5) * Mathf.SmoothStep(0, 1, (room.InverseTransformDirection(note.up).y - .5f) / .4f);
                }
                p->press = cushion ? cushion.localScale.y / p->sy : 0; float E(float tau) => snap || fresh ? 1 : 1 - Mathf.Exp(-dt / tau); p->ease = E(cushion ? Tau + TauLie * Mathf.SmoothStep(0, 1, (1 - p->D[8]) / .3f) : Tau); p->ease2 = p->up = E(Tau); p->down = E(TauOut);   // 书桌上侧倒时缓得慢一点：翻身时裙子动得急
                float to = Back(clip, frame); back = snap || fresh ? to : Mathf.Clamp(to, back - dt * 6, back + dt * 6);   // 片段半路被打断时 0.15 秒内淡完，不跳
                if (FishSkirtSolve.Run(p, m) == 0) return; fresh = false;   // 姿势里有坏数：骨头停在上一帧，等好了再动
                var old = stackalloc Vector3[N * 9]; if (back > 0) { int b = -1; var inv = Quaternion.Inverse(hips.rotation); Quaternion t = default; Vector3 c = default; foreach (var e in olds) { if (e.from != b) { b = e.from; t = inv * plainBones[b].rotation; c = hips.InverseTransformPoint(plainBones[b].position); } var v = old + e.to * 3; v[0] += c * e.w + t * e.p; v[1] += t * e.x; v[2] += t * e.y; } }
                for (int j = 0; j < N; j++) for (int k = 0; k < 3; k++)
                {
                    int o = j * 3 + k; var (at, turn) = Pose(j, p->Th[o], p->P[j * 8 + k * 2], p->P[j * 8 + k * 2 + 1]); float st = p->St[o], sq = p->Sq[o];
                    if (back > 0) { Vector3 u = old[o * 3 + 1], v = old[o * 3 + 2]; float a = u.magnitude, b = v.magnitude; at = Vector3.LerpUnclamped(at, old[o * 3], back); u = Vector3.LerpUnclamped(turn * new Vector3(1, 0, 0), u / a, back); v = Vector3.LerpUnclamped(turn * Vector3.up, v / b, back); turn = Quaternion.LookRotation(Vector3.Cross(u, v), v); st += (a - st) * back; sq += (b - sq) * back; }
                    bones[o].SetLocalPositionAndRotation(at, turn); bones[o].localScale = new Vector3(st, sq, 1);
                }
            }
        }
    }
}
