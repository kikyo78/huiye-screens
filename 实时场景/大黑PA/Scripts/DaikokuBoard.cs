using System;
using UnityEngine;

/// <summary>情报板的字模：08_实时/字模.py 离线生成的 Resources/Daikoku/字模.json。排法和 06_场景/灯点.py 逐点一致。</summary>
[Serializable] public class DaikokuGlyphs
{
    public const int W = 140, H = 38;
    public string chars; public int[] x20, x14;   // 第 i 个字占小图的 x[i] 到 x[i+1] 列
    public string[] rows;                         // 小图，# 是亮点：上面 20 行是第一行用的 20 点字，下面 14 行是 14 点字

    /// <summary>dots：140×38，亮 255 暗 0，第一个是板的左上角。</summary>
    public void Fill(byte[] dots, string line1, string line2) { Array.Clear(dots, 0, dots.Length); Line(dots, line1, x20, 0, 20, 1); Line(dots, line2, x14, 20, 14, 22); }
    void Line(byte[] dots, string s, int[] x, int row, int px, int y)
    {
        var t = new bool[px, 2 * W]; int pen = 0, l = 2 * W, r = 0, u = px, d = 0;   // 先排成一条，量出外框，再居中放进板里
        foreach (char c in s)
        {
            int i = chars.IndexOf(c);
            for (int j = 0; j < px; j++) for (int k = x[i]; k < x[i + 1]; k++) if (rows[row + j][k] == '#') { int at = pen + k - x[i]; t[j, at] = t[j, at + 1] = true; l = Math.Min(l, at); r = Math.Max(r, at + 2); u = Math.Min(u, j); d = Math.Max(d, j + 1); }   // 往右描粗一点
            pen += x[i + 1] - x[i];
        }
        int ox = (W - (r - l)) / 2 - l, oy = y + (px - (d - u)) / 2 - u;
        for (int j = u; j < d; j++) for (int k = l; k < r; k++) if (t[j, k]) dots[(oy + j) * W + ox + k] = 255;
    }
}

/// <summary>情报板的点阵贴图：R8、点采样，第一行像素是板的最上面一行。字变了才更新。</summary>
public class DaikokuBoard
{
    public readonly Texture2D tex = new(DaikokuGlyphs.W, DaikokuGlyphs.H, TextureFormat.R8, false, true) { name = "情报板", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
    readonly DaikokuGlyphs glyphs = JsonUtility.FromJson<DaikokuGlyphs>(Resources.Load<TextAsset>("Daikoku/字模").text); readonly byte[] dots = new byte[DaikokuGlyphs.W * DaikokuGlyphs.H]; string line1, line2;
    public void Show(string a, string b) { if (a == line1 && b == line2) return; glyphs.Fill(dots, line1 = a, line2 = b); tex.SetPixelData(dots, 0); tex.Apply(false); }
    public void Close() => UnityEngine.Object.DestroyImmediate(tex);
}
