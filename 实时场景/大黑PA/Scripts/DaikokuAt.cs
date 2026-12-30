using System;
using System.Globalization;
using UnityEngine;

/// <summary>大黑PA 的测量入口，不属于 DaikokuPA 文件夹：测量包里放进 Assets 任意一处，正式包可以不带。
/// 启动时加 -daikokuAt 2026-12-29T20:59:50，页面就从那个时刻往下走（车、人、警车、情报板全跟着），别的页面不受影响。
/// 好用的时刻：22:01:20 夜里空场；20:52:00 夜里发车（22 秒）；17:32:00 黄昏发车；12:04:00 白天发车；20:59:55 封锁开头，车和人最多。</summary>
static class DaikokuAt
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Set()
    {
        var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, "-daikokuAt"); if (i < 0 || i + 1 >= a.Length) return;
        if (DateTime.TryParse(a[i + 1], CultureInfo.InvariantCulture, DateTimeStyles.None, out var t)) DaikokuPage.Shift = (t - DateTime.Now).TotalSeconds; else Debug.LogError("大黑PA：看不懂 -daikokuAt " + a[i + 1]);
    }
}
