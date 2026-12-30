using UnityEngine;

namespace DaFeiYu
{
    /// <summary>
    /// 侧脸修形（P09 WhaleView 的移植）。按「头到相机」的偏航角给 Profile.L/R、LipArc、Orbit.L/R、Lip.L/R.*、BunCheeks、FitCheek.L/R。
    /// 脸颊修形 6°起 35°封顶，侧脸修形 46°起 86°封顶（E6）。必须传入本页的相机；不用 Camera.main，不自己跑 LateUpdate。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FishProfile : MonoBehaviour
    {
        [Range(0, 1)] public float cheekStrength = 1;
        [Range(0, 1)] public float profileStrength = 1;
        public FishFace controls;
        public SkinnedMeshRenderer portrait, hair;
        public Transform head;
        [SerializeField, HideInInspector] public Vector3 forwardLocal, leftLocal, upLocal;   // 从 P09 WhaleView 原样拷来（绑定姿态下算的）

        public Vector3 CrownLeft => head ? head.TransformDirection(leftLocal) : transform.right;
        public Vector3 CrownForward => head ? head.TransformDirection(forwardLocal) : -transform.forward;
        public Vector3 CrownUp => head ? head.TransformDirection(upLocal) : transform.up;

        static readonly string[] Mouths = { "Smile", "Pout", "A", "I", "U", "E", "O", "Cat" };
        readonly int[,] lipKeys = new int[8, 3];
        int orbitL, orbitR, pL = -1, pR, arc, cheek, skin, fitL = -1, fitR = -1;

        static float S(float a, float b, float v) { float t = Mathf.Clamp01((v - a) / (b - a)); return t * t * (3 - 2 * t); }

        public float Yaw(Camera view)
        {
            if (!view || !head) return 0;
            var dir = view.orthographic ? -view.transform.forward : view.transform.position - head.position;
            dir = head.InverseTransformDirection(dir.normalized);
            return Mathf.Atan2(Vector3.Dot(dir, leftLocal), Vector3.Dot(dir, forwardLocal)) * Mathf.Rad2Deg;
        }
        public float ProfileMix(Camera c)
        {
            float a = Mathf.Abs(Yaw(c));
            return Mathf.Clamp01(S(46, 86, a) * S(145, 105, a) * profileStrength);
        }

        void Bind()
        {
            for (int k = 0; k < Mouths.Length; k++)
            {
                lipKeys[k, 0] = controls.Index(Mouths[k]); lipKeys[k, 1] = controls.Index("Lip.L." + Mouths[k]); lipKeys[k, 2] = controls.Index("Lip.R." + Mouths[k]);
            }
            orbitL = controls.Index("Orbit.L"); orbitR = controls.Index("Orbit.R");
            pL = controls.Index("Profile.L"); pR = controls.Index("Profile.R"); arc = controls.Index("LipArc");
            cheek = controls.Index("BunCheeks"); skin = portrait.sharedMesh.GetBlendShapeIndex("BunCheeks");
            if (hair) { fitL = hair.sharedMesh.GetBlendShapeIndex("FitCheek.L"); fitR = hair.sharedMesh.GetBlendShapeIndex("FitCheek.R"); }
        }

        /// <summary>按相机写修形权重；返回侧脸混合量（视线投影要用）。</summary>
        public float Evaluate(Camera view, FishGaze gaze)
        {
            if (!head || !controls || !controls.face || !portrait) return 0;
            if (pL < 0) Bind();
            var face = controls.face;
            float yaw = Yaw(view);
            float a = Mathf.Abs(yaw);
            float p = ProfileMix(view);
            if (gaze) gaze.Project(p);
            float c = S(6, 35, a) * S(91, 41, a) * cheekStrength;
            Put(face, pL, yaw > 0 ? p : 0);
            Put(face, pR, yaw < 0 ? p : 0);
            Put(face, arc, 4 * p * (1 - p));
            Put(face, orbitL, yaw > 0 ? 4 * p * (1 - p) : 0);
            Put(face, orbitR, yaw < 0 ? 4 * p * (1 - p) : 0);
            for (int k = 0; k < Mouths.Length; k++)
            {
                float w = lipKeys[k, 0] >= 0 ? face.GetBlendShapeWeight(lipKeys[k, 0]) * .01f * p : 0;
                Put(face, lipKeys[k, 1], yaw > 0 ? w : 0); Put(face, lipKeys[k, 2], yaw < 0 ? w : 0);
            }
            Put(face, cheek, c); Put(portrait, skin, c);
            if (hair) { Put(hair, fitL, yaw > 0 ? c : 0); Put(hair, fitR, yaw < 0 ? c : 0); }
            return p;
        }
        static void Put(SkinnedMeshRenderer r, int i, float weight)
        {
            if (i >= 0 && Mathf.Abs(r.GetBlendShapeWeight(i) - weight * 100) > .001f) r.SetBlendShapeWeight(i, weight * 100);
        }
    }
}
