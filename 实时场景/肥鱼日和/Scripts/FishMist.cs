using System;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

/// <summary>屋里的空气：薄雾、光柱、灯下和楼梯口的暖雾、尘埃。每次 Render 前 Set 一次，画在相机里面（透明物体之后），所以柔光、色调、弯屏展开都自动包含它。
/// 没有状态：雾和尘埃都是时刻的函数。amount = 0 时不挂 Pass、不要深度图、不画小图，和没有这个文件一样。
/// 光柱用的日光就是 FishRoom.hlsl 的 roomSun：先按（窗上位置，离窗多远）打成一张 256² 的小图，光柱和尘埃都从小图里取。窗洞多大、太阳在哪只认 FishLight.Trace，改 roomSun、改窗都不用动这里。</summary>
public sealed class FishMist : ScriptableRenderPass, IDisposable
{
    /// <summary>一间屋的数。长度 BU，浓度是每走 1 BU 积多少。</summary>
    [Serializable] public class Room
    {
        public Vector3 lo, hi, moteLo, moteHi, focus; public Color tint = Color.white;                 // 雾算到哪；尘埃在哪里飘；她不在时把哪里当对焦的地方；光柱再染一点颜色
        public float beam, fade, moon = 1;                     // 光柱多浓、离窗每 1 BU 淡多少、月光那一柱再乘多少
        public float streak = 1, sheet = .14f, rest = .04f, mid = .28f, front = .25f;                                   // 光柱里条纹的反差（0 = 照实平均）；最浓那一片多厚、别处剩几成；反差以多亮为中点；她身前剩几成
        public float noon = .42f;                              // 太阳高（仰角 ≥ 42°）时光柱剩几成；低（≤ 12°）时是 1；清早再加半成到五成
        public float dip;                                      // 13:00–15:00 光柱再收掉几成（那时左墙会被它盖白），两头慢慢接上
        public float haze, thick, behind, hazeLight;           // 薄雾最多盖住多少、整间屋、她身后再加、亮度（乘这里的环境光）
        public float win, winR;                                // 窗口那团天光
        public float lamp, stair; public Vector3 stairAt; public float stairR = .35f;
        public Vector3 signA, signB; public float signThin, signR = .2f;   // 墙上两块指示牌：前面的雾薄掉几成、多大一块
        public int motes, lampMotes, stairMotes, discs; public float moteSun, moteLamp, moteStair, moteTop, moteR = .0052f;
        public Vector4 far = new(.25f, 1.2f, 2.6f, 4.6f);      // 日光小图的四层各离窗多远（沿光线）：要盖住光从窗口走到落点的全程
    }
    public static Room Desk = new()
    {
        lo = new(0, 0, 0), hi = new(3.6f, 3.25f, 4.7f), moteLo = new(.05f, .06f, .12f), moteHi = new(2.75f, 2.1f, 3.5f),
        focus = new(1.683f, .278f, 1.159f), tint = new(1, .92f, .78f), beam = .70f, noon = .28f, dip = .8f, fade = .36f, moon = 1.5f, haze = 1, thick = .0045f, behind = .017f, hazeLight = .35f, win = .0015f, winR = .6f,
        lamp = .013f, stair = .0065f, stairAt = new(-.70f, 1.05f, .80f), signA = new(0, .80f, 1.30f), signB = new(0, .80f, 2.71f), signThin = .88f, signR = .27f, motes = 570, lampMotes = 90, stairMotes = 36, discs = 9, moteSun = 1.65f, moteLamp = .45f, moteStair = .30f
    };
    public static Room Kitchen = new()
    {
        lo = new(-3.1f, -.4f, -2.85f), hi = new(2.6f, 5.4f, 4.2f), moteLo = new(-.85f, .2f, -2.0f), moteHi = new(.85f, 5.2f, 3.2f),
        focus = new(0, 1, 1.9f), tint = new(1, .95f, .86f), beam = .11f, fade = .12f, sheet = .2f, rest = .06f, haze = .4f, thick = .006f, behind = .018f, hazeLight = .5f, win = 0, winR = 1,
        motes = 165, moteSun = .9f, moteTop = 3.3f, moteR = .0060f, far = new(2, 3.4f, 5, 7)
    };
    /// <summary>雾在几分之一的分辨率上算（测试时改成 1，拿来当标准答案）。</summary>
    public static int Down = 4; const int Gobo = 256; const double Period = 900;   // 尘埃 15 分钟走完一圈，折回来接得上

    /// <summary>省时：没有别人要深度图（桌上没热气）时，雾直接读相机自己那张 4 个采样的深度，不让 URP 为它整张多拷一遍。测试用：关掉就和以前一样。</summary>
    public static bool Direct = Use; const bool Use = true; bool direct;   // 要长期关掉就改 Use
    static readonly bool CanRead = SystemInfo.supportsMultisampledTextures != 0 && !(SystemInfo.supportsMultisampleResolveDepth && SystemInfo.supportsMultisampleResolveStencil);   // 和 URP 的 RenderingUtils.ShouldDepthAttachmentBindMS 同一个条件：只有这时相机的深度才能按采样读
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void ResetStatics() => Direct = Use;
    /// <summary>这台相机的深度能不能按采样读（4 个采样、没有被引擎自己合并过）。热气的半张深度（FishFx）也问它。</summary>
    public static bool Readable(Camera cam) => CanRead && cam.allowMSAA && cam.targetTexture && cam.targetTexture.antiAliasing == 4;
    /// <summary>测试用：上一次 Render 雾是不是直接读的。</summary>
    public bool Reading => direct;
    readonly Material mat; RenderTexture gobo; Camera on; int motes, lampN, stairN, discN;
    /// <summary>测试用：固定时刻（秒）；−1 = 真实时钟。</summary>
    public double fixedNow = -1;
    public int executed;
    /// <summary>测试用：只画雾和尘埃，底下的画面变黑。</summary>
    public bool only;
    public FishMist(Shader s) { mat = new Material(s) { hideFlags = HideFlags.DontSave }; renderPassEvent = RenderPassEvent.AfterRenderingTransparents; }
    public void Dispose() { Off(); if (gobo) { gobo.Release(); UnityEngine.Object.DestroyImmediate(gobo); } if (mat) UnityEngine.Object.DestroyImmediate(mat); gobo = null; }
    /// <summary>摘下来（页面关了、设成 0）。</summary>
    public void Off() { if (on) FishPasses.Remove(on, this); on = null; }

    static Vector4 V(Vector3 a, float w) => new(a.x, a.y, a.z, w); static Vector4 V(Color c, float k, float w) => new(c.r * k, c.g * k, c.b * k, w);
    /// <summary>每次 Render 前、FishLight.Push 之后调。amount 0…2；head：她的头（世界），不在就给 null。</summary>
    public void Set(Camera cam, bool isDesk, Transform room, FishLight light, in FishLight.State s, in SphericalHarmonicsL2 sh, Transform head, float amount)
    {
        if (amount <= .001f || !light) { if (on == cam) Off(); return; }
        if (on != cam) { if (on) FishPasses.Remove(on, this); FishPasses.Add(cam, this); on = cam; }
        direct = Direct && Readable(cam) && !cam.GetUniversalAdditionalCameraData().requiresDepthTexture && !FishPasses.Depth(cam, this);   // 有别人要整屏深度图时（热气没走半张深度）反正要拷一张，照旧用那张
        ConfigureInput(direct ? ScriptableRenderPassInput.None : ScriptableRenderPassInput.Depth); if (mat.IsKeywordEnabled("_AIR_DIRECT") != direct) { if (direct) mat.EnableKeyword("_AIR_DIRECT"); else mat.DisableKeyword("_AIR_DIRECT"); }
        var r = isDesk ? Desk : Kitchen; float k = amount, few = Mathf.Sqrt(Mathf.Min(amount, 1)) + .5f * Mathf.Max(amount - 1, 0);   // 雾按比例加；尘埃调小时先变少，调大时多一半
        // 日光小图
        light.Trace(isDesk, s.sunDir, out var tu, out var tv, out var tt, out var hole, out _); bool open = hole.z - hole.x > .05f && hole.w - hole.y > .05f;   // 位置 → 窗上的 u、v、走了多远；窗洞的左、下、右、上
        var to = Matrix4x4.identity; to.SetRow(0, tu); to.SetRow(1, tv); to.SetRow(2, tt); var from = to.inverse;   // 三条线求逆：（u，v，走了多远）→ 房间里的位置
        const float pad = .02f; mat.SetVector(I.Rect, open ? new Vector4(hole.x - pad, hole.y - pad, hole.z - hole.x + pad * 2, hole.w - hole.y + pad * 2) : new Vector4(0, 0, 1, 1)); mat.SetVector(I.FarId, r.far); mat.SetMatrix(I.FromWin, from);
        float p = Mathf.Max(s.sun.r, Mathf.Max(s.sun.g, s.sun.b)); bool sunny = p > .004f && open;
        if (sunny)
        {
            if (!gobo) { gobo = new RenderTexture(Gobo, Gobo, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear) { name = "大肥鱼 日光小图", useMipMap = true, autoGenerateMips = true, filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave }; gobo.Create(); }
            var a = RenderTexture.active; Graphics.Blit(null, gobo, mat, 0); RenderTexture.active = a;
        }
        mat.SetTexture(I.GoboId, sunny ? gobo : Texture2D.blackTexture);
        // 光柱：早晚浓、中午淡；月光另乘（很淡的蓝）。阴雨天 s.sun 自己已经收掉了
        float high = Mathf.Lerp(1, r.noon, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(12, 42, s.el))) * (s.moon ? 1 : 1 + .35f * Mathf.InverseLerp(9.5f, 7.5f, s.hour)), night = s.back.z, clear = 1 - .6f * s.cloud, beam = r.beam * k * high * clear * (s.moon ? r.moon : 1) * (1 - r.dip * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(12.5f, 13.2f, s.hour)) * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(16.2f, 14.8f, s.hour)));
        mat.SetVector(I.Beam, sunny ? V(s.sun * r.tint, beam, r.fade) : Vector4.zero);
        // 薄雾的颜色就是这里的环境光（烘焙层的 SH，昼夜、天气、台灯都在里面），所以不会比屋里亮
        var sit = room.TransformPoint(r.focus); float Far(Vector3 at) => cam.orthographic ? Vector3.Dot(at - cam.transform.position, cam.transform.forward) - cam.nearClipPlane + .25f : Vector3.Distance(cam.transform.position, at) + .6f; float near = head ? Mathf.Min(Far(head.position), Far(sit)) : Far(sit);   // 后发、尾巴在头后面半个身位，也算「她身前」，不然被雾盖住一层
        var amb = new Color(Mathf.Max(0, sh[0, 0]), Mathf.Max(0, sh[1, 0]), Mathf.Max(0, sh[2, 0])); float wet = 1 + .5f * s.cloud * (1 - night);
        mat.SetVector(I.Haze, V(amb, r.hazeLight, Mathf.Min(r.haze * Mathf.Max(k, 1), .9f))); double now = fixedNow >= 0 ? fixedNow : Time.unscaledTimeAsDouble; float turn = (float)(now % Period / Period);
        mat.SetVector(I.Thick, new Vector4(r.thick * k * wet, r.behind * k * wet, r.streak, turn * Mathf.PI * 2 * 12));
        mat.SetVector(I.Sheet, new Vector4(r.sheet, r.rest, r.mid, r.front)); mat.SetVector(I.Lo, V(r.lo, near)); mat.SetVector(I.Hi, V(r.hi, isDesk && s.sun.maxColorComponent > .2f && light.deskSun && light.deskSun.shadows != LightShadows.None ? light.deskSun.shadowStrength : 0));
        mat.SetVector(I.WinAt, from.MultiplyPoint3x4(new Vector3((hole.x + hole.z) * .5f, (hole.y + hole.w) * .5f, .02f))); mat.SetVector(I.Win, V(s.view, r.win * k * (1 - .5f * night), r.winR));
        // 台灯、楼梯口
        var lampC = isDesk && light.deskLamp && s.lamp > 1e-4f ? light.deskLamp.color.linear * s.lamp * light.T.lampPower : Color.clear; bool lampOn = lampC.maxColorComponent > 3e-4f;
        if (lampOn) { var l = light.deskLamp.transform; mat.SetVector(I.LampAt, V(room.InverseTransformPoint(l.position), .07f)); mat.SetVector(I.LampDir, V(room.InverseTransformDirection(l.forward), Mathf.Cos(light.deskLamp.spotAngle * .5f * Mathf.Deg2Rad))); }
        mat.SetVector(I.Lamp, lampOn ? V(lampC, r.lamp * k, 1) : Vector4.zero); mat.SetVector(I.DustLamp, V(lampC, r.moteLamp, 0)); mat.SetVector(I.LampBox, new Vector4(1.0f, 1.15f, 1.0f, 0));
        var hall = Color.Lerp(new Color(s.view.r, s.view.g, s.view.b) * .8f, new Color(light.T.hallNight[0], light.T.hallNight[1], light.T.hallNight[2]) * 2 * s.hall, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.15f, .6f, night))); bool stairOn = r.stair > 0;
        mat.SetVector(I.StairAt, V(r.stairAt, r.stairR)); mat.SetVector(I.Stair, stairOn ? V(hall, r.stair * k, 1) : Vector4.zero); mat.SetVector(I.DustStair, V(hall, r.moteStair, 0));
        // 尘埃
        motes = (int)(r.motes * few); lampN = lampOn ? (int)(r.lampMotes * few) : 0; stairN = stairOn ? (int)(r.stairMotes * few) : 0; discN = sunny || isDesk ? (int)(r.discs * few) : 0; bool led = !isDesk && s.led > .05f && !sunny; if (!sunny && !isDesk) motes = led ? motes / 2 : 0;   // 厨房夜里：灯带下面有几颗很暗的。书桌这一组一直在：太阳落了还有台灯照着它们，撤掉的话画面会一下子少一片
        mat.SetVector(I.DustTop, led ? V(amb, r.moteTop * s.led, r.hi.y) : Vector4.zero);
        mat.SetVector(I.Count, new Vector4(motes, motes + lampN, motes + lampN + stairN, motes + lampN + stairN + discN)); mat.SetVector(I.DustSun, V(s.sun, r.moteSun * (s.moon ? .5f : 1) * clear * Mathf.Lerp(.8f, 1.15f, k * .5f), 0));
        mat.SetVector(I.SignA, V(r.signA, r.signThin)); mat.SetVector(I.SignB, V(r.signB, 1 / (r.signR * r.signR))); mat.SetFloat(I.TimeId, turn); mat.SetFloat(I.Only, only ? 1 : 0); mat.SetVector(I.MoteLo, r.moteLo); mat.SetVector(I.MoteHi, r.moteHi); mat.SetVector(I.Head, head ? V(head.position, .34f) : new Vector4(0, -1e4f, 0, .01f)); mat.SetMatrix(I.ToWorld, room.localToWorldMatrix);
        float h = cam.targetTexture ? cam.targetTexture.height : cam.pixelHeight; mat.SetVector(I.Dust, new Vector4(r.moteR, near, .016f, cam.orthographic ? 2 * cam.orthographicSize / h : 2 / (cam.projectionMatrix.m11 * h)));
    }

    /// <summary>测试用：在台面（0）或拱门墙 / 厨房后墙（1）上铺一张图，R = roomSun（光斑），G = 光柱在这一点的值。两个应当一样（FishSetup 的 aircheck）。</summary>
    public void Foot(RenderTexture to, int plane) { mat.SetFloat(I.Plane, plane); var a = RenderTexture.active; Graphics.Blit(null, to, mat, 5); RenderTexture.active = a; }
    class Data { public Material m; public TextureHandle fog, near, depth; public int motes; public FishMist owner; }
    public override void RecordRenderGraph(RenderGraph rg, ContextContainer frame)
    {
        var res = frame.Get<UniversalResourceData>(); var t = frame.Get<UniversalCameraData>().cameraTargetDescriptor; int w = (t.width + Down - 1) / Down, h = (t.height + Down - 1) / Down; mat.SetVector(I.Size, new Vector4(w, h, 1f / w, 1f / h)); var depth = direct ? res.activeDepthTexture : res.cameraDepthTexture; if (!depth.IsValid()) return; int dust = motes + lampN + stairN + discN;
        TextureHandle T(GraphicsFormat f, string n) => rg.CreateTexture(new TextureDesc(w, h) { format = f, msaaSamples = MSAASamples.None, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = n });
        var fog = T(GraphicsFormat.R16G16B16A16_SFloat, "_AirFog0"); var near = T(GraphicsFormat.R32_SFloat, "_AirNear"); var soft = T(GraphicsFormat.R16G16B16A16_SFloat, "_AirFog");
        using (var b = rg.AddRasterRenderPass<Data>("Fish Air 走一遍", out var d))
        {
            d.m = mat; d.owner = this; d.depth = direct ? depth : TextureHandle.nullHandle; b.UseTexture(depth); if (res.mainShadowsTexture.IsValid()) b.UseTexture(res.mainShadowsTexture); b.SetRenderAttachment(fog, 0); b.SetRenderAttachment(near, 1); b.UseAllGlobalTextures(true); b.AllowPassCulling(false);
            b.SetRenderFunc(static (Data x, RasterGraphContext c) => { x.owner.executed++; if (x.depth.IsValid()) x.m.SetTexture(I.Deep, x.depth); c.cmd.DrawProcedural(Matrix4x4.identity, x.m, 1, MeshTopology.Triangles, 3); });
        }
        using (var b = rg.AddRasterRenderPass<Data>("Fish Air 抹平", out var d))
        {
            d.m = mat; d.fog = fog; d.near = near; b.UseTexture(fog); b.UseTexture(near); b.SetRenderAttachment(soft, 0); b.AllowPassCulling(false);
            b.SetRenderFunc(static (Data x, RasterGraphContext c) => { x.m.SetTexture(I.Fog0, x.fog); x.m.SetTexture(I.Near, x.near); c.cmd.DrawProcedural(Matrix4x4.identity, x.m, 2, MeshTopology.Triangles, 3); });
        }
        using (var b = rg.AddRasterRenderPass<Data>("Fish Air 盖上去 + 尘埃", out var d))
        {
            d.m = mat; d.fog = soft; d.near = near; d.motes = direct ? 0 : dust; b.UseTexture(soft); b.UseTexture(near); b.UseTexture(depth); if (res.mainShadowsTexture.IsValid()) b.UseTexture(res.mainShadowsTexture); b.UseAllGlobalTextures(true);
            b.SetRenderAttachment(res.activeColorTexture, 0, AccessFlags.ReadWrite); if (!direct) b.SetRenderAttachmentDepth(res.activeDepthTexture, AccessFlags.Read); b.AllowPassCulling(false);   // 同一张深度不能又读又挂着，所以直接读的时候尘埃单独一遍
            b.SetRenderFunc(static (Data x, RasterGraphContext c) => { x.m.SetTexture(I.Fog, x.fog); x.m.SetTexture(I.Near, x.near); c.cmd.DrawProcedural(Matrix4x4.identity, x.m, 3, MeshTopology.Triangles, 3); if (x.motes > 0) c.cmd.DrawProcedural(Matrix4x4.identity, x.m, 4, MeshTopology.Triangles, x.motes * 6); });
        }
        if (direct && dust > 0) using (var b = rg.AddRasterRenderPass<Data>("Fish Air 尘埃", out var d))
        {
            d.m = mat; d.motes = dust; if (res.mainShadowsTexture.IsValid()) b.UseTexture(res.mainShadowsTexture); b.UseAllGlobalTextures(true);
            b.SetRenderAttachment(res.activeColorTexture, 0, AccessFlags.ReadWrite); b.SetRenderAttachmentDepth(res.activeDepthTexture, AccessFlags.Read); b.AllowPassCulling(false);
            b.SetRenderFunc(static (Data x, RasterGraphContext c) => c.cmd.DrawProcedural(Matrix4x4.identity, x.m, 4, MeshTopology.Triangles, x.motes * 6));
        }
    }
    static class I
    {
        static int Id(string s) => Shader.PropertyToID(s);
        public static readonly int Rect = Id("_AirRect"), FarId = Id("_AirFar"), FromWin = Id("_AirFromWin"), GoboId = Id("_AirGobo"), Fog = Id("_AirFog"), Fog0 = Id("_AirFog0"), Near = Id("_AirNear"), Deep = Id("_AirDeep"), Size = Id("_AirSize"), Lo = Id("_AirLo"), Hi = Id("_AirHi"), Beam = Id("_AirBeam"), Haze = Id("_AirHaze"), Thick = Id("_AirThick"), Sheet = Id("_AirSheet"), Win = Id("_AirWin"), WinAt = Id("_AirWinAt"),
            LampAt = Id("_AirLampAt"), LampDir = Id("_AirLampDir"), Lamp = Id("_AirLamp"), StairAt = Id("_AirStairAt"), Stair = Id("_AirStair"), Head = Id("_AirHead"), SignA = Id("_AirSignA"), SignB = Id("_AirSignB"), Dust = Id("_AirDust"), Count = Id("_AirCount"), DustSun = Id("_AirDustSun"), DustLamp = Id("_AirDustLamp"), DustStair = Id("_AirDustStair"), DustTop = Id("_AirDustTop"), LampBox = Id("_AirLampBox"), TimeId = Id("_AirTime"), Only = Id("_AirOnly"), Plane = Id("_AirPlane"), MoteLo = Id("_AirMoteLo"), MoteHi = Id("_AirMoteHi"), ToWorld = Id("_AirToWorld");
    }
}
