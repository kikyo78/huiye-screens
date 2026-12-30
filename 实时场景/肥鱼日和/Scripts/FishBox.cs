using Unity.Jobs;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>两个页面（书桌、厨房）共用的一个世界、一个大肥鱼（照 XmasBox）。按屏引用计数；最后一个页面关掉后保留 KeepSeconds 秒再销毁。
/// 开页分步做，每帧只做一点，别卡住推流（D20）：异步加载预制体和 PSO 清单 → 异步实例化 → 分帧编 PSO（工作线程）、同时分帧编要用的 C# 方法（FishJit，主线程，每帧几毫秒）→ 幕后把两块屏各画几遍，一帧一步 → 上屏。没好之前画占位。
/// 每帧只 Tick 一次（两个页面谁先画谁 Tick）。</summary>
public static class FishBox
{
    public const float KeepSeconds = 180; const int PsoPerFrame = 16; const double JitMs = 8;
    /// <summary>PSO 清单（Resources/FishPSO.graphicsstate）：播放器跑 -fishTrace 录出来的，换着色器、换 URP 设置、搬进辉叶以后都要重录；没有它也能跑，只是第一次开页会卡。</summary>
    public const string PsoName = "FishPSO";
    static GameObject box; static ResourceRequest loading, loadingPso; static AsyncInstantiateOperation<GameObject> making; static GraphicsStateCollection pso; static JobHandle psoJob;
    static int onDesk, onKitchen, step = -1, tickFrame = -1; static double dieAt = -1; static bool ready;
    public static FishView View { get; private set; }
    /// <summary>可以上屏了（加载完、预热过）。没好之前两个页面都画占位。</summary>
    public static bool Ready => View && ready;
    /// <summary>现在在做哪一步（测试、日志用）。</summary>
    public static string Stage { get; private set; } = "";
    /// <summary>测试用：不用 PSO 清单，量「没预热」时有多卡。</summary>
    public static bool SkipPso, SkipJit;
    // 辉叶关了域重载：进播放模式时静态字段不会自己清（S5）。上一轮的物体已经随场景没了，只清引用
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { box = null; loading = loadingPso = null; making = null; pso = null; psoJob = default; View = null; onDesk = onKitchen = 0; step = tickFrame = -1; dieAt = -1; ready = SkipPso = SkipJit = false; Stage = ""; }
    public static void Acquire(Panel p)
    {
        if (p == Panel.Side) onKitchen++; else onDesk++;
        dieAt = -1; FishPasses.Hook();
        if (!box && loading == null && making == null) { loading = Resources.LoadAsync<GameObject>("FishBox"); if (!pso && !SkipPso) loadingPso = Resources.LoadAsync<GraphicsStateCollection>(PsoName); }
        Want();
    }
    public static void Release(Panel p)
    {
        if (p == Panel.Side) onKitchen = Mathf.Max(0, onKitchen - 1); else onDesk = Mathf.Max(0, onDesk - 1);
        Want(); if (onDesk + onKitchen == 0) { dieAt = Time.unscaledTimeAsDouble + KeepSeconds; FishPasses.Unhook(); }
    }
    /// <summary>哪台相机要画：书桌页开着画眼睛；厨房页开着且副屏竖放画厨房（D3；副屏开着页面时也可能转横竖，所以每帧都看一次）。不要的那台释放目标。</summary>
    static void Want()
    {
        if (!View) return;
        View.wantDesk = onDesk > 0; View.wantKitchen = onKitchen > 0 && !PageList.SideWide;
        if (!ready) return;   // 幕后预热两块屏都要画
        if (!View.wantDesk) View.FreeDesk(); if (!View.wantKitchen) View.FreeKitchen();
    }
    /// <summary>每帧一次，两个页面谁先画谁触发：没好就推进一步；好了以后 FishBrain → 她（FishView.TickHer）→ FishLight → FishTune（B、L 路接上）。
    /// 她的 Tick 只在这里调，Page.Draw 里不要再调。</summary>
    public static void Tick()
    {
        if (tickFrame == Time.frameCount) return; tickFrame = Time.frameCount;
        if (!ready) { Advance(); Want(); }
        if (ready) View.TickHer(Time.deltaTime); FishTune.Tick();
    }
    /// <summary>开页的一步。每帧最多做一件重活。</summary>
    static void Advance()
    {
        if (loading != null)
        {
            Stage = "加载"; if (!loading.isDone || loadingPso != null && !loadingPso.isDone) return;
            var pf = loading.asset as GameObject; if (loadingPso != null) pso = loadingPso.asset as GraphicsStateCollection; loading = loadingPso = null;
            if (!pf) { Debug.LogError("FishBox: Resources/FishBox.prefab 不在（FishSetup.Build 生成）"); return; }
            making = Object.InstantiateAsync(pf); return;
        }
        if (making != null)
        {
            Stage = "实例化"; if (!making.isDone) return; box = making.Result[0]; box.name = "FishBox"; making = null; View = box.GetComponent<FishView>(); FishTune.I.Apply(View); step = 0; return;
        }
        if (!View) return;
        bool more = !SkipJit && FishJit.Step(JitMs);
        if (pso && !pso.isWarmedUp) { more = true; if (psoJob.IsCompleted) { psoJob.Complete(); if (!pso.isWarmedUp) { psoJob = pso.WarmUpProgressively(PsoPerFrame); JobHandle.ScheduleBatchedJobs(); } } }
        if (more) { Stage = "编 PSO 和方法"; return; }
        Stage = "幕后预热 " + step; if (View.Prewarm(step++)) return;
        ready = true; Stage = "上屏"; View.Fresh();
    }
    /// <summary>没有页面在画时由 FishView.Update 调：到点销毁。</summary>
    public static void Idle() { if (dieAt > 0 && Time.unscaledTimeAsDouble > dieAt && onDesk + onKitchen == 0) Destroy(); }
    static void Destroy()
    {
        FishLife.Drop(); if (box) { box.SetActive(false); Object.Destroy(box); Resources.UnloadUnusedAssets(); }   // UnloadUnusedAssets 会卡主线程一下，两块屏的推流跟着停一拍；只在关页 3 分钟后发生一次
        box = null; View = null; ready = false; step = -1; dieAt = -1; FishTune.Tick(true);
    }
    /// <summary>辉叶启动、还没推流时调一次：方法编好、PSO 编好、URP 空跑一遍，第一次开页就不卡了。一口气做完，主线程会停一两秒，所以开始推流以后别再调。不调也能跑。</summary>
    public static void WarmUp()
    {
        var w = System.Diagnostics.Stopwatch.StartNew(); while (FishJit.Step(1000)) { } double a = w.Elapsed.TotalMilliseconds;
        if (!pso && !SkipPso) pso = Resources.Load<GraphicsStateCollection>(PsoName); if (pso && !pso.isWarmedUp) pso.WarmUp().Complete(); double b = w.Elapsed.TotalMilliseconds;
        var rt = new RenderTexture(64, 64, 24, RenderTextureFormat.ARGBHalf) { antiAliasing = 4 }; var c = new GameObject("FishWarmUp").AddComponent<Camera>(); c.enabled = false; c.cullingMask = 0; c.targetTexture = rt; c.Render(); c.targetTexture = null; Object.DestroyImmediate(c.gameObject); rt.Release(); Object.DestroyImmediate(rt);
        Debug.Log($"大肥鱼预热：方法 {a:F0} ms，PSO {b - a:F0} ms，空跑一次 URP {w.Elapsed.TotalMilliseconds - b:F0} ms");
    }
    public static void DrawDesk(RenderTexture screen) { Tick(); if (Ready) View.DrawDesk(screen); else FishView.Copy(null, screen); }
    public static void DrawKitchen(RenderTexture screen) { Tick(); if (Ready) View.DrawKitchen(screen); else FishView.Copy(null, screen); }
    /// <summary>设置改了：写盘、下发；两块屏都在下一个额度点重画（不绕过限帧：每秒最多 15 次，或者页面自己更高的帧率；所以最长等约 67 毫秒）。</summary>
    /// hand：手正在哪一页上拖，那块屏这几秒按 30 帧画（FishView.Hand）。
    public static void Changed(Panel? hand = null) { FishTune.Changed(); if (View) { FishTune.I.Apply(View); View.Dirty(); if (hand != null) View.Hand(hand == Panel.Cooler); } }
}
