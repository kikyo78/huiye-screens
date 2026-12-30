using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

/// <summary>D7 方案 B1：在 beginCameraRendering 里只给本页相机 EnqueuePass，用 RenderGraph 光栅 Pass 画在相机自己的颜色 / 深度 / 模板附件上。
/// 不建 Renderer Feature 资产，不改 PC_RPAsset / PC_Renderer。角色往这里挂轮廓、分隔线、刘海等 Pass。</summary>
public static class FishPasses
{
    static readonly Dictionary<Camera, List<ScriptableRenderPass>> map = new();
    static bool hooked;
    /// <summary>一共排过多少个 Pass（测试用：每次 Render 加几个，就知道有没有重复订阅、重复挂）。</summary>
    public static int Enqueued;
    // S5：第一次 Acquire 时订阅，最后一次 Release、销毁、域重载时退订。辉叶关了域重载，进播放模式时静态字段不会自己清，所以在 SubsystemRegistration 里清一遍
    public static void Hook() { if (hooked) return; RenderPipelineManager.beginCameraRendering += Begin; hooked = true; }
    public static void Unhook() { if (!hooked) return; RenderPipelineManager.beginCameraRendering -= Begin; hooked = false; }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void ResetStatics() { Unhook(); map.Clear(); Enqueued = 0; }
#if UNITY_EDITOR
    [UnityEditor.InitializeOnLoadMethod] static void OnReload() => UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += ResetStatics;
#endif
    public static void Add(Camera cam, ScriptableRenderPass p)
    {
        if (!map.TryGetValue(cam, out var l)) map[cam] = l = new List<ScriptableRenderPass>();
        if (!l.Contains(p)) l.Add(p);
    }
    public static void Remove(Camera cam, ScriptableRenderPass p) { if (map.TryGetValue(cam, out var l) && l.Remove(p) && l.Count == 0) map.Remove(cam); }   // 摘空了就不留这台相机
    public static void Clear(Camera cam) => map.Remove(cam);
    /// <summary>这台相机上除了 me，还有没有别的 Pass 要深度图。</summary>
    public static bool Depth(Camera cam, ScriptableRenderPass me) { if (map.TryGetValue(cam, out var l)) foreach (var p in l) if (p != me && (p.input & ScriptableRenderPassInput.Depth) != 0) return true; return false; }
    static void Begin(ScriptableRenderContext ctx, Camera cam)
    {
        if (!map.TryGetValue(cam, out var l) || l.Count == 0) return;   // 不是本页相机直接返回（S5）；List 的 foreach 不分配
        var r = cam.GetUniversalAdditionalCameraData().scriptableRenderer; foreach (var p in l) { r.EnqueuePass(p); Enqueued++; }   // 队列到本次渲染结束才清空（ScriptableRenderer.cs:1248）
    }
}

/// <summary>省时第 3 条：解析好的相机颜色直接拷进 to（1 个采样、没有深度），不再先写进 4×MSAA 的相机目标、再解析一遍。相机的目标换成一个同尺寸的空壳，只给 URP 看大小和采样数。</summary>
public sealed class FishCopyOut : ScriptableRenderPass
{
    readonly RTHandle to; Camera on;
    public FishCopyOut(RenderTexture pic) { to = RTHandles.Alloc(pic); renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing; requiresIntermediateTexture = true; }
    /// <summary>每次 Render 前挂一遍（重复挂没有代价）：域重载关着时登记表会被清空，漏挂就是黑屏。</summary>
    public void On(Camera cam) { on = cam; FishPasses.Add(cam, this); }
    public void Off() { if (on is not null) FishPasses.Remove(on, this); to.Release(); }   // to 只是包了一层，图由 FishView 自己放
    public override void RecordRenderGraph(RenderGraph rg, ContextContainer frame)
    {
        var res = frame.Get<UniversalResourceData>(); rg.AddBlitPass(res.activeColorTexture, rg.ImportTexture(to), Vector2.one, Vector2.zero, filterMode: RenderGraphUtils.BlitFilterMode.ClampNearest, passName: "Fish 拷出"); res.SwitchActiveTexturesToBackbuffer();   // 告诉 URP 最后那一步已经做过了
    }
}

/// <summary>画在相机当前颜色 + 深度模板附件上的一个光栅 Pass：一组 (渲染器, 子网格) 用指定材质的某个 Pass 重画（蒙皮件也行），
/// 或者一个全屏三角形（顶点着色器按 SV_VertexID 生成）。深度只读（测试、模板判断），颜色读写（可混合）。</summary>
public class FishDrawPass : ScriptableRenderPass
{
    public Material material; public int shaderPass; public bool fullscreen; public readonly List<(Renderer r, int sub)> draws = new();
    public int executed;   // 测试用：这次渲染里 render func 跑过几次
    class Data { public Material m; public int pass; public bool full; public List<(Renderer r, int sub)> draws; public FishDrawPass owner; }
    readonly string label;   // 自己存名字：发布包里 profilingSampler 不可靠（测试台播放器里 RecordRenderGraph 在这里空引用）
    public FishDrawPass(string name, RenderPassEvent at) { label = name; renderPassEvent = at; }
    public override void RecordRenderGraph(RenderGraph rg, ContextContainer frameData)
    {
        if (!material) return;
        var res = frameData.Get<UniversalResourceData>();
        using var b = rg.AddRasterRenderPass<Data>(label, out var d);
        d.m = material; d.pass = shaderPass; d.full = fullscreen; d.draws = draws; d.owner = this;
        b.SetRenderAttachment(res.activeColorTexture, 0, AccessFlags.ReadWrite);
        b.SetRenderAttachmentDepth(res.activeDepthTexture, AccessFlags.Read);
        b.AllowPassCulling(false);
        b.SetRenderFunc((Data x, RasterGraphContext c) =>
        {
            x.owner.executed++;
            if (x.full) c.cmd.DrawProcedural(Matrix4x4.identity, x.m, x.pass, MeshTopology.Triangles, 3);
            else foreach (var (r, s) in x.draws) if (r) c.cmd.DrawRenderer(r, x.m, s, x.pass);
        });
    }
}
