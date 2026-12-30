using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Player;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>把 Assets 里的实时场景做成文件夹（辉叶的 Content/实时场景/名字）。命令行：-executeMethod Packs.Run，环境变量 DO 是要做的事，逗号隔开：
/// 大黑PA、M_Xmas、肥鱼日和 = 做这个场景的文件夹；探针 = 打一个带着三个场景的测试程序（对照用，顺便编出 Burst 库）；空底座 = 只有底座和探针（先把三个场景文件夹移出工程）；空辉叶 = 真的辉叶窗口，名字叫辉叶试验，不推流。</summary>
public static class Packs
{
    static readonly (string name, string folder, bool burst)[] All = { ("大黑PA", "DaikokuPA", false), ("M_Xmas", "Xmas3D", false), ("肥鱼日和", "DaFeiYu3D", true) };
    static readonly string Out = Path.GetFullPath("../产物"); static string Dll => Path.GetFullPath("Temp/场景代码");
    public static void Run()
    {
        int bad = 0; foreach (var w in Environment.GetEnvironmentVariable("DO").Split(',')) try { var p = All.FirstOrDefault(a => a.name == w); if (p.name != null) Make(p.name, p.folder, p.burst); else if (w is "探针" or "空底座" or "空辉叶") Player(w); else throw new Exception("不认识 " + w); } catch (Exception e) { bad++; Debug.LogException(e); Debug.Log("PACK 失败 " + w); }
        EditorApplication.Exit(bad);
    }
    static void Make(string name, string folder, bool burst)
    {
        string src = "Assets/" + folder, res = src + "/Resources/", to = Path.Combine(Out, "实时场景", name), id = "live_" + folder.ToLowerInvariant();
        string[] Files(string d, string what) => Directory.GetFiles(d, what, SearchOption.AllDirectories).Select(f => f.Replace('\\', '/')).Where(f => !f.EndsWith(".meta") && !f.Contains("~/")).ToArray();
        var data = Files(res, "*"); var shaders = Files(src, "*.shader").Except(data).ToArray(); var names = data.Select(f => Path.ChangeExtension(f[res.Length..], null)).Concat(shaders.Select(f => "着色器/" + Path.GetFileName(f))).ToArray();
        const string Tmp = "Temp/场景素材"; Directory.CreateDirectory(Tmp);
        if (!BuildPipeline.BuildAssetBundles(Tmp, new[] { new AssetBundleBuild { assetBundleName = id, assetNames = data.Concat(shaders).ToArray(), addressableNames = names } }, BuildAssetBundleOptions.ChunkBasedCompression | BuildAssetBundleOptions.StrictMode, BuildTarget.StandaloneWindows64)) throw new Exception("素材没打成，原因在上面");
        if (!File.Exists(Dll + "/" + folder + ".dll")) { Directory.CreateDirectory(Dll); PlayerBuildInterface.CompilePlayerScripts(new ScriptCompilationSettings { target = BuildTarget.StandaloneWindows64, group = BuildTargetGroup.Standalone }, Dll); }
        if (Directory.Exists(to)) Directory.Delete(to, true); Directory.CreateDirectory(to); File.Copy(Tmp + "/" + id, to + "/场景.bundle"); File.Copy(Dll + "/" + folder + ".dll", to + "/场景.dll");
        foreach (var f in Directory.GetFiles(src + "/缩略图~", "*.jpg", SearchOption.AllDirectories)) { var t = Path.Combine(to, "缩略图", Path.GetRelativePath(src + "/缩略图~", f)); Directory.CreateDirectory(Path.GetDirectoryName(t)); File.Copy(f, t); }
        if (burst) { var f = Out + "/探针-private/辉叶试验_Data/Plugins/x86_64/lib_burst_generated.dll"; if (!File.Exists(f)) throw new Exception("先做「探针」，Burst 库从那里来"); File.Copy(f, to + "/场景_burst.dll"); }
        Debug.Log($"PACK {name}：{data.Length} 样素材，{shaders.Length} 个着色器，{Directory.GetFiles(to, "*", SearchOption.AllDirectories).Sum(f => new FileInfo(f).Length) / 1048576} MB");
    }
    static void Player(string what)
    {
        string scene = "Assets/App/Main.unity"; if (what != "空辉叶") { scene = "Assets/工坊/探针.unity"; var s = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); new GameObject("探针", typeof(Probe)); EditorSceneManager.SaveScene(s, scene); }
        PlayerSettings.companyName = "Huiye"; PlayerSettings.productName = "辉叶试验"; PlayerSettings.fullScreenMode = FullScreenMode.Windowed; PlayerSettings.resizableWindow = true; PlayerSettings.runInBackground = PlayerSettings.visibleInBackground = true; bool app = what == "空辉叶"; PlayerSettings.defaultScreenWidth = app ? 1440 : 320; PlayerSettings.defaultScreenHeight = app ? 900 : 160;
        var dir = Path.Combine(Out, what + "-private"); Directory.CreateDirectory(dir); var r = BuildPipeline.BuildPlayer(new[] { scene }, dir + "/辉叶试验.exe", BuildTarget.StandaloneWindows64, BuildOptions.None);
        Debug.Log($"PACK {what} {r.summary.result} {r.summary.totalSize / 1048576} MB {r.summary.totalErrors} errors"); if (r.summary.totalErrors > 0) throw new Exception(what);
    }
}
