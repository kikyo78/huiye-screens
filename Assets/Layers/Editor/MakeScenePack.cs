using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>Makes a scene pack from a folder of layer pictures (see 做场景包.md): packs them small for the graphics card, draws the previews and writes one file to pass on. The program itself is not changed.</summary>
public static class MakeScenePack
{
    const string Temp = "Assets/ScenePackTemp"; static readonly (string key, string folder, int w, int h)[] Parts = { ("cooler", "水冷屏", 2240, 1080), ("side", "副屏竖放", 480, 1920), ("sideWide", "副屏横放", 1920, 480) };

    [MenuItem("雨林图书馆/做场景包…")]
    public static void Choose() { var d = EditorUtility.OpenFolderPanel("选场景的文件夹（里面有 scene.json）", "Scenes~", ""); if (d == "") return; try { EditorUtility.DisplayDialog("做好了", Make(d), "好"); } catch (Exception e) { Debug.LogException(e); EditorUtility.DisplayDialog("没有做成", e.Message, "好"); } }

    /// <summary>Returns the file to pass on. The pack is also put into the program's own content.</summary>
    public static string Make(string src)
    {
        var json = Path.Combine(src, "scene.json"); if (!File.Exists(json)) throw new Exception("没有 scene.json：" + src); var info = JsonUtility.FromJson<SceneInfo>(File.ReadAllText(json)); info.format = new[] { info.cooler, info.side, info.sideWide }.Any(q => q.suns.Length > 1) || info.looks.Any(k => k.coolerCell % 1 != 0 || k.sideCell % 1 != 0) ? 2 : 1; if (info.name == "") info.name = Path.GetFileName(src.TrimEnd('/', '\\')); if (info.looks.Length == 0) info.looks = new[] { new SceneInfo.Look() };   // format 1: older programs can open it too
        foreach (var c in Path.GetInvalidFileNameChars()) if (info.name.Contains(c)) throw new Exception("场景名字里不能有 " + c); string home = Path.Combine(ScenePacks.Root, info.name), to = Path.GetFullPath("Temp/ScenePackNew/" + info.name), old = Path.GetFullPath("Temp/ScenePackOld"); var parts = new List<string>();
        AssetDatabase.DeleteAsset(Temp); AssetDatabase.CreateFolder("Assets", "ScenePackTemp"); try
        {
            foreach (var (key, folder, w, h) in Parts)
            {
                var d = Path.Combine(src, folder); if (!Directory.Exists(d) || Directory.GetFiles(d, "*.png").Length == 0) continue; var p = key == "cooler" ? info.cooler : key == "side" ? info.side : info.sideWide;
                var l = Path.Combine(d, "layout.json"); if (File.Exists(l)) JsonUtility.FromJsonOverwrite(File.ReadAllText(l), p);   // what the Blender script found out, such as the place of the clock
                int sets = Directory.GetFiles(d, "*.png").Count(f => System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileNameWithoutExtension(f), @"^room_[sS]\d$"));
                if (p.suns.Length > 4 || p.suns.Length > 1 && p.suns.Length != sets) throw new Exception(folder + "：suns 写了 " + p.suns.Length + " 个时刻，但有 " + sets + " 套 room_S0…（最多 4 套）");
                if (Directory.GetFiles(d, "*.png").Any(f => System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileNameWithoutExtension(f), @"_[kK]$"))) { if (p.top.Length is > 1 and < 6) throw new Exception(folder + "：有台灯层 *_K，top 要写 6 个数（S D P N W K），现在只有 " + p.top.Length + " 个"); info.format = 2; }   // K: lamps on the desks apart from the hanging lamps; programs before 0.2.0 would light them with nothing
                AssetDatabase.CreateFolder(Temp, key); Pictures(d, Temp + "/" + key + "/", p.top); parts.Add(key);
            }
            if (parts.Count == 0) throw new Exception("没有图层：把 PNG 放进“水冷屏”“副屏竖放”或“副屏横放”文件夹"); info.parts = parts.ToArray();
            foreach (var f in Directory.GetFiles(src).Where(f => Path.GetExtension(f) is ".shader" or ".hlsl")) File.Copy(f, Temp + "/" + Path.GetFileName(f), true); AssetDatabase.SaveAssets(); AssetDatabase.Refresh();
            foreach (var g in AssetDatabase.FindAssets("t:Shader", new[] { Temp })) { var s = AssetDatabase.LoadAssetAtPath<Shader>(AssetDatabase.GUIDToAssetPath(g)); if (ShaderUtil.ShaderHasError(s)) throw new Exception("画面代码有错：" + string.Join("；", ShaderUtil.GetShaderMessages(s).Select(m => m.file + " " + m.line + ": " + m.message))); }

            var names = AssetDatabase.FindAssets("", new[] { Temp }).Select(AssetDatabase.GUIDToAssetPath).Where(f => Path.GetExtension(f) is ".asset" or ".shader").Distinct().ToArray(); var id = "scene_" + Hash128.Compute(info.name); const string Out = "Temp/ScenePack"; Directory.CreateDirectory(Out);
            if (!BuildPipeline.BuildAssetBundles(Out, new[] { new AssetBundleBuild { assetBundleName = id, assetNames = names } }, BuildAssetBundleOptions.ChunkBasedCompression | BuildAssetBundleOptions.ForceRebuildAssetBundle | BuildAssetBundleOptions.StrictMode, BuildTarget.StandaloneWindows64)) throw new Exception("打包没有成功，原因在 Console 里");
            if (Directory.Exists(to)) Directory.Delete(to, true); Directory.CreateDirectory(to); File.Copy(Out + "/" + id, Path.Combine(to, "layers.pack"), true);
        } finally { AssetDatabase.DeleteAsset(Temp); }
        File.WriteAllText(Path.Combine(to, "scene.json"), JsonUtility.ToJson(info, true)); foreach (var n in new[] { "HUD", "字体" }) Copy(Path.Combine(src, n), Path.Combine(to, n));
        Previews(to, info); var file = Path.GetFullPath("Build/场景包/" + info.name + ".huiye"); Directory.CreateDirectory(Path.GetDirectoryName(file)); File.Delete(file);
        using (var z = System.IO.Compression.ZipFile.Open(file, System.IO.Compression.ZipArchiveMode.Create)) foreach (var f in Directory.GetFiles(to, "*", SearchOption.AllDirectories).Where(f => !f.EndsWith(".meta"))) System.IO.Compression.ZipFileExtensions.CreateEntryFromFile(z, f, Path.GetRelativePath(to, f).Replace('\\', '/'), f.EndsWith(".pack") ? System.IO.Compression.CompressionLevel.NoCompression : System.IO.Compression.CompressionLevel.Optimal);
        if (Directory.Exists(old)) Directory.Delete(old, true); Directory.CreateDirectory(ScenePacks.Root); if (Directory.Exists(home)) Directory.Move(home, old); Directory.Move(to, home);   // only now, when all is done, it takes the place of the last one
        AssetDatabase.Refresh(); Debug.Log("SCENE PACK " + file + " " + new FileInfo(file).Length / 1048576 + " MB"); return file;
    }
    static void Copy(string from, string to) { if (!Directory.Exists(from)) return; foreach (var f in Directory.GetFiles(from, "*", SearchOption.AllDirectories)) { var t = Path.Combine(to, Path.GetRelativePath(from, f)); Directory.CreateDirectory(Path.GetDirectoryName(t)); File.Copy(f, t, true); } }
    static void Previews(string dir, SceneInfo info)
    {
        bool was = PageList.SideWide; try
        {
            foreach (var key in info.parts) for (int i = 0; i < info.looks.Length; i++)
                {
                    PageList.SideWide = key == "sideWide"; var p = key == "cooler" ? Panel.Cooler : Panel.Side; var big = new Texture2D(2, 2); var tmp = Path.Combine(Path.GetTempPath(), "huiye_preview.png"); LayerShot.Save(new ScenePage(dir, info, i, p), p, tmp); big.LoadImage(File.ReadAllBytes(tmp)); File.Delete(tmp);
                    int w = key == "cooler" ? 640 : key == "side" ? 240 : 960, h = w * big.height / big.width; var r = RenderTexture.GetTemporary(big.width / 2, big.height / 2); Graphics.Blit(big, r); var s = RenderTexture.GetTemporary(w, h); Graphics.Blit(r, s); RenderTexture.active = s; var t = new Texture2D(w, h, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, w, h), 0, 0); RenderTexture.active = null;
                    var f = ScenePage.ThumbOf(dir, key, i); Directory.CreateDirectory(Path.GetDirectoryName(f)); File.WriteAllBytes(f, t.EncodeToJPG(88)); RenderTexture.ReleaseTemporary(r); RenderTexture.ReleaseTemporary(s); UnityEngine.Object.DestroyImmediate(big); UnityEngine.Object.DestroyImmediate(t);
                }
        } finally { PageList.SideWide = was; }
    }

    [MenuItem("雨林图书馆/导入调色表（所有场景共用）")]
    public static void Tables()
    {
        foreach (var (n, file, size, f) in new[] { ("Look", "lut", 48, TextureFormat.RGBAHalf), ("Palette", "palette", 64, TextureFormat.RGBA32) }) { var t = new Texture3D(size, size, size, f, false) { wrapMode = TextureWrapMode.Clamp, filterMode = n == "Look" ? FilterMode.Bilinear : FilterMode.Point }; t.SetPixelData(File.ReadAllBytes("Blender~/out/" + file + ".bytes"), 0); t.Apply(false, true); Store(t, "Assets/Layers/Resources/Common/" + n); } AssetDatabase.SaveAssets();
    }
    static void Store(UnityEngine.Object o, string p) { AssetDatabase.DeleteAsset(p + ".asset"); AssetDatabase.CreateAsset(o, p + ".asset"); }
    /// <summary>front_mask.png becomes FrontMask, room_S.png RoomS. Light is kept beyond white (BC6H), everything else as it is (BC7).</summary>
    static void Pictures(string src, string dst, float[] top)
    {
        foreach (var f in Directory.GetFiles(src, "*.png"))
        {
            var n = ""; foreach (var part in Path.GetFileNameWithoutExtension(f).Split('_')) n += char.ToUpper(part[0]) + part[1..];
            var px = Png(f, out int w, out int h); bool sunSet = n.Length > 2 && char.IsDigit(n[^1]) && n[^2] == 'S' && !n.StartsWith("Sunmap"); int g = top.Length == 1 ? 0 : sunSet ? 0 : n.Length > 1 && char.IsUpper(n[^1]) ? "SDPNWK".IndexOf(n[^1]) : -1; if (g >= top.Length) g = -1;   // room_S0..S3: sun light of several hours
            bool exact = n is "Screens" or "Depth" || n.StartsWith("Sunmap"), light = g >= 0 && !exact; /* exact: codes, not pictures; every byte as it is */ float k = light ? top[g] : 1; if (light) for (int i = 0; i < px.Length; i++) { var c = px[i]; px[i] = new Color(Mathf.Pow(c.r, 2.2f) * k, Mathf.Pow(c.g, 2.2f) * k, Mathf.Pow(c.b, 2.2f) * k, c.a); }
            bool small = w % 4 == 0 && h % 4 == 0 && !exact; var t = new Texture2D(w, h, light ? TextureFormat.RGBAHalf : TextureFormat.RGBA32, false, true) { wrapMode = TextureWrapMode.Clamp, filterMode = exact ? FilterMode.Point : FilterMode.Bilinear };
            t.SetPixels(px); t.Apply(false); if (small) EditorUtility.CompressTexture(t, light ? TextureFormat.BC6H : TextureFormat.BC7, TextureCompressionQuality.Normal); t.Apply(false, true); Store(t, dst + n);
        }
    }
    /// <summary>PNG with 8 or 16 bits (Unity itself would cut 16 to 8, which shows as bands in the dark).</summary>
    static Color[] Png(string f, out int w, out int h)
    {
        var b = File.ReadAllBytes(f); int I(int i) => b[i] << 24 | b[i + 1] << 16 | b[i + 2] << 8 | b[i + 3]; w = I(16); h = I(20); int bits = b[24], ch = b[25] == 2 ? 3 : b[25] == 6 ? 4 : b[25] == 4 ? 2 : 1, by = bits / 8; if (bits < 8 || b[25] == 3 || b[28] != 0) throw new System.Exception(f + ": save it as RGB or RGBA with 8 or 16 bits, not interlaced");
        var z = new MemoryStream(); for (int i = 8; i < b.Length;) { int l = I(i); if (b[i + 4] == 'I' && b[i + 5] == 'D') z.Write(b, i + 8, l); i += l + 12; } z.Position = 2; var u = new MemoryStream(); new System.IO.Compression.DeflateStream(z, System.IO.Compression.CompressionMode.Decompress).CopyTo(u); var r = u.GetBuffer(); int st = w * ch * by, bp = ch * by; var c = new Color[w * h];
        for (int y = 0, o = 0; y < h; y++, o += st + 1)
        {
            int t = r[o]; if (t > 0) for (int i = 1; i <= st; i++) { int l = i > bp ? r[o + i - bp] : 0, up = y > 0 ? r[o + i - st - 1] : 0, ul = y > 0 && i > bp ? r[o + i - st - 1 - bp] : 0, p = l + up - ul, pa = System.Math.Abs(p - l), pb = System.Math.Abs(p - up), pc = System.Math.Abs(p - ul); r[o + i] += (byte)(t == 1 ? l : t == 2 ? up : t == 3 ? (l + up) / 2 : pa <= pb && pa <= pc ? l : pb <= pc ? up : ul); }
            for (int x = 0; x < w; x++) { float V(int k) { int q = o + 1 + x * bp + k * by; return by == 2 ? (r[q] << 8 | r[q + 1]) / 65535f : r[q] / 255f; } c[(h - 1 - y) * w + x] = ch >= 3 ? new Color(V(0), V(1), V(2), ch == 4 ? V(3) : 1) : new Color(V(0), V(0), V(0), ch == 2 ? V(1) : 1); }
        }
        return c;
    }
}
