using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace DaFeiYu
{
    /// <summary>
    /// 角色额外 Pass，方案 B1。排队、订阅 beginCameraRendering 都归测试台的 FishPasses 管，这里只提供两个 Pass：
    /// A BeforeRenderingOpaques：发片 ID → 全局 _FishLockID、_FishLockReady=1
    /// B AfterRenderingOpaques：一张 RendererList 带 7 个 LightMode，脸缘保护 → 轮廓 → 发组分隔 → 刘海接触线 → 发釉 → 眼睛 → 透眉，
    ///   最后 _FishLockReady=0。（以前是 3 个 RG Pass、8 张 RendererList；合并后 2 个 Pass、2 张）
    ///   顺序靠材质队列保证：脸 2000 → 服装、鲸尾 2010 → 头发 2020 → 眼睛 3005；同一件里按标签顺序。
    /// 页面开时 Attach(本页相机)，关时 Detach。
    /// </summary>
    [NoAutoStaticsCleanup]   // 域重载关着：静态状态由 ResetStatics 在进播放时清
    public static class FishCharPasses
    {
        [System.Flags] public enum Parts { None = 0, LockId = 1, Ink = 2, Eyes = 4, All = 7 }
        /// <summary>测开销用：关掉某些注入 Pass。</summary>
        public static Parts Enabled = Parts.All;

        static readonly HashSet<Camera> Cams = new HashSet<Camera>();
        static LockIdPass lockId; static InkPass ink;
        static readonly int LockIdTex = Shader.PropertyToID("_FishLockID");
        static readonly int LockReady = Shader.PropertyToID("_FishLockReady");

        public static void Attach(Camera c)
        {
            if (!c || !Cams.Add(c)) return;
            FishPasses.Add(c, lockId ??= new LockIdPass());
            FishPasses.Add(c, ink ??= new InkPass());
            Shader.SetGlobalFloat(LockReady, 0);
        }
        public static void Detach(Camera c)
        {
            if (!Cams.Remove(c)) return;
            FishPasses.Remove(c, lockId); FishPasses.Remove(c, ink);
        }
        public static bool IsAttached(Camera c) => Cams.Contains(c);

        /// <summary>辉叶关了域重载：退出播放后静态字段还在。进播放（和播放器启动）时把上一轮挂的 Pass 摘干净、复位。</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            foreach (var c in Cams) { FishPasses.Remove(c, lockId); FishPasses.Remove(c, ink); }
            Cams.Clear(); lockId = null; ink = null; Enabled = Parts.All;
            Shader.SetGlobalFloat(LockReady, 0);
        }

        static readonly List<ShaderTagId> LockTags = Tags("WhaleLockID");
        static readonly List<ShaderTagId> InkTags = Tags("WhaleProtect", "WhaleInk", "WhaleLockSep", "WhaleFringe", "WhaleGlaze");
        static readonly List<ShaderTagId> EyeTags = Tags("WhaleEyes", "WhaleBrow");
        static readonly List<ShaderTagId> AllTags = Tags("WhaleProtect", "WhaleInk", "WhaleLockSep", "WhaleFringe", "WhaleGlaze", "WhaleEyes", "WhaleBrow");
        static List<ShaderTagId> Tags(params string[] names) { var l = new List<ShaderTagId>(names.Length); foreach (var n in names) l.Add(new ShaderTagId(n)); return l; }

        static RendererListHandle List(RenderGraph rg, ContextContainer frame, List<ShaderTagId> tags)
        {
            var rd = frame.Get<UniversalRenderingData>(); var cd = frame.Get<UniversalCameraData>();
            var ds = RenderingUtils.CreateDrawingSettings(tags, rd, cd, frame.Get<UniversalLightData>(), SortingCriteria.CommonOpaque);
            return rg.CreateRendererList(new RendererListParams(rd.cullResults, ds, new FilteringSettings(RenderQueueRange.all, cd.camera.cullingMask)));
        }

        class Data { public RendererListHandle list; public bool draw; }

        sealed class LockIdPass : ScriptableRenderPass
        {
            public LockIdPass() { renderPassEvent = RenderPassEvent.BeforeRenderingOpaques; }
            public override void RecordRenderGraph(RenderGraph rg, ContextContainer frame)
            {
                if ((Enabled & Parts.LockId) == 0) return;
                var t = frame.Get<UniversalCameraData>().cameraTargetDescriptor;
                var color = rg.CreateTexture(new TextureDesc(t.width, t.height)
                {
                    format = GraphicsFormat.R8G8B8A8_UNorm, msaaSamples = MSAASamples.None, filterMode = FilterMode.Point,
                    wrapMode = TextureWrapMode.Clamp, clearBuffer = true, clearColor = Color.clear, name = "_FishLockID"
                });
                var depth = rg.CreateTexture(new TextureDesc(t.width, t.height)
                {
                    format = GraphicsFormat.D24_UNorm_S8_UInt, msaaSamples = MSAASamples.None, clearBuffer = true, name = "_FishLockDepth"
                });
                // 名字直接写字面量：发布版播放器里 ScriptableRenderPass.profilingSampler 是 null（测试台踩过）
                using var b = rg.AddRasterRenderPass<Data>("Fish LockID", out var d);
                d.list = List(rg, frame, LockTags);
                b.UseRendererList(d.list);
                b.SetRenderAttachment(color, 0, AccessFlags.Write);
                b.SetRenderAttachmentDepth(depth, AccessFlags.Write);
                b.SetGlobalTextureAfterPass(color, LockIdTex);
                b.AllowPassCulling(false);
                b.AllowGlobalStateModification(true);
                b.SetRenderFunc((Data p, RasterGraphContext c) => { c.cmd.DrawRendererList(p.list); c.cmd.SetGlobalFloat(LockReady, 1); });
            }
        }

        sealed class InkPass : ScriptableRenderPass
        {
            public InkPass() { renderPassEvent = RenderPassEvent.AfterRenderingOpaques; }
            public override void RecordRenderGraph(RenderGraph rg, ContextContainer frame)
            {
                var res = frame.Get<UniversalResourceData>();
                bool inkOn = (Enabled & Parts.Ink) != 0, eyesOn = (Enabled & Parts.Eyes) != 0;
                var tags = inkOn && eyesOn ? AllTags : inkOn ? InkTags : eyesOn ? EyeTags : null;
                using var b = rg.AddRasterRenderPass<Data>("Fish Ink+Eyes", out var d);
                d.draw = tags != null;
                if (d.draw) { d.list = List(rg, frame, tags); b.UseRendererList(d.list); }
                b.SetRenderAttachment(res.activeColorTexture, 0, AccessFlags.ReadWrite);
                b.SetRenderAttachmentDepth(res.activeDepthTexture, AccessFlags.ReadWrite);
                b.UseAllGlobalTextures(true);
                b.AllowPassCulling(false);
                b.AllowGlobalStateModification(true);
                b.SetRenderFunc((Data p, RasterGraphContext c) => { if (p.draw) c.cmd.DrawRendererList(p.list); c.cmd.SetGlobalFloat(LockReady, 0); });   // 总要排：它负责清标志
            }
        }
    }
}
