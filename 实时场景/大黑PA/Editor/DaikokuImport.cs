using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

/// <summary>大黑PA 的导入。
/// 规则：Assets/DaikokuPA 里的图和 FBX 按名字定格式。
/// Make（-executeMethod DaikokuImport.Make，只在 08_实时/工程 里跑）：从 08_实时/烘 和 05_车/轻_<车> 拷进来，烟的序列打成 Texture2DArray，做 车_<名>.asset 和 引用.asset。交进主工程的是做好的结果，那边不用再跑。
/// 「烘」里要的样子：和表里同名的 PNG、EXR、JSON 平放；探_<光>.exr 横 6 级粗糙 × 竖 5 个位置；色表_<光>.png 是 4096×64，列 = b×64 + r，行 = g；
/// 烟_<车>_<光>/、烟灯_<车>/ 两种文件夹里是一帧一张的 8 位 PNG，按文件名排，长宽都要是 4 的倍数，烟的 RGB 存成 sRGB（夜里的烟很暗，存线性 8 位不够用），烟灯存线性。</summary>
public class DaikokuImport : AssetPostprocessor
{
    const string Root = "Assets/DaikokuPA/", Res = Root + "Resources/Daikoku/";
    const float ArmLength = .62f, ArmLow = 4, ArmHigh = 34;   // 警车升降灯条的支臂：销孔间距、收起和升到顶的角度，同 05_车/轻_警车/升降单.md
    /// <summary>车和它的跳灯（转轴、角度抄自各车 REPORT.md，车轴、右手系）。</summary>
    static readonly (string name, Vector3 axisL, Vector3 axisR, float angle)[] Cars = { ("A80", default, default, 0), ("FD3S", new(.125012f, -.992156f, 0), new(-.125012f, -.992156f, 0), 31.85644f), ("NSX", new(0, -1, 0), new(0, -1, 0), 34.148286f), ("R34", default, default, 0), ("警车", default, default, 0) };
    public override uint GetVersion() => 2;

    void OnPreprocessModel()
    {
        if (!assetPath.StartsWith(Root, StringComparison.Ordinal)) return;
        var m = (ModelImporter)assetImporter; m.materialImportMode = ModelImporterMaterialImportMode.None; m.animationType = ModelImporterAnimationType.None; m.importAnimation = m.importBlendShapes = m.importCameras = m.importLights = m.isReadable = false; m.importTangents = ModelImporterTangents.CalculateMikk;
    }
    void OnPreprocessTexture()
    {
        if (!assetPath.StartsWith(Root, StringComparison.Ordinal)) return;
        var t = (TextureImporter)assetImporter; string n = Path.GetFileNameWithoutExtension(assetPath), kind = n.StartsWith("几_") ? n : n.Split('_')[0]; t.ignorePngGamma = true; t.alphaIsTransparency = false;
        if (assetPath.StartsWith(Root + "Cars/", StringComparison.Ordinal))
        {
            bool normal = n.EndsWith("_法"); if (normal) t.textureType = TextureImporterType.NormalMap; else t.sRGBTexture = n.EndsWith("_色");
            t.mipmapEnabled = true; t.filterMode = FilterMode.Trilinear; t.anisoLevel = 4; Format(t, normal ? TextureImporterFormat.BC5 : TextureImporterFormat.BC7, 1024); return;
        }
        if (n == "出租车") { t.sRGBTexture = true; t.mipmapEnabled = true; t.wrapMode = TextureWrapMode.Clamp; t.filterMode = FilterMode.Trilinear; Format(t, TextureImporterFormat.BC7, 2048); return; }   // 高架上的车小，要缩小了采
        t.sRGBTexture = kind == "几_色"; t.mipmapEnabled = false; t.npotScale = TextureImporterNPOTScale.None; t.wrapMode = TextureWrapMode.Clamp; t.filterMode = kind == "探" || kind == "展开表" ? FilterMode.Bilinear : FilterMode.Point;
        if (kind == "探") { Slices(t, TextureImporterShape.Texture2DArray, 6, 5); t.wrapModeU = TextureWrapMode.Repeat; }
        if (kind == "深") { t.textureType = TextureImporterType.SingleChannel; var s = new TextureImporterSettings(); t.ReadTextureSettings(s); s.singleChannelComponent = TextureImporterSingleChannelComponent.Red; t.SetTextureSettings(s); }   // 默认类型不认单通道的半精度
        if (kind == "色表") Slices(t, TextureImporterShape.Texture3D, 64, 1);
        Format(t, kind switch
        {
            "底" or "几_位" or "探" => TextureImporterFormat.RGBAHalf, "深" => TextureImporterFormat.RHalf, "展开表" => TextureImporterFormat.RGFloat,
            "台" => TextureImporterFormat.RG16,      // 中控台的刻度和字，每通道 8 位
            "胎印" => TextureImporterFormat.RG32, "板_位" or "板" => TextureImporterFormat.RGBA64,   // 每通道 16 位：进度和点阵坐标 8 位不够细（Unity 的 RG16 是每通道 8 位）
            _ => TextureImporterFormat.RGBA32
        }, 8192);
    }
    static void Format(TextureImporter t, TextureImporterFormat f, int max) => t.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Standalone", overridden = true, maxTextureSize = max, format = f, compressionQuality = 100 });
    static void Slices(TextureImporter t, TextureImporterShape shape, int columns, int rows) { var s = new TextureImporterSettings(); t.ReadTextureSettings(s); s.textureShape = shape; s.flipbookColumns = columns; s.flipbookRows = rows; t.SetTextureSettings(s); }

    public static void Make()
    {
        string bake = Path.GetFullPath(Application.dataPath + "/../../烘"), models = Path.GetFullPath(Application.dataPath + "/../../../05_车/轻_"), coats = Path.GetFullPath(Application.dataPath + "/../../../05_车/涂装/图"); if (!Directory.Exists(bake)) throw new DirectoryNotFoundException(bake);
        foreach (var f in Directory.GetFiles(bake).Where(f => Regex.IsMatch(Path.GetFileName(f), @"^(底_.+|几_[色法位]|深|胎印|板_位|探_.+|色表_.+|展开表|排_.+|常数|人|人群|车流|车流网|出租车|台_墨|台_字|台_戏|台_点)\.(png|exr|json|bytes)$"))) Copy(f, Res);   // 别的不拷：Resources 里的全会进包
        foreach (var v in new[] { "高", "低" }) if (Directory.Exists(bake + "/" + v)) foreach (var f in Directory.GetFiles(bake + "/" + v).Where(f => Regex.IsMatch(Path.GetFileName(f), @"^(底_.+|几_[色法位]|深|胎印|板_位|展开表|常数)\.(png|exr|json)$"))) Copy(f, Res + v + "/");   // 另外两档视角
        foreach (var c in Cars) if (File.Exists(models + c.name + "/" + c.name + "轻.fbx")) foreach (var f in Directory.GetFiles(models + c.name, c.name + "*").Where(f => Path.GetExtension(f) is ".png" or ".fbx")) Copy(f, Root + "Cars/" + c.name + "/");
        foreach (var c in Cars) foreach (var f in Directory.GetFiles(coats, c.name + "_?_色.png")) Copy(f, Root + "Cars/" + c.name + "/");   // 涂装：05_车/涂装/涂.py 出的
        AssetDatabase.Refresh();
        foreach (var d in Directory.GetDirectories(bake, "烟*_*")) Pack(d);
        Stack(bake + "/台_层.raw", 480, 1920, 13); Stack(bake + "/台_挡.raw", 480, 560, 96); Stack(bake + "/台_盘.raw", 120, 480, 10);
        foreach (var c in Cars) Car(c.name, c.axisL, c.axisR, c.angle);
        var r = ScriptableObject.CreateInstance<DaikokuRefs>(); r.shaders = AssetDatabase.FindAssets("t:Shader", new[] { Root + "Shaders" }).Select(g => AssetDatabase.LoadAssetAtPath<Shader>(AssetDatabase.GUIDToAssetPath(g))).ToArray(); AssetDatabase.CreateAsset(r, Res + "引用.asset");
        AssetDatabase.SaveAssets(); Debug.Log($"大黑PA：导入好了，着色器 {r.shaders.Length} 个");
    }
    static void Copy(string from, string dir) { Directory.CreateDirectory(dir); string to = dir + Path.GetFileName(from); if (!File.Exists(to) || File.GetLastWriteTimeUtc(from) != File.GetLastWriteTimeUtc(to)) File.Copy(from, to, true); }
    static void Pack(string dir)
    {
        string name = Path.GetFileName(dir), to = Res + name + ".asset"; var files = Directory.GetFiles(dir, "*.png").OrderBy(f => f, StringComparer.Ordinal).ToArray();
        if (files.Length == 0 || File.Exists(to) && files.All(f => File.GetLastWriteTimeUtc(f) < File.GetLastWriteTimeUtc(to))) return;
        bool lamp = name.StartsWith("烟灯"); var format = lamp ? TextureFormat.BC5 : TextureFormat.BC7; Texture2DArray a = null;
        for (int i = 0; i < files.Length; i++)
        {
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false, lamp); t.LoadImage(File.ReadAllBytes(files[i])); if (t.width % 4 != 0 || t.height % 4 != 0) throw new InvalidDataException($"{files[i]} 是 {t.width}×{t.height}，块压缩要 4 的倍数");
            if (!a) a = new Texture2DArray(t.width, t.height, files.Length, format, false, lamp) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            EditorUtility.CompressTexture(t, format, TextureCompressionQuality.Normal); a.SetPixelData(t.GetRawTextureData<byte>(), 0, i); UnityEngine.Object.DestroyImmediate(t);
        }
        Lock(a, to, files.Length);
        Debug.Log($"大黑PA：{name} {a.width}×{a.height}×{a.depth}，{(long)a.width * a.height * a.depth / 1048576f:F1} MB");
    }
    static void Lock(Texture2DArray a, string to, int layers)
    {
        a.Apply(false); AssetDatabase.CreateAsset(a, to); AssetDatabase.SaveAssets();
        File.WriteAllText(to, File.ReadAllText(to).Replace("m_IsReadable: 1", "m_IsReadable: 0")); AssetDatabase.ImportAsset(to); a = AssetDatabase.LoadAssetAtPath<Texture2DArray>(to); if (a.isReadable || a.depth != layers) throw new InvalidDataException(to + " 没存对");   // 可读的话进了包内存里还多留一份；在文件里改，免得改内存里的那份把数据也清掉
    }
    /// <summary>副屏中控台的分灯图（10_副屏/烘/打包.py）：半精度 RGBA 平铺，第 0 行在下 → BC6H 的 Texture2DArray，一个像素 1 字节。</summary>
    static void Stack(string raw, int w, int h, int n)
    {
        string name = Path.GetFileNameWithoutExtension(raw), to = Res + name + ".asset"; if (!File.Exists(raw) || File.Exists(to) && File.GetLastWriteTimeUtc(raw) < File.GetLastWriteTimeUtc(to)) return;
        var all = File.ReadAllBytes(raw); int one = w * h * 8; if (all.Length != one * n) throw new InvalidDataException($"{raw} 大小不对"); var a = new Texture2DArray(w, h, n, TextureFormat.BC6H, false, true) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp }; var slice = new byte[one];
        for (int i = 0; i < n; i++) { Buffer.BlockCopy(all, i * one, slice, 0, one); var t = new Texture2D(w, h, TextureFormat.RGBAHalf, false, true); t.LoadRawTextureData(slice); t.Apply(false); EditorUtility.CompressTexture(t, TextureFormat.BC6H, TextureCompressionQuality.Normal); a.SetPixelData(t.GetRawTextureData<byte>(), 0, i); UnityEngine.Object.DestroyImmediate(t); }
        Lock(a, to, n); Debug.Log($"大黑PA：{name} {w}×{h}×{n}，{(long)w * h * n / 1048576f:F1} MB");
    }
    static void Car(string name, Vector3 axisL, Vector3 axisR, float angle)
    {
        string dir = Root + "Cars/" + name + "/"; var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(dir + name + "轻.fbx"); if (!fbx) { Debug.LogWarning("大黑PA：还没有轻量车 " + name); return; }
        Mesh Part(string part, out Vector3 at)
        {
            at = default; var t = fbx.transform.Find(part); if (!t) return null; if (Quaternion.Angle(t.rotation, Quaternion.identity) > .1f || (t.lossyScale - Vector3.one).magnitude > 1e-3f) throw new InvalidDataException($"{name} 的 {part} 节点上带着旋转或缩放");
            var p = t.position; at = new Vector3(p.z, -p.x, p.y); return t.GetComponent<MeshFilter>().sharedMesh;   // Unity 轴（−y,z,x）→ 车轴
        }
        Texture Tex(string t) => AssetDatabase.LoadAssetAtPath<Texture>(dir + name + "_" + t + ".png");
        var c = ScriptableObject.CreateInstance<DaikokuModel>(); c.body = Part("车身", out _); c.glass = Part("玻璃", out _); c.popL = Part("掀灯_左", out c.hingeL); c.popR = Part("掀灯_右", out c.hingeR); c.axisL = axisL; c.axisR = axisR; c.popAngle = angle;
        var w = new[] { "轮_左前", "轮_右前", "轮_左后", "轮_右后" }; for (int i = 0; i < 4; i++) c.wheel[i] = Part(w[i], out c.hub[i]);
        c.色 = Tex("色"); c.法 = Tex("法"); c.质 = Tex("质"); c.灯 = Tex("灯"); c.警灯 = Tex("警灯"); c.涂 = new[] { Tex("甲_色"), Tex("乙_色") }.Where(t => t).ToArray();
        if (!c.body || !c.glass || c.wheel.Any(m => !m) || !c.色 || !c.法 || !c.质 || !c.灯) throw new InvalidDataException(name + " 的网格或贴图不全");
        if (c.hub[0].x <= 0 || c.hub[0].y <= 0 || c.hub[2].x >= 0 || c.hub[3].y >= 0) throw new InvalidDataException(name + " 的轴向不对：左前轮应该在 x 前、y 左");
        c.lampBase = Part("警灯座", out var seat); c.lampCover = Part("警灯罩", out var cover); c.armA = Part("升降臂_甲", out c.armAt); c.armB = Part("升降臂_乙", out var other); c.armLength = ArmLength; c.armLow = ArmLow; c.armHigh = ArmHigh;
        if (name == "警车" && !(c.lampBase && c.lampCover && c.armA && c.armB)) Debug.LogError("大黑PA：警车缺会升的灯条（警灯座、警灯罩、升降臂_甲、升降臂_乙）");
        if (c.lampBase && (seat.magnitude > 1e-3f || cover.magnitude > 1e-3f || (c.armAt - other).magnitude > 1e-3f || Mathf.Abs(c.armAt.y) > 1e-3f || c.armAt.z < 1.4f)) throw new InvalidDataException($"{name} 的升降灯条原点不对：座 {seat}，罩 {cover}，甲 {c.armAt}，乙 {other}");
        if (c.popL && angle == 0) Debug.LogError($"大黑PA：{name} 有跳灯，转轴和角度还没填进 DaikokuImport.Cars");
        AssetDatabase.CreateAsset(c, Res + "车_" + name + ".asset");
    }
}
