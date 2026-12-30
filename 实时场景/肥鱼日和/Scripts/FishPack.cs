using System.IO;
using Unity.Burst;
using UnityEngine;

/// <summary>做成文件夹时，裙子和荷叶边的 Burst 代码在自己的 场景_burst.dll 里，用之前要先登记。没登记也能跑，只是走慢的 C#。</summary>
static class FishPack
{
    /// <summary>登记成了没有；内置时没有这一步。</summary>
    public static bool Burst;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Load()
    {
        var d = LivePacks.Folder(typeof(FishPack).Assembly); if (d == null || Application.isEditor) return;
        var f = Path.Combine(d, "场景_burst.dll"); Burst = BurstRuntime.LoadAdditionalLibrary(f); if (!Burst) Debug.LogError("大肥鱼：Burst 库没登记上 " + f);
    }
}
