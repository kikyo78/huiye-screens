using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEngine;

/// <summary>把开页要用的 C# 方法提前编好（Mono 是用到才编）。进程里第一次跑 URP 相机时，光编 URP 自己的代码就要在主线程上卡 200 多毫秒（剖析见 Shots/open_profile.txt），
/// 正式版辉叶平时没有 URP 相机，这一下会落在第一个开的页面上。这里照清单每帧编几毫秒，摊开做。
/// 清单 Resources/FishJit.txt 由播放器 -fishTrace 录（Record）：换 URP 版本、改代码以后重录；对不上的条目直接跳过，没有清单也能跑。
/// 用 GetFunctionPointer 触发编译：Mono 的 RuntimeHelpers.PrepareMethod 是空的，什么都不做。
/// 只能在主线程做：编译一个方法会顺带跑它那个类的静态构造函数，里面常调只许主线程用的 Unity 接口，在别的线程上抛一次异常，这个类在整个进程里就废了。</summary>
public static class FishJit
{
    public const string ListName = "FishJit"; const BindingFlags All = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly;
    static string[] types; static int at; static bool done; static List<MethodBase> queue = new(); static Dictionary<string, Assembly> asm;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void ResetStatics() { types = null; at = 0; done = false; queue = new(); asm = null; }   // 辉叶关了域重载（S5）
    /// <summary>编最多 ms 毫秒，返回还有没有剩下的。一个进程只需要做一次。</summary>
    public static bool Step(double ms)
    {
        if (done) return false; var w = Stopwatch.StartNew();
        if (types == null) { var t = Resources.Load<TextAsset>(ListName); types = t ? t.text.Split('\n') : Array.Empty<string>(); asm = new(); foreach (var a in AppDomain.CurrentDomain.GetAssemblies()) asm[LivePacks.NameOf(a)] = a; asm["Assembly-CSharp"] = typeof(FishJit).Assembly; }
        while (w.Elapsed.TotalMilliseconds < ms)
        {
            if (queue.Count > 0) { var m = queue[^1]; queue.RemoveAt(queue.Count - 1); try { m.MethodHandle.GetFunctionPointer(); } catch { } continue; }
            if (at >= types.Length) { done = true; types = null; asm = null; return false; }
            var f = types[at++].TrimEnd('\r').Split('\t'); if (f.Length < 3 || !asm.TryGetValue(f[0], out var a)) continue; var ty = a.GetType(f[1], false); if (ty == null) continue;   // 一行一个类：程序集、类名、方法签名……
            var want = new HashSet<string>(f.Skip(2)); foreach (var m in Methods(ty)) if (want.Contains(m.ToString())) queue.Add(m);
        }
        return true;
    }
    static IEnumerable<MethodBase> Methods(Type t) => t.GetMethods(All).Cast<MethodBase>().Concat(t.GetConstructors(All)).Where(m => !m.IsAbstract && !m.ContainsGenericParameters && (m.GetMethodImplementationFlags() & (MethodImplAttributes.InternalCall | MethodImplAttributes.Runtime)) == 0 && (m.Attributes & MethodAttributes.PinvokeImpl) == 0);
    /// <summary>录清单：开过页、各种样子都画过以后调。逐个方法要求编译，已经编过的马上返回，没编过的要花几十微秒以上，靠这个分出哪些真的用到了。会把没用到的也编一遍，所以只在录的时候跑，跑完就退出。</summary>
    public static (string list, int used, int all) Record()
    {
        var sb = new StringBuilder(); int used = 0, n = 0; foreach (var a in AppDomain.CurrentDomain.GetAssemblies())
        {
            string an = LivePacks.NameOf(a); if (!(an is "Assembly-CSharp" or "DaFeiYu3D" or "UnityEngine.CoreModule" or "UnityEngine.AnimationModule" || an.StartsWith("Unity.RenderPipelines", StringComparison.Ordinal) || an is "Unity.Collections" or "Unity.Mathematics")) continue;
            Type[] ts; try { ts = a.GetTypes(); } catch (ReflectionTypeLoadException e) { ts = e.Types.Where(t => t != null).ToArray(); }
            foreach (var t in ts)
            {
                if (t.ContainsGenericParameters || an == "Assembly-CSharp" && t.Name.Contains("Probe")) continue; var hit = new List<string>(); MethodBase[] ms; try { ms = Methods(t).ToArray(); } catch { continue; }
                foreach (var m in ms) { n++; try { var h = m.MethodHandle; long t0 = Stopwatch.GetTimestamp(); h.GetFunctionPointer(); long t1 = Stopwatch.GetTimestamp(); h.GetFunctionPointer(); long t2 = Stopwatch.GetTimestamp(); double us = 1e6 / Stopwatch.Frequency; if ((t1 - t0) * us < 3 * (t2 - t1) * us + 6) hit.Add(m.ToString()); } catch { } }
                if (hit.Count > 0) { used += hit.Count; sb.Append(an).Append('\t').Append(t.FullName).Append('\t').Append(string.Join("\t", hit.Distinct())).Append('\n'); }
            }
        }
        return (sb.ToString(), used, n);
    }
}
