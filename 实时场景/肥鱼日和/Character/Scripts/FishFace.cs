using System.Collections.Generic;
using UnityEngine;

namespace DaFeiYu
{
    /// <summary>
    /// 表情通道（P09 WhaleFace + WhalePreview 的表情混合/眨眼拆出来）。所有「表情类」形态键只在这里写：
    /// 预设表情交叉淡入（17/秒）→ 片段的 .face.json 表情轨（clipWeight 混入）→ 张嘴 → 眨眼。
    /// 片段里的视线通道（LookLeft/Right/Up/Down、GazeNear）不直接写，换成 ClipGaze 交给 FishGaze（视线最后写）。
    /// 手动 Tick，不跑 Update。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FishFace : MonoBehaviour
    {
        public SkinnedMeshRenderer face;
        public enum Expression { Rest, Sleep, Wink, Happy, Surprised, Grumpy, Sad, Curious }
        public Expression expression = Expression.Rest;
        [Range(0, 1)] public float expressionWeight = 1;
        public bool autoBlink = true;
        [Range(0, 1)] public float blink, mouth;
        [System.NonSerialized] public FishFaceClip clip;
        [System.NonSerialized] public float clipTime;
        [Range(0, 1)] public float clipWeight = 1;

        public float BlinkAmount { get; private set; }
        /// <summary>低头时眼皮看着像瞪人：按相机角度补 Worried（FishLid）。</summary>
        public readonly FishLid lids = new FishLid();
        /// <summary>片段视线 (x 左正, y 上正, 近)，没有视线通道时 HasClipGaze=false。</summary>
        public Vector3 ClipGaze { get; private set; }
        public bool HasClipGaze { get; private set; }
        public float Clock { get; set; }

        readonly Dictionary<string, int> cache = new Dictionary<string, int>();
        float[,] poses; bool[] performance, isMouth, isGaze; float[] clipValue; bool[] clipHas;
        readonly float[] mix = new float[8];
        int left = -1, right = -1, open = -1, lookL, lookR, lookU, lookD, near, worried, happy, angry;
        static readonly string[] MouthKeys = { "Smile", "Pout", "A", "I", "U", "E", "O", "Cat" };

        public int Index(string key)
        {
            if (cache.TryGetValue(key, out int v)) return v;
            Mesh mesh = face.sharedMesh; int found = -1;
            for (int i = 0; i < mesh.blendShapeCount; i++)
            {
                string s = mesh.GetBlendShapeName(i);
                if (s == key || s.EndsWith("." + key, System.StringComparison.Ordinal)) { found = i; break; }
            }
            cache[key] = found;
            return found;
        }
        public bool IsExpression(int i)
        {
            var n = face.sharedMesh.GetBlendShapeName(i);
            return !(n.Contains("Gaze") || n.Contains("Lip.") || n.Contains("Orbit.") || n.Contains("Profile.") || n.EndsWith("LipArc") || n.EndsWith("BunCheeks"));
        }
        void Set(float[] w, string key, float weight) { int i = Index(key); if (i >= 0) w[i] = Mathf.Clamp(weight, 0, 100); }
        // 预设表情的定义照抄 WhaleFace.Apply
        void Preset(Expression e, float[] w)
        {
            switch (e)
            {
                case Expression.Sleep: Set(w, "Blink.L", 100); Set(w, "Blink.R", 100); Set(w, "Smile", 35); break;
                case Expression.Wink: Set(w, "Blink.R", 100); Set(w, "Cat", 100); break;
                case Expression.Happy: Set(w, "HappyEyes", 100); Set(w, "E", 82); break;
                case Expression.Surprised: Set(w, "Surprise", 92); Set(w, "O", 100); break;
                case Expression.Grumpy: Set(w, "Angry", 100); Set(w, "Pout", 100); break;
                case Expression.Sad: Set(w, "Worried", 92); Set(w, "Pout", 80); break;
                case Expression.Curious: Set(w, "LookLeft", 80); Set(w, "U", 52); break;
            }
        }
        public bool Ready => poses != null;
        public void Bind()
        {
            if (Ready || !face || !face.sharedMesh) return;
            int n = face.sharedMesh.blendShapeCount;
            poses = new float[mix.Length, n]; performance = new bool[n]; isMouth = new bool[n]; isGaze = new bool[n];
            clipValue = new float[n]; clipHas = new bool[n];
            for (int i = 0; i < n; i++) performance[i] = IsExpression(i);
            foreach (var k in MouthKeys) { int j = Index(k); if (j >= 0) isMouth[j] = true; }
            lookL = Index("LookLeft"); lookR = Index("LookRight"); lookU = Index("LookUp"); lookD = Index("LookDown"); near = Index("GazeNear");
            foreach (int j in new[] { lookL, lookR, lookU, lookD, near }) if (j >= 0) isGaze[j] = true;
            open = Index("A"); left = Index("Blink.L"); right = Index("Blink.R"); worried = Index("Worried"); happy = Index("HappyEyes"); angry = Index("Angry");
            var w = new float[n];
            for (int e = 0; e < mix.Length; e++)
            {
                System.Array.Clear(w, 0, n); Preset((Expression)e, w);
                for (int i = 0; i < n; i++) poses[e, i] = w[i];
            }
            mix[0] = 1;
        }
        static float Ease(float a, float b, float t) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, t));
        static float Hold(float t, float a, float b, float c, float d) => Ease(a, b, t) * (1 - Ease(c, d, t));
        static float Bell(float t, float a, float b, float c) => Hold(t, a, b, b, c);
        /// <summary>安静眨眼，9.7 秒一循环（GlanceActing.QuietBlink）。</summary>
        public static float QuietBlink(float t)
        {
            t = Mathf.Repeat(t, 9.7f);
            return Bell(t, 1.87f, 1.936f, 2.067f) + Bell(t, 5.2f, 5.279f, 5.408f) + .73f * Bell(t, 5.54f, 5.609f, 5.714f) + Bell(t, 8.84f, 8.904f, 9.05f);
        }
        static void Fade(float[] weights, int target, float t)
        {
            target = Mathf.Clamp(target, 0, weights.Length - 1);
            float total = 0;
            for (int i = 0; i < weights.Length; i++)
            {
                if (i == target) continue;
                weights[i] *= 1 - t;
                if (weights[i] < .0001f) weights[i] = 0;
                total += weights[i];
            }
            weights[target] = Mathf.Clamp01(1 - total);
        }

        /// <summary>seen、cam：她的头和这块屏的相机，眼皮补偿用；不给就不补。</summary>
        public void Tick(float dt, bool snap, FishProfile seen = null, Camera cam = null)
        {
            Bind(); if (!Ready) return;
            Fade(mix, (int)expression, snap ? 1 : 1 - Mathf.Exp(-Mathf.Max(0, dt) * 17));
            Clock += Mathf.Max(0, dt);
            BlinkAmount = Mathf.Max(Mathf.Clamp01(blink), autoBlink ? QuietBlink(Clock) : 0);
            HasClipGaze = false;
            System.Array.Clear(clipHas, 0, clipHas.Length);
            if (clip != null && clipWeight > 0)
            {
                clip.Sample(clipTime, this, clipValue, clipHas);
                if ((lookL >= 0 && clipHas[lookL]) || (lookR >= 0 && clipHas[lookR]) || (lookU >= 0 && clipHas[lookU]) || (lookD >= 0 && clipHas[lookD]) || (near >= 0 && clipHas[near]))
                {
                    float G(int j) => j >= 0 && clipHas[j] ? clipValue[j] * .01f : 0;
                    ClipGaze = new Vector3(G(lookL) - G(lookR), G(lookU) - G(lookD), G(near)) * clipWeight;
                    HasClipGaze = true;
                }
            }
            float jaw = Mathf.Clamp01(mouth), k = Mathf.Clamp01(expressionWeight), own = 0;
            float Raw(int i) { if (i < 0) return 0; float w = 0; for (int e = 1; e < mix.Length; e++) w += mix[e] * poses[e, i]; w *= k; return clipHas[i] ? Mathf.Lerp(w, clipValue[i], clipWeight) : w; }
            BlinkAmount *= 1 - Ease(15, 40, Raw(happy));   // 笑眼、睡脸：不叠自动眨眼，也不压困意的眼皮，不然弯弯的眼睛会被压直
            for (int i = 0; i < performance.Length; i++)
            {
                if (!performance[i] || isGaze[i]) continue;
                float weight = Raw(i);
                if (i == worried) { own = weight; continue; }   // 眨眼不碰它：闭着的眼睛也要是平的，睁开时才不会先瞪一下
                if (isMouth[i]) weight = Mathf.Lerp(weight, i == open ? 100 : 0, jaw);
                else weight = Mathf.Lerp(weight, (i == left || i == right) ? 100 : 0, BlinkAmount);
                weight = Mathf.Clamp(weight, 0, 100);
                if (Mathf.Abs(face.GetBlendShapeWeight(i) - weight) > .0001f) face.SetBlendShapeWeight(i, weight);
            }
            if (worried < 0) return;
            float Now(int i) => i < 0 ? 0 : face.GetBlendShapeWeight(i) * .01f;
            own = Mathf.Clamp(lids.Step(seen, cam, own, .5f * (Now(left) + Now(right)), Now(happy), Now(angry), dt, snap), 0, 100);
            if (Mathf.Abs(face.GetBlendShapeWeight(worried) - own) > .0001f) face.SetBlendShapeWeight(worried, own);
        }
        /// <summary>预设表情对视线的偏置（WhalePreview.DirectEyes 末尾那几行）。</summary>
        public Vector3 BiasGaze(Vector3 v)
        {
            float k = Mathf.Clamp01(expressionWeight);
            v = Vector3.Lerp(v, new Vector3(.81f, .32f, 0), mix[(int)Expression.Curious] * k);
            v = Vector3.Lerp(v, new Vector3(-.27f, -.71f, .18f), mix[(int)Expression.Sad] * k);
            v = Vector3.Lerp(v, new Vector3(-.34f, .17f, 0), mix[(int)Expression.Grumpy] * k);
            v = Vector3.Lerp(v, new Vector3(0, .46f, .13f), mix[(int)Expression.Surprised] * k);
            return v;
        }
    }
}
