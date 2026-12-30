using UnityEngine;

namespace DaFeiYu
{
    /// <summary>
    /// 视线（P09 WhaleGaze 的移植）：14 个眼部形态键。去掉 OnGUI 读鼠标（鼠标位置由辉叶输入写 pointer）、去掉 LateUpdate；
    /// 由 FishCharacter.Tick 显式调用 Step，相机显式传入。x 正方向朝 Eye.L（正面看是屏幕右）。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FishGaze : MonoBehaviour
    {
        public enum Source { Performance, Camera, Pointer, Manual, Target, Fixed }
        public Source source = Source.Performance;
        [Range(0, 1)] public float weight = 1;
        [Range(-1, 1)] public float horizontal, vertical;
        [Range(0, 1)] public float convergence;
        public Transform target;
        public Vector2 pointer;
        public FishFace face;
        public FishProfile view;
        public Vector2 direction { get; private set; }
        public float near { get; private set; }
        public float side { get; private set; }
        public float eyelid { get; private set; }

        static readonly string[] Names = { "LookLeft", "LookRight", "LookUp", "LookDown", "GazeNear", "GazeArc",
            "GazeSideLeft", "GazeSideRight", "GazeSideUp", "GazeSideDown", "Blink.L", "Blink.R", "HappyEyes", "Squeeze" };
        readonly int[] index = new int[14];
        Mesh mesh;
        Vector3 gaze;
        bool initialized;
        Source last;

        bool Bind()
        {
            if (!face || !face.face || !view || !view.head || !face.face.sharedMesh) return false;
            if (mesh != face.face.sharedMesh)
            {
                mesh = face.face.sharedMesh;
                for (int j = 0; j < Names.Length; j++) index[j] = face.Index(Names[j]);
                initialized = false;
            }
            return true;
        }
        public void ResetGaze()
        {
            source = Source.Performance; horizontal = vertical = convergence = 0; weight = 1;
            pointer = Vector2.zero; initialized = false;
        }
        /// <summary>空闲扫视，8.93 秒一循环，中间有定住的停顿。</summary>
        public static Vector3 Rest(float t)
        {
            t = Mathf.Repeat(t, 8.93f);
            float Window(float a, float b, float x, float y) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, t)) *
                (1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(x, y, t)));
            float a = Window(.82f, .93f, 1.9f, 2.05f), b = Window(1.36f, 1.44f, 1.93f, 2.05f);
            float c = Window(3.62f, 3.75f, 5.1f, 5.24f), d = Window(4.24f, 4.32f, 5.14f, 5.23f);
            float e = Window(6.82f, 6.95f, 7.56f, 7.71f);
            return new Vector3(-.37f * a + .068f * b + .41f * c + .047f * d - .15f * e,
                .105f * a - .054f * b - .23f * c + .088f * d + .14f * e, .13f * c);
        }
        public Vector3 Position => view.head.position + transform.lossyScale.y * (view.CrownUp * .101f + view.CrownForward * .205f);
        public Vector3 AimAt(Vector3 world) => Bind() ? Aim(world - Position, false) : Vector3.zero;
        Vector3 Aim(Vector3 v, bool parallel)
        {
            float x = Vector3.Dot(v, view.CrownLeft), y = Vector3.Dot(v, view.CrownUp);
            float z = Vector3.Dot(v, view.CrownForward);
            float d = Mathf.Max(.0001f, v.magnitude);
            float visible = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-.26f, .27f, z / d));
            float point = parallel ? 0 : 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.20f, .87f, d / Mathf.Max(.0001f, transform.lossyScale.y)));
            float yaw = Mathf.Atan2(x, Mathf.Max(.022f * d, z)) * Mathf.Rad2Deg;
            float pitch = Mathf.Atan2(y, Mathf.Sqrt(x * x + z * z)) * Mathf.Rad2Deg;
            return new Vector3(Mathf.Clamp(yaw / 35, -1, 1), Mathf.Clamp(pitch / 26, -1, 1), point) * visible;
        }
        float Read(int i) => index[i] < 0 ? 0 : face.face.GetBlendShapeWeight(index[i]) * .01f;
        void Put(int i, float v)
        {
            if (index[i] < 0) return;
            float w = Mathf.Clamp01(v) * 100;
            if (Mathf.Abs(face.face.GetBlendShapeWeight(index[i]) - w) > .0001f) face.face.SetBlendShapeWeight(index[i], w);
        }
        /// <summary>acting：演出给的视线（片段 face.json 或空闲扫视）。相机只用于 Camera 源和侧脸投影。</summary>
        public void Step(Vector3 acting, Camera cam, float dt, bool snap)
        {
            if (!isActiveAndEnabled || !Bind()) return;
            Vector3 goal = acting;
            switch (source)
            {
                case Source.Camera: goal = !cam ? Vector3.zero : cam.orthographic ? Aim(-cam.transform.forward, true) : AimAt(cam.transform.position); break;
                case Source.Pointer: goal = new Vector3(pointer.x, pointer.y, 0); break;
                case Source.Manual: goal = new Vector3(horizontal, vertical, convergence); break;
                case Source.Target: goal = target ? AimAt(target.position) : Vector3.zero; break;
                case Source.Fixed: goal = Vector3.zero; break;
            }
            goal.x = Mathf.Clamp(goal.x, -1, 1); goal.y = Mathf.Clamp(goal.y, -1, 1); goal.z = Mathf.Clamp01(goal.z);
            if (!initialized || snap || dt > .21f || source == Source.Fixed || source == Source.Manual ||
               (source == Source.Performance && last == source)) gaze = goal;
            else if (dt > 0) gaze = Vector3.Lerp(gaze, goal, 1 - Mathf.Exp(-dt * 27));
            initialized = true; last = source;
            eyelid = Mathf.Clamp01(Mathf.Max(Read(10), Read(11)) + Read(12) + Read(13));
            float visible = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.045f, .77f, eyelid));
            float amount = visible * Mathf.Clamp01(weight);
            direction = Vector2.ClampMagnitude(new Vector2(gaze.x, gaze.y), 1.06f) * amount;
            near = gaze.z * (1 - Mathf.Abs(gaze.x)) * amount;
            Project(view.ProfileMix(cam));
        }
        public void Project(float profile)
        {
            if (!initialized || !isActiveAndEnabled || !face || !face.face) return;
            side = Mathf.Clamp01(profile); float front = 1 - side;
            for (int i = 0; i < 4; i++)
            {
                float g = Mathf.Max(0, i == 0 ? direction.x : i == 1 ? -direction.x : i == 2 ? direction.y : -direction.y);
                Put(i, g * front); Put(i + 6, g * side);
            }
            Put(4, near * front);
            float x = Mathf.Abs(direction.x);
            Put(5, 4 * x * (1 - x) * front * (1 - eyelid));
        }
    }
}
