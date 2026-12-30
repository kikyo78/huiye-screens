using System.IO;
using UnityEngine;

/// <summary>顶替 UnityEngine.Resources（全局命名空间里的名字先被找到，场景的代码照旧写 Resources.Load）。做成文件夹时从自己的 场景.bundle 读，内置时照旧读 Resources。每个实时场景各放一份，一字不改。
/// 着色器要写 Resources.Shader("名字")，不能写 Shader.Find：素材包里的着色器 Shader.Find 找不到。</summary>
static class Resources
{
    static AssetBundle B => LivePacks.Bundle(typeof(Resources).Assembly);
    public static T Load<T>(string path) where T : Object => B is { } b ? b.LoadAsset<T>(path) : UnityEngine.Resources.Load<T>(path);
    public static ResourceRequest LoadAsync(string path) => LoadAsync<Object>(path);
    public static ResourceRequest LoadAsync<T>(string path) where T : Object => B is { } b ? b.LoadAssetAsync<T>(path) : UnityEngine.Resources.LoadAsync<T>(path);
    public static void UnloadAsset(Object o) => UnityEngine.Resources.UnloadAsset(o);
    public static AsyncOperation UnloadUnusedAssets() => UnityEngine.Resources.UnloadUnusedAssets();
    public static Shader Shader(string name) { if (B is not { } b) return UnityEngine.Shader.Find(name); foreach (var s in b.LoadAllAssets<Shader>()) if (s.name == name) return s; Debug.LogError("场景.bundle 里没有着色器 " + name); return null; }
    /// <summary>列表里的小图：panel 是 水冷屏 或 侧屏。</summary>
    public static string Thumb(string panel, string file) => Path.Combine(LivePacks.Folder(typeof(Resources).Assembly) ?? PageList.Content, "缩略图", panel, file);
}
