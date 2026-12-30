using System.Linq;
using UnityEngine;
using static UnityEngine.Mathf;

namespace DaFeiYu
{
    /// <summary>
    /// 拍尾触地夹紧（P09 WhaleTailPat 的移植）。原版构造时读网格顶点/权重（要 Read/Write）；
    /// 这里改成编辑器预烘的探针（FishTailProbes），运行时按骨名映射，所以 FBX 可以关 Read/Write。
    /// </summary>
    public sealed class FishTailPat
    {
        readonly Transform[] rig;      // 探针用到的骨，按 data.boneNames 顺序
        readonly Matrix4x4[] mats;
        readonly FishTailProbes data;
        readonly Transform root, mid;
        readonly int[] use;            // 实际参与计算的探针
        public int Count => data && rig != null ? use.Length : 0;

        /// <param name="full">true 用全部探针（只用于对照精简子集的误差）</param>
        public FishTailPat(Transform root, SkinnedMeshRenderer tail, FishTailProbes data, bool full = false)
        {
            this.root = root; this.data = data;
            if (data && data.points != null)
                use = !full && data.keep != null && data.keep.Length > 0 ? data.keep : System.Linq.Enumerable.Range(0, data.points.Length).ToArray();
            if (!tail || !data || data.points == null) return;
            var bones = tail.bones;
            rig = new Transform[data.boneNames.Length];
            for (int i = 0; i < rig.Length; i++)
                rig[i] = System.Array.Find(bones, b => b && b.name == data.boneNames[i]);
            if (System.Array.Exists(rig, b => !b)) { rig = null; return; }
            mats = new Matrix4x4[rig.Length];
            mid = System.Array.Find(root.GetComponentsInChildren<Transform>(true), t => t.name == data.joint);
            if (!mid) rig = null;
        }

        Quaternion before, written; bool landed;
        /// <summary>撤掉上一次 Land 写的旋转。Animator 已经把 Tail03 重写过就不动它（写入值对不上）。</summary>
        public void Release()
        {
            if (landed && mid)
            {
                var q = mid.localRotation;
                if (Abs(q.x - written.x) + Abs(q.y - written.y) + Abs(q.z - written.z) + Abs(q.w - written.w) < .00002f) mid.localRotation = before;
            }
            landed = false;
        }
        /// <summary>fraction：触地程度（0–1）；tableY：尾巴下方支撑面的世界高度（坐垫或桌面，由场景给）。
        /// 先撤掉上一次自己写的再算，所以 Tail03 没有被 Animator 每帧重写时也不会越转越多。</summary>
        public void Land(float fraction, float tableY)
        {
            Release();
            if (fraction <= 0 || Count == 0) return;
            float angle = Solve(tableY);
            before = mid.localRotation;
            mid.rotation = Quaternion.AngleAxis(angle * (angle < 0 ? 1 : fraction), root.right) * mid.rotation;
            written = mid.localRotation; landed = true;
        }
        /// <summary>只算夹紧角（度），不改骨骼。</summary>
        public float Solve(float tableY)
        {
            if (Count == 0) return 0;
            for (int j = 0; j < rig.Length; j++) mats[j] = rig[j].localToWorldMatrix * data.bindposes[j];
            Vector3 origin = mid.position;
            Vector3 right = root.right;
            Vector3 forward = Vector3.Cross(right, Vector3.up).normalized;
            float yPlane = tableY + .0012f;
            float delta = .56f;
            var pts = data.points; var idx = data.bones; var w = data.weights;
            foreach (int k in use)
            {
                var v = pts[k]; int o = k * 4;
                Vector3 p = mats[idx[o]].MultiplyPoint3x4(v) * w[o] + mats[idx[o + 1]].MultiplyPoint3x4(v) * w[o + 1]
                    + mats[idx[o + 2]].MultiplyPoint3x4(v) * w[o + 2] + mats[idx[o + 3]].MultiplyPoint3x4(v) * w[o + 3] - origin;
                float dy = p.y, dz = Vector3.Dot(p, forward);
                if (dz < .03f) continue;
                float floor = (yPlane - origin.y) / Sqrt(dy * dy + dz * dz);
                if (floor <= -1) continue;
                float allowed = Atan2(dy, dz) - Asin(Min(1, floor));
                delta = Min(delta, allowed);
            }
            return Clamp(delta * Rad2Deg, -14, 18);
        }

        // 拍尾节拍（原 WhaleTailPat.Beat）：预备、快速下拍、短压、慢回。
        public static void Beat(float time, out float wind, out float down, out float fan, out float contact)
        {
            float S(float a, float b) => SmoothStep(0, 1, InverseLerp(a, b, time));
            wind = S(-.57f, -.22f) * (1 - S(-.22f, -.035f)) + .29f * S(.052f, .19f) * (1 - S(.19f, .48f));
            down = S(-.174f, 0) * (1 - S(.06f, .232f));
            fan = S(-.406f, -.138f) * (1 - S(-.138f, .002f)) + .27f * S(.081f, .236f) * (1 - S(.236f, .588f));
            contact = S(-.09f, 0) * (1 - S(.048f, .185f));
        }
    }
}
