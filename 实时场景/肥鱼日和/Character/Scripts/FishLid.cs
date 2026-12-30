using UnityEngine;

namespace DaFeiYu
{
    /// <summary>
    /// 眼皮补偿：她低着头、相机又在上方时，两条上眼皮看起来会压成倒八字（像瞪人）。这里每帧按「相机在她头骨坐标里的方向」算出眼皮在画面上的斜度，
    /// 快到 5° 就把 Worried 往上加，到够为止。脸的弧度是真的，斜度有闭式解，不用拟合：两条眼皮各是一个方向（内眼角 → 外眼角），
    /// 形态键是线性的，所以方向 = 静置 + 各键 × 权重，投到画面上再量角。和 Blender 里的网格差 ≤ 0.1°，和 Unity 里蒙皮后的网格差 ≤ 1°（FacePort/REPORT_Face.md 第 2 节）。
    /// 斜度都是度：正 = 眼尾上挑（凶），负 = 眼尾下垂（困）。只有加减乘除和一次开方，不分配。
    /// </summary>
    public sealed class FishLid
    {
        public bool on = true;
        /// <summary>现在额外加到多少（0–100，还没和片段自己的 Worried 取大）。</summary>
        public float Added => Mathf.Clamp01(x) * 100;

        // 眼皮方向（她的左、上、前；BU），左眼；右眼左右对称。数从 DeepSeek.fbx 的 Expressions 量的（两端各 12% 宽的平均）
        const float X = .13089f, Y0 = -.01106f, Z0 = -.1143f, YBlink = .01201f, YHappy = .0083f, YSqueeze = .04664f, YWorried = -.02973f, ZSqueeze = .00577f, ZWorried = -.00199f;
        const float Limit = 4;          // 两眼平均斜度压到这里；给跟随的延迟留 1°，实际不超过 5°
        const float Droop = -7;         // 近的那只眼最多垂到这里，再多就成哭丧脸
        const float Rise = 20, Fall = 9;   // 临界阻尼：加上去约 0.2 秒，放下来约 0.4 秒。打字时头一点一点的，放得慢眼皮才不会跟着抖
        float x, v;
        /// <summary>检查用：上一帧相机在她头骨坐标里的方向（左、上、前），片段自己要的 Worried（0–100），头在画面里歪了多少度（正 = 近的那只眼外眼角被抬高）。</summary>
        public Vector3 Eye { get; private set; } public float Own { get; private set; } public float Tilt { get; private set; }

        static float S(float a, float b, float t) { t = Mathf.Clamp01((t - a) / (b - a)); return t * t * (3 - 2 * t); }
        static void Lid(float blink, float happy, float squeeze, out float y, out float z) { y = Y0 + YBlink * blink + YHappy * happy + YSqueeze * squeeze; z = Z0 + ZSqueeze * squeeze; }

        /// <summary>两眼平均斜度。c：头 → 相机的单位向量（她的左、上、前）；权重 0–1。歪头不影响它：量的是两条线互相张开的角。</summary>
        public static float Slope(Vector3 c, float blink, float happy, float squeeze, float worried)
        {
            Lid(blink, happy, squeeze, out float y, out float z); y += YWorried * worried; z += ZWorried * worried; float p = y * c.z - z * c.y;
            return .5f * Mathf.Atan2(2 * X * p, X * X - p * p - c.x * c.x * (X * X + y * y + z * z)) * Mathf.Rad2Deg;
        }
        /// <summary>离相机近的那只眼自己的斜度（相对她的头顶方向）。</summary>
        public static float Near(Vector3 c, float blink, float happy, float squeeze, float worried)
        {
            Lid(blink, happy, squeeze, out float y, out float z); y += YWorried * worried; z += ZWorried * worried; float n = Mathf.Max(1e-4f, Mathf.Sqrt(c.x * c.x + c.z * c.z)), a = Mathf.Abs(c.x);
            return Mathf.Atan2(y * n - c.y * (z * c.z + X * a) / n, (X * c.z - z * a) / n) * Mathf.Rad2Deg;
        }
        /// <summary>要多少 Worried（0–1）：平均斜度压到 Limit，近眼不低于 Droop；转过 45° 以后淡掉，侧脸和后脑勺不加。只补姿势和闭眼带来的斜，挤眼（Squeeze）、笑眼自己的斜是演出来的，不算。</summary>
        public static float Need(Vector3 c, float blink)
        {
            float n = Mathf.Sqrt(c.x * c.x + c.z * c.z); if (c.z <= .5f * n) return 0;   // 偏过 60°
            Lid(blink, 0, 0, out float y, out float z); float a = Mathf.Abs(c.x), t = Mathf.Tan(2 * Limit * Mathf.Deg2Rad), q = X * X - c.x * c.x * (X * X + y * y + z * z);
            float p = (Mathf.Sqrt(Mathf.Max(0, X * X + t * t * q)) - X) / t, mean = (y * c.z - z * c.y - p) / Mathf.Max(1e-3f, -YWorried * c.z + ZWorried * c.y);
            float low = (Mathf.Tan(Droop * Mathf.Deg2Rad) * (X * c.z - z * a) + c.y * (z * c.z + X * a)) / (n * n);   // 近眼垂到 Droop 时的 y
            return Mathf.Clamp01(Mathf.Min(mean, (low - y) / YWorried)) * S(.5f, .7071f, c.z / n);
        }

        /// <summary>face 写完别的键以后调，返回这一帧的 Worried（0–100）。own：片段、预设自己要的 Worried；别的都是这一帧最后的权重（0–1）。</summary>
        public float Step(FishProfile seen, Camera cam, float own, float blink, float happy, float angry, float dt, bool snap)
        {
            float want = 0; Own = own;
            if (on && cam && seen && seen.head)
            {
                Vector3 l = seen.CrownLeft, u = seen.CrownUp, f = seen.CrownForward, d = cam.orthographic ? -cam.transform.forward : cam.transform.position - seen.head.position - seen.transform.lossyScale.y * (u * .1f + f * .2f);
                d.Normalize(); Eye = new Vector3(Vector3.Dot(d, l), Vector3.Dot(d, u), Vector3.Dot(d, f)); Tilt = Mathf.Atan2(Vector3.Dot(u, cam.transform.right), Vector3.Dot(u, cam.transform.up)) * Mathf.Rad2Deg * (Eye.x > 0 ? -1 : 1); want = Need(Eye, blink);
            }
            if (snap) { x = want; v = 0; }
            else if (dt > 0) { float s = want > x ? Rise : Fall, e = Mathf.Exp(-s * dt), g = x - want, k = v + s * g; x = want + (g + k * dt) * e; v = (v - s * k * dt) * e; }
            float held = Mathf.Min(own * .01f, want); if (x < held) { x = held; v = 0; }   // 片段正压着 Worried：跟着它走，它放手的时候接得住，不塌一下
            return Mathf.Max(own, Added * (1 - S(.15f, .4f, happy)) * (1 - angry));        // 笑眼、睡脸、生气是片段自己的表情，不掺
        }
    }
}
