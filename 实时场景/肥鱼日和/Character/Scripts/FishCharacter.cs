using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace DaFeiYu
{
    /// <summary>
    /// 大肥鱼角色根组件（挂在预制体根 DaFeiYu 上）。所有角色组件都是手动的，没有 Update：
    /// - Tick(dt, 她所在房间的相机)：每帧一次，由 FishBox.Tick 统一调（播放时同一帧第二次调用会被忽略）。
    ///   顺序：动力学（叠加在 Animator 本帧姿态上）→ 拍尾触地 → 表情 → 视线 → 侧脸修形 → 着色全局量。
    /// - ApplyShading(相机)：每台相机 Render 之前调一次，只写着色全局量。
    /// 光照：太阳、天光、地面反射由 FishLight 每帧给 Gamma 色（B 3.4 #8，不从 URP 灯取颜色）；台灯这类局部灯的亮度由着色器按 URP 附加灯
    /// 逐像素算（线性照度，和房间物体同一把尺子），这里只拿 lamps 定赛璐璐的主光方向。
    /// </summary>
    [DisallowMultipleComponent]
    [NoAutoStaticsCleanup]   // 两个静态开关由 ResetStatics 在进播放时复位
    public sealed class FishCharacter : MonoBehaviour
    {
        [Header("部件（FishCharSetup 搭好）")]
        public FishFace face;
        public FishGaze gaze;
        public FishProfile profile;
        public FishDynamics dynamics;
        public FishSkirt skirt;
        public Animator animator;
        public SkinnedMeshRenderer tailRenderer;
        public FishTailProbes tailProbes;
        public Transform mouth;
        public FishFrill frill;

        [Header("画法（写进 大肥鱼.json，不上面板）")]
        public Vector3 cameraKey = new Vector3(.43f, .72f, -.55f);
        [Range(0, 1)] public float strength = .40f;
        [Range(0, 2)] public float glints = .48f;
        [Range(0, 1.8f)] public float outline = 1;
        [Range(0, 1.5f)] public float groupLine = 1, strandLine = 1;
        [Range(0, 1)] public float browThroughHair = .86f;
        [Range(0, 2)] public float jaw = 1, hairline = 1;
        [Range(0, 1)] public float colorGrade = .75f, lockStrength = .9f;
        [Range(0, 2)] public float lampMix = 1;      // 1 = 和房间里同一盏灯下的物体一样亮
        [Tooltip("台灯这类局部灯照到头发上最多多亮（1 = 头发原来的颜色）。离灯最近的鬓发不会发白")]
        [Range(.2f, 2)] public float hairCap = .8f;
        [Tooltip("眼睛、透眉这类深色半透明笔画按 Gamma 混合的观感换算覆盖率（线性缓冲里混合会发灰）")]
        public bool gammaBlendFix = true;

        [Header("场景光（Gamma 色；FishLight 每帧给）")]
        [Tooltip("1 = 在房间里，吃天光、地面反射、太阳、台灯；0 = 白底肖像（只用相机键光）。和有没有太阳无关")]
        [Range(0, 1)] public float sceneWeight = 1;
        public bool hasSun;                         // 没有太阳（夜里）时 sunRadiance 不起作用，主光方向落到 lamps 上
        /// <summary>她的脸晒到几成（0…1）：FishView 按那一扇窗算好写进来；别的工程里一直是 1。</summary>
        [System.NonSerialized] public float sunHere = 1;
        /// <summary>测试用：主光方向照旧按太阳算，太阳照到她的那部分归零。</summary>
        [System.NonSerialized] public bool noSun;
        public Vector3 sunDirection = Vector3.up;   // 指向太阳
        public Color sunRadiance = Color.black;     // 颜色 × clamp(强度,0,3)
        public Color sky = new Color(.76f, .77f, .83f), ground = new Color(.82f, .72f, .65f);
        /// <summary>照到她的局部灯（台灯、壁灯；聚光或点光）。FishLight 给一次即可，每帧只读。</summary>
        [System.NonSerialized] public Light[] lamps;
        /// <summary>房间的环境探针（线性，和 RenderSettings.ambientProbe 同一份），hasRoom 为真时代替 sky / ground 两个颜色；fill：额外的间接光（台灯光斑从桌面弹上来的暖光，以后是各层烘焙的 SH）。每次 ApplyShading 前给。</summary>
        [System.NonSerialized] public SphericalHarmonicsL2 room, fill; [System.NonSerialized] public bool hasRoom;
        [System.NonSerialized] public float tasteFlush;
        /// <summary>赛璐璐主光方向（上次 ApplyShading 算的，只读，调试用）。</summary>
        public Vector3 KeyDirection { get; private set; }

        [Header("动态输入")]
        public Vector3 breeze;
        public float sway, lift, ripple;
        [Range(0, 1)] public float tailContact;
        public float tailSurfaceY;

        /// <summary>验证用：着色器直接输出 Gamma 值（见 FishCelCore toDisplay）。正式运行保持 false。</summary>
        public static bool GammaProof;

        /// <summary>
        /// 手动 Render 夹在 LateUpdate 里，蒙皮默认要到 PostLateUpdate 才更新，画出来是上一帧的姿态和形态键（CharPort 实测过）。
        /// 打开 forceMatrixRecalculationPerRender，每次 Render 按当前骨骼和形态键重蒙皮。只为测落后一帧时才关。
        /// </summary>
        public static bool SkinPerRender = true;

        /// <summary>辉叶关了域重载：进播放时把静态开关复位。</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { GammaProof = false; SkinPerRender = true; }

        bool skinSet; bool skinState;
        public void PrepareRenderers()
        {
            if (skinSet && skinState == SkinPerRender) return;
            foreach (var r in GetComponentsInChildren<SkinnedMeshRenderer>(true)) r.forceMatrixRecalculationPerRender = SkinPerRender;
            skinSet = true; skinState = SkinPerRender;
        }

        Renderer[] parts; bool away, off = false; int shown = int.MaxValue;
        /// <summary>现在画不画她。物体一直激活（Animator、动力学照常走），只开关渲染器：换房间那一帧姿态就是对的，也不会碰上「新激活的物体第一次画不上」。</summary>
        public bool Shown
        {
            get => !away;
            set { away = !value; if (!Application.isPlaying) Force(!value); }
        }
        void Force(bool hide) { parts ??= GetComponentsInChildren<Renderer>(true); foreach (var r in parts) if (r) r.forceRenderingOff = hide; }
        /// <summary>运行时只在自己 Render 期间开着渲染器（FishView.RenderWith）：一直开着的话，每画一次，Unity 帧末还会再白做一遍蒙皮（主线程约 0.16 ms），
        /// 冷启动时还要在一帧里多编 7 条蒙皮管线（实测 550 ms）。forceRenderingOff 拦不住帧末那一遍，所以用 enabled。编辑状态下不动，测试台的工具自己管显隐。</summary>
        public void Draw(bool on)
        {
            if (!Application.isPlaying || on != off && shown == int.MaxValue) return; off = !on; parts ??= GetComponentsInChildren<Renderer>(true); for (int i = 0; i < parts.Length; i++) if (parts[i]) parts[i].enabled = on && i < shown;
        }
        /// <summary>预热用：只放出前 n 个件（一件要编一两条蒙皮管线，冷启动时一条几十毫秒，一帧放一件）。给 int.MaxValue 恢复。</summary>
        public int Limit { set { shown = value; } } public int PartCount { get { parts ??= GetComponentsInChildren<Renderer>(true); return parts.Length; } }

        FishTailPat pat;
        float idle;
        int tickedFrame = -1;
        int lidL = -2, lidR, happy, squeeze;
        readonly int[] lips = new int[8];
        static readonly string[] LipNames = { "Smile", "Pout", "A", "I", "U", "E", "O", "Cat" };

        public FishTailPat TailPat => pat ??= new FishTailPat(transform, tailRenderer, tailProbes);

        public void Tick(float dt, Camera cam, bool snap = false)
        {
            if (Application.isPlaying && Time.frameCount == tickedFrame) return;   // 两个页面都不小心调了也只积分一次
            tickedFrame = Time.frameCount;
            dt = Mathf.Max(0, dt);
            if (dynamics && dynamics.enabled) { dynamics.breeze = breeze; dynamics.collided = skirt && skirt.on; dynamics.Step(dt, snap, sway, lift, ripple); }
            if (skirt) skirt.Tick(dt, snap, dynamics, face && face.clip != null ? face.clip.name : null, face ? face.clipTime * 30 : 0);   // 弹簧先加、再碰撞
            if (pat != null || tailContact > 0) TailPat.Land(tailContact, tailSurfaceY);   // 先撤上一次自己写的，再写；contact=0 时只撤
            if (face) face.Tick(dt, snap, profile, cam);
            if (frill) frill.Tick();   // 肩带、肩花边让开袖子：只看这一帧的姿势
            idle += dt;
            if (gaze && face)
            {
                var look = face.HasClipGaze ? face.ClipGaze : FishGaze.Rest(idle);
                gaze.Step(face.BiasGaze(look), cam, dt, snap);
            }
            if (profile) profile.Evaluate(cam, gaze);
            ApplyShading(cam);
        }

        /// <summary>照 P09 WhaleLighting：太阳取场景平行光，天光/地面取 RenderSettings（Trilight 时直接用，否则混常量）。
        /// 灯用色温时色温也算进去；FishLight 直接写 sunRadiance（Gamma 色 × 强度）时不用走这里。</summary>
        public void UseLight(Light key)
        {
            hasSun = key && key.isActiveAndEnabled && key.type == LightType.Directional;
            if (hasSun) { sunDirection = -key.transform.forward; sunRadiance = Gamma(Filter(key)) * Mathf.Clamp(key.intensity, 0, 3); }
            sky = RenderSettings.ambientSkyColor; ground = RenderSettings.ambientGroundColor;
            if (RenderSettings.ambientMode != UnityEngine.Rendering.AmbientMode.Trilight)
            {
                sky = Color.Lerp(new Color(.76f, .77f, .83f), RenderSettings.ambientLight, .27f);
                ground = Color.Lerp(new Color(.82f, .72f, .65f), RenderSettings.ambientLight, .30f);
            }
        }

        static Color Filter(Light l) => l.useColorTemperature && GraphicsSettings.lightsUseColorTemperature
            ? l.color.linear * Mathf.CorrelatedColorTemperatureToRGB(l.colorTemperature) : l.color.linear;
        static Color Gamma(Color linear) => new Color(Mathf.LinearToGammaSpace(linear.r), Mathf.LinearToGammaSpace(linear.g), Mathf.LinearToGammaSpace(linear.b), 1);
        static float Luma(Color c) => c.r * .299f + c.g * .587f + c.b * .114f;

        /// <summary>局部灯在 at 处的线性照度（URP 的平方反比 + 截断窗 × 聚光锥；只用来给主光方向加权）。</summary>
        static float Reach(Light l, Vector3 at, out Vector3 to)
        {
            to = l.transform.position - at;
            float d2 = Mathf.Max(to.sqrMagnitude, 1e-4f), r2 = l.range * l.range;
            float k = Mathf.Clamp01(1 - d2 / r2 * (d2 / r2)); float atten = k * k / d2;
            to *= 1 / Mathf.Sqrt(d2);
            if (l.type == LightType.Spot)
            {
                float outer = Mathf.Cos(.5f * l.spotAngle * Mathf.Deg2Rad), inner = Mathf.Cos(.5f * Mathf.Min(l.innerSpotAngle, l.spotAngle - .1f) * Mathf.Deg2Rad);
                float a = Mathf.Clamp01((Vector3.Dot(-l.transform.forward, to) - outer) / Mathf.Max(inner - outer, 1e-4f)); atten *= a * a;
            }
            return atten * l.intensity * Luma(Filter(l));
        }

        /// <summary>主光方向：太阳和局部灯按亮度（Gamma 观感）加权；都很暗时回到相机键光，画法不会丢。</summary>
        Vector3 Key(Vector3 cameraDir)
        {
            if (sceneWeight <= 0) return cameraDir;
            Vector3 sum = Vector3.zero; float total = 0;
            if (hasSun) { float w = Luma(sunRadiance) * sunHere;   // 她的脸不在窗格光里时，主光听屋里别的灯和相机键光的
                sum += sunDirection.normalized * w; total += w; }
            if (lamps != null && lampMix > 0)
            {
                Vector3 at = profile && profile.head ? profile.head.position : transform.position;
                foreach (var l in lamps)
                    if (l && l.intensity > 0 && l.gameObject.activeInHierarchy && l.type != LightType.Directional)   // 不看 enabled：FishView 只在 Render 期间开灯
                    { float w = Mathf.Sqrt(Reach(l, at, out var to) * lampMix); sum += to * w; total += w; }
            }
            if (total < 1e-4f || sum.sqrMagnitude < 1e-6f) return cameraDir;
            return Vector3.Slerp(cameraDir.normalized, sum.normalized, sceneWeight * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.02f, .6f, total)));   // 到 .25 就转完的话，清早太阳一露头，她身上的明暗线几分钟里扫过去
        }

        static class Id
        {
            public static readonly int SunDir = Shader.PropertyToID("_FishSunDir");
            public static readonly int LightDir = Shader.PropertyToID("_FishLightDir"), Sun = Shader.PropertyToID("_FishSun"),
                Sky = Shader.PropertyToID("_FishSky"), Floor = Shader.PropertyToID("_FishFloor"), FaceAnchor = Shader.PropertyToID("_FishFaceAnchor"),
                Crown = Shader.PropertyToID("_FishCrownPivot"), Lids = Shader.PropertyToID("_FishLids"), WorldMix = Shader.PropertyToID("_FishWorldMix"),
                LightMix = Shader.PropertyToID("_FishLightMix"), Shine = Shader.PropertyToID("_FishShine"), LutMix = Shader.PropertyToID("_FishLutMix"),
                InkWidth = Shader.PropertyToID("_FishInkWidth"), Seam = Shader.PropertyToID("_FishSeamLine"), Strand = Shader.PropertyToID("_FishStrandLine"),
                Skin = Shader.PropertyToID("_FishSkinWidth"), Contact = Shader.PropertyToID("_FishHairContact"), Brow = Shader.PropertyToID("_FishBrowVeil"),
                Flush = Shader.PropertyToID("_FishFlush"), Tight = Shader.PropertyToID("_FishTightLids"), Lip = Shader.PropertyToID("_FishLipOpacity"),
                Yaw = Shader.PropertyToID("_FishYaw"), SignedYaw = Shader.PropertyToID("_FishSignedYaw"), Lock = Shader.PropertyToID("_FishLockStrength"),
                Proof = Shader.PropertyToID("_FishGammaProof"), Lamp = Shader.PropertyToID("_FishLampMix"), BlendFix = Shader.PropertyToID("_FishBlendFix"),
                HairCap = Shader.PropertyToID("_FishHairCap"), Room = Shader.PropertyToID("_FishRoom"), RoomOn = Shader.PropertyToID("_FishRoomOn"), Fill = Shader.PropertyToID("_FishFill");
        }

        static readonly Vector4[] shPack = new Vector4[7];
        static void SetSH(int id, in SphericalHarmonicsL2 s)   // 排法同 unity_SHAr… / unity_SHBr… / unity_SHC
        {
            for (int c = 0; c < 3; c++) { shPack[c] = new Vector4(s[c, 3], s[c, 1], s[c, 2], s[c, 0] - s[c, 6]); shPack[3 + c] = new Vector4(s[c, 4], s[c, 5], s[c, 6] * 3, s[c, 7]); }
            shPack[6] = new Vector4(s[0, 8], s[1, 8], s[2, 8], 1); Shader.SetGlobalVectorArray(id, shPack);
        }
        float W(int i) => i < 0 ? 0 : face.face.GetBlendShapeWeight(i) * .01f;

        /// <summary>只写着色全局量（不动姿态和形态键）。每次 Render 前调用；两台相机先后渲染时各调一次。</summary>
        public void ApplyShading(Camera c)
        {
            PrepareRenderers();
            float yaw = profile ? profile.Yaw(c) : 0;
            Vector4 lids = Vector4.zero; float tight = 0, lipOpacity = 0;
            if (face && face.face)
            {
                if (lidL == -2)
                {
                    lidL = face.Index("Blink.L"); lidR = face.Index("Blink.R"); happy = face.Index("HappyEyes"); squeeze = face.Index("Squeeze");
                    for (int i = 0; i < 8; i++) lips[i] = face.Index(LipNames[i]);
                }
                float both = W(happy) + W(squeeze), opening = 0;
                for (int i = 0; i < 8; i++) opening += W(lips[i]);
                lipOpacity = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.025f, .22f, opening));
                lids = new Vector4(Mathf.Clamp01(W(lidL) + both), Mathf.Clamp01(W(lidR) + both), 0, 0);
                tight = W(squeeze);
            }
            Vector3 d = Key(c ? c.transform.TransformDirection(cameraKey) : cameraKey);
            if (d.sqrMagnitude < .0001f) d = Vector3.back;
            KeyDirection = d.normalized;
            Shader.SetGlobalVector(Id.LightDir, KeyDirection);
            Shader.SetGlobalVector(Id.SunDir, !hasSun ? KeyDirection : Vector3.Slerp(KeyDirection, sunDirection.normalized, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0, .35f, Luma(sunRadiance)))));   // 太阳刚出来时从主光方向慢慢转过去，不然 0 变成大于 0 那一帧她会突然换个样
            Shader.SetGlobalVector(Id.Lids, lids);
            Shader.SetGlobalFloat(Id.Flush, tasteFlush);
            Shader.SetGlobalFloat(Id.Tight, tight);
            Shader.SetGlobalFloat(Id.Lip, lipOpacity);
            if (profile && profile.head)
            {
                var pivot = profile.head.position;
                if (profile.head.parent) pivot += profile.CrownUp * (transform.TransformVector(Vector3.up).magnitude * .174f);
                Shader.SetGlobalVector(Id.Crown, new Vector4(pivot.x, pivot.y, pivot.z, 1));
            }
            Shader.SetGlobalFloat(Id.WorldMix, sceneWeight);
            Shader.SetGlobalVector(Id.Sun, hasSun && !noSun ? (Vector4)sunRadiance : Vector4.zero);   // SetGlobalVector：不做色彩空间转换，保持 Gamma 值
            Shader.SetGlobalVector(Id.Sky, (Vector4)sky);
            Shader.SetGlobalVector(Id.Floor, (Vector4)ground);
            Shader.SetGlobalFloat(Id.Lock, lockStrength);
            Shader.SetGlobalFloat(Id.LightMix, strength);
            Shader.SetGlobalFloat(Id.Yaw, Mathf.Abs(yaw));
            Shader.SetGlobalFloat(Id.SignedYaw, yaw);
            Shader.SetGlobalFloat(Id.Shine, glints);
            Shader.SetGlobalFloat(Id.InkWidth, outline);
            Shader.SetGlobalFloat(Id.Seam, groupLine);
            Shader.SetGlobalFloat(Id.Strand, strandLine);
            Shader.SetGlobalFloat(Id.Brow, browThroughHair);
            Shader.SetGlobalFloat(Id.Skin, jaw);
            Shader.SetGlobalFloat(Id.Contact, hairline);
            if (mouth) Shader.SetGlobalVector(Id.FaceAnchor, mouth.position);
            Shader.SetGlobalFloat(Id.LutMix, colorGrade);
            Shader.SetGlobalFloat(Id.Lamp, lampMix);
            Shader.SetGlobalFloat(Id.Proof, GammaProof ? 1 : 0);
            Shader.SetGlobalFloat(Id.BlendFix, gammaBlendFix ? 1 : 0);
            Shader.SetGlobalFloat(Id.HairCap, hairCap);
            Shader.SetGlobalFloat(Id.RoomOn, hasRoom ? 1 : 0); SetSH(Id.Room, room); SetSH(Id.Fill, fill);
        }
    }
}
