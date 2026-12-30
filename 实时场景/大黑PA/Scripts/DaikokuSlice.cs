using System;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>剖.json（08_实时/剖面/进工程.py 出的）：每台车里面的小体积在 剖格.bytes 的哪里、几格大。</summary>
[Serializable] public class DaikokuCores
{
    [Serializable] public class Car { public string 名; public int 起; public int[] 格; public float[] 底, 漆; }   // 起：第几个字节；格：三个方向几格；底：第 0 格的角（车轴，米）；漆：车漆、车漆2
    public float 边; public float[] 材; public Car[] 车;      // 边：一格几米；材：一种材质四个数，颜色和自己发多少光
}
/// <summary>DaikokuView 里画剖面的那一部分：车穿过屏幕那层玻璃的时候，切面上看得见车里的发动机、座椅、油箱。只在碰着玻璃的那几秒里画，一台车一个四边形（DaikokuSlice.hlsl）。</summary>
public sealed partial class DaikokuView
{
    DaikokuCores cores; GraphicsBuffer cells; Material slice; readonly Vector4[] ink = new Vector4[64], coat = new Vector4[2]; float coreLight;   // coreLight：切面多亮，已经除过曝光，夜里暗三成半
    /// <summary>每帧开头调一次。车里的东西不吃场景的灯，自己有一个固定的亮度，白天夜里都看得清。</summary>
    void Cores(Sky A, Sky B, float m)
    {
        coreLight = Mathf.Pow(2, -Mathf.Lerp(A.ev, B.ev, m)) * (1 - .35f * ((A.name == "夜" ? 1 - m : 0) + (B.name == "夜" ? m : 0))); if (cells != null || box.Cores == null) return;
        var data = box.CoreCells; cores = box.Cores; cells = new GraphicsBuffer(GraphicsBuffer.Target.Structured, data.Length / 4, 4); cells.SetData(MemoryMarshal.Cast<byte, uint>(data).ToArray()); slice = new Material(Resources.Shader("DaikokuPA/Traffic")) { hideFlags = HideFlags.DontSave };
        for (int i = 0; i * 4 < cores.材.Length && i < 64; i++) ink[i] = new Vector4(cores.材[i * 4], cores.材[i * 4 + 1], cores.材[i * 4 + 2], cores.材[i * 4 + 3]); slice.SetBuffer(I.Slice, cells); slice.SetVectorArray(I.SliceInk, ink);
    }
    /// <summary>to：车轴 → (a,b,h)；rect：现在画进的那张图盖住哪块格子；a、b：车漆和车漆2，不给就用素材里的。</summary>
    void Slice(string name, in Matrix4x4 to, Vector4 rect, Vector4? a = null, Vector4? b = null)
    {
        if (cells == null) return; DaikokuCores.Car c = null; foreach (var x in cores.车) if (x.名 == name) { c = x; break; } if (c == null) return;
        var p = a ?? new Vector4(c.漆[0], c.漆[1], c.漆[2]); p.w = coreLight; coat[0] = p; coat[1] = b ?? new Vector4(c.漆[3], c.漆[4], c.漆[5]);
        cb.SetGlobalMatrix(I.SliceTo, to); cb.SetGlobalVector(I.SliceLo, new Vector4(c.底[0], c.底[1], c.底[2], cores.边)); cb.SetGlobalVector(I.SliceN, new Vector4(c.格[0], c.格[1], c.格[2], c.起)); cb.SetGlobalVectorArray(I.SliceTint, coat); cb.SetGlobalVector(I.SliceRect, rect); cb.DrawProcedural(Matrix4x4.identity, slice, 2, MeshTopology.Triangles, 6);
    }
    void SliceClose() { cells?.Dispose(); cells = null; UnityEngine.Object.DestroyImmediate(slice); }
}
