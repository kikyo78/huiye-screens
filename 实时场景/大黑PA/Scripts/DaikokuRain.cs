using System;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>DaikokuView 里下雨的那一部分。雨滴全在着色器里按时间算（DaikokuRain.hlsl），这里只给它三样：现在第几秒、雨多大、哪里淋得到（雨.bytes，08_实时/雨 做的）。不下雨就什么也不画。</summary>
public sealed partial class DaikokuView
{
    const int Landing = 1000, Falling = 1300;             // 雨最大的时候：落地溅起来的、只在空中的，各多少滴
    Texture2D rainMap; GraphicsBuffer drips; int dripN;
    void Rain(float rain, double seconds, float exposure)
    {
        if (rainMap == null)
        {
            if (box.RainData == null) { rainMap = new Texture2D(1, 1, TextureFormat.RHalf, false, true) { hideFlags = HideFlags.DontSave }; rainMap.SetPixelData(new ushort[] { 0xD000 }, 0); rainMap.Apply(false, true); }      // 没有素材：哪里都淋得到
            else
            {
                var all = box.RainData; var head = MemoryMarshal.Cast<byte, float>(all.AsSpan(0, 32)); int w = (int)head[3], h = (int)head[4], end = 32 + w * h * 2; dripN = (int)head[5]; rainMap = new Texture2D(w, h, TextureFormat.RHalf, false, true) { name = "大黑PA 雨落到哪", wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
                rainMap.SetPixelData(all.AsSpan(32, w * h * 2).ToArray(), 0); rainMap.Apply(false, true); drips = new GraphicsBuffer(GraphicsBuffer.Target.Structured, Math.Max(dripN, 1), 16); drips.SetData(MemoryMarshal.Cast<byte, float>(all.AsSpan(end, dripN * 16)).ToArray()); mix.SetBuffer(I.Drips, drips); mix.SetVector(I.RainBox, new Vector4(head[0], head[1], 1 / (head[2] * w), 1 / (head[2] * h)));
            }
            mix.SetTexture(I.RainMap, rainMap);
        }
        float many = Mathf.Pow(rain, .8f); mix.SetVector(I.RainAt, new Vector4((float)(seconds % 1024), rain, 1 / exposure, 0)); mix.SetVector(I.RainN, new Vector4(Mathf.Round(Landing * many), Mathf.Round(Falling * many), dripN, 0));
    }
    /// <summary>画在移轴以后，雨丝才是清楚的。</summary>
    void Drops(float rain) { if (rain <= 0 || drips == null) return; float many = Mathf.Pow(rain, .8f); cb.DrawProcedural(Matrix4x4.identity, mix, 11, MeshTopology.Triangles, 6 * ((int)Mathf.Round(Landing * many) + (int)Mathf.Round(Falling * many) + dripN)); }
    void RainClose() { drips?.Dispose(); drips = null; UnityEngine.Object.DestroyImmediate(rainMap); }
}
