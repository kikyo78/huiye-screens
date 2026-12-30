using System;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

/// <summary>大肥鱼的全部导入规则，只有这一个类：
/// Character/ 角色 FBX：Generic、自建 Avatar、不导材质和动画；重算张手两个形态键的法线。
/// Anim/ 动作片段：Generic、保留层级（片段 FBX 只有骨架一个根，不保留会少一层 WhaleRig 路径）、take 改成文件名、循环跟 .face.json。片段别放进 Character/，那里会关掉动画导入。
/// Props/Env/ 环境组的件：不导材质（FishSetup 按贴图建），法线贴图和线性贴图在这里定。</summary>
class FishImport : AssetPostprocessor
{
    const string Root = "Assets/DaFeiYu3D/";
    public override uint GetVersion() => 6;   // 6：窗外四张放到 2048、上下镜像接（窗加大以后板子比图高一条）。5：Steps_* 只剩下楼四级在用，主机位看不到，降到 1024
    void OnPreprocessModel()
    {
        if (!assetPath.StartsWith(Root, StringComparison.Ordinal)) return;
        var mi = (ModelImporter)assetImporter;
        if (assetPath.Contains("/Character/")) { mi.animationType = ModelImporterAnimationType.Generic; mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel; mi.materialImportMode = ModelImporterMaterialImportMode.None; mi.importAnimation = false; }
        else if (assetPath.Contains("/Props/Env/") || assetPath.Contains("/Props/Light/")) mi.materialImportMode = ModelImporterMaterialImportMode.None;
        else if (assetPath.Contains("/Anim/")) { mi.animationType = ModelImporterAnimationType.Generic; mi.importAnimation = true; mi.preserveHierarchy = true; mi.materialImportMode = ModelImporterMaterialImportMode.None; mi.importCameras = mi.importLights = mi.isReadable = false; mi.animationCompression = ModelImporterAnimationCompression.Optimal; mi.animationRotationError = .04f; mi.animationPositionError = .04f; mi.animationScaleError = .1f; }   // 默认误差 0.5 会让站定的脚抖、片段接缝跳
    }
    /// <summary>片段 FBX 里的 take 都叫 "Scene"，改成文件名（D-25_Typing），Animator 状态名才不会撞；循环与否照配套 .face.json 的 "loop"。道具片段（名字带 __）不动。</summary>
    void OnPreprocessAnimation()
    {
        if (!assetPath.StartsWith(Root + "Anim/", StringComparison.Ordinal)) return;
        string n = Path.GetFileNameWithoutExtension(assetPath); if (!Regex.IsMatch(n, "^[A-Z]-") || n.Contains("__")) return;
        string face = Path.ChangeExtension(assetPath, null) + ".face.json"; bool loop = File.Exists(face) && Regex.IsMatch(File.ReadAllText(face), "\"loop\"\\s*:\\s*true");
        var mi = (ModelImporter)assetImporter; var clips = mi.defaultClipAnimations;
        for (int i = 0; i < clips.Length; i++) { clips[i].name = clips.Length == 1 ? n : n + "_" + i; clips[i].loopTime = loop; }
        mi.clipAnimations = clips;
    }
    void OnPreprocessTexture()
    {
        if (assetPath.StartsWith(Root + "Props/Light/", StringComparison.Ordinal)) { Baked((TextureImporter)assetImporter); return; }
        if (!assetPath.StartsWith(Root + "Props/Env/", StringComparison.Ordinal)) return;
        var ti = (TextureImporter)assetImporter; ti.maxTextureSize = assetPath.Contains("Backdrop_") ? 2048 : 1024; if (assetPath.Contains("Backdrop_")) ti.wrapModeV = TextureWrapMode.Mirror;
        if (assetPath.Contains("_Normal")) ti.textureType = TextureImporterType.NormalMap; else if (assetPath.Contains("_Roughness") || assetPath.Contains("_AO")) ti.sRGBTexture = false;
    }
    /// <summary>08_环境/Bake 打包进来的：光照贴图 EXR 用 BC6H、不要 mip；反射小图不压缩；法线、遮罩按线性；叶影要平铺和 mip。</summary>
    void Baked(TextureImporter t)
    {
        string n = Path.GetFileNameWithoutExtension(assetPath); t.sRGBTexture = false; t.maxTextureSize = n.StartsWith("Steps_", StringComparison.Ordinal) ? 1024 : 2048; t.npotScale = TextureImporterNPOTScale.None;
        if (assetPath.EndsWith(".exr", StringComparison.OrdinalIgnoreCase))
        {
            t.mipmapEnabled = false; t.wrapMode = TextureWrapMode.Clamp; t.filterMode = FilterMode.Bilinear; t.alphaSource = TextureImporterAlphaSource.None;
            t.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Standalone", overridden = true, maxTextureSize = 2048, format = n.Contains("_RF_") ? TextureImporterFormat.RGBAHalf : TextureImporterFormat.BC6H, compressionQuality = 100 }); return;
        }
        t.mipmapEnabled = true; t.wrapMode = TextureWrapMode.Repeat; if (n.EndsWith("_Normal", StringComparison.Ordinal)) t.textureType = TextureImporterType.NormalMap; else if (n.EndsWith("_BaseColor", StringComparison.Ordinal) || n.Contains("_Emission")) t.sRGBTexture = true; else t.alphaIsTransparency = false;
        t.anisoLevel = n.EndsWith("_Mask", StringComparison.Ordinal) ? 1 : 4; if (assetPath.Contains("/Rice/")) t.maxTextureSize = 1024;   // 米：一格 240 mm，1.25 倍清晰度下每个屏幕像素仍有 1.6 个纹素
        if (n.StartsWith("FishLeaf", StringComparison.Ordinal) || n.StartsWith("FishMoon", StringComparison.Ordinal)) t.textureCompression = TextureImporterCompression.CompressedHQ;
    }
    /// <summary>重算 OpenPalm.L/R 两个形态键的法线增量（脸和头发保留作者的分裂法线）。只对角色 FBX 里带这两个键的 Sleeves 生效（原 P09 PalmNormals）。</summary>
    void OnPostprocessModel(GameObject obj)
    {
        if (assetPath.IndexOf("/DaFeiYu3D/Character/Model/", StringComparison.OrdinalIgnoreCase) < 0) return;
        var r = Array.Find(obj.GetComponentsInChildren<SkinnedMeshRenderer>(true), it => it.name == "Sleeves");
        if (!r) return;
        Mesh m = r.sharedMesh;
        if (!m || m.blendShapeCount != 2 || m.GetBlendShapeIndex("OpenPalm.L") < 0 || m.GetBlendShapeIndex("OpenPalm.R") < 0) return;
        int n = m.vertexCount;
        var p = m.vertices; var triangles = m.triangles; var normal = m.normals;
        var frames = new Vector3[2][]; var names = new string[2]; var ws = new float[2];
        for (int i = 0; i < 2; i++)
        {
            names[i] = m.GetBlendShapeName(i); ws[i] = m.GetBlendShapeFrameWeight(i, 0);
            frames[i] = new Vector3[n]; m.GetBlendShapeFrameVertices(i, 0, frames[i], null, null);
        }
        m.ClearBlendShapes();
        for (int i = 0; i < 2; i++)
        {
            var v = new Vector3[n]; var deltas = new Vector3[n];
            for (int j = 0; j < n; j++) v[j] = p[j] + frames[i][j];
            for (int j = 0; j < triangles.Length; j += 3)
            {
                int a = triangles[j], b = triangles[j + 1], c = triangles[j + 2];
                Vector3 f = Vector3.Cross(v[b] - v[a], v[c] - v[a]) * 10000f;
                deltas[a] += f; deltas[b] += f; deltas[c] += f;
            }
            int changed = 0;
            for (int j = 0; j < n; j++)
            {
                float weight = Mathf.SmoothStep(0, 1, frames[i][j].magnitude * 2400f);
                if (weight == 0 || deltas[j].sqrMagnitude < 1e-14f) { deltas[j] = Vector3.zero; continue; }
                deltas[j] = (deltas[j].normalized - normal[j]) * weight; changed++;
            }
            m.AddBlendShapeFrame(names[i], ws[i], frames[i], deltas, null);
            Debug.Log("[FishImport] 张手法线 rebuilt " + names[i] + " " + changed);
        }
    }
}
