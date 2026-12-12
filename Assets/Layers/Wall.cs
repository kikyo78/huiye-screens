using UnityEngine;

/// <summary>The light behind the plant wall: follows the hour, and at night its own lamp. Same colours as in the web version; add a line to get one more.</summary>
public static class Wall
{
    public static readonly (string name, int top, int low)[] Colours = { ("室外天光", 0, 0), ("奶油", 0xffd39a, 0xa47a58), ("琥珀", 0xffb45a, 0xe8742a), ("翡翠", 0x14d2b4, 0x58ff62), ("泻湖", 0x38a8ff, 0x1fe0c4), ("月光", 0xb4ccff, 0x4a74f0), ("紫罗兰", 0x8070ff, 0xc476ff), ("玫瑰", 0xff5a86, 0xffa45e) };
    public static int Colour = 1; public static float Bright = 1, Gain = .8f; public static bool AllDay;   // the wall shows the light of the outside, which changes through the day; its lamp only comes on when it gets dark
    static Vector3 C(int hex) { var c = new Color((hex >> 16) / 255f, (hex >> 8 & 255) / 255f, (hex & 255) / 255f).linear; return new Vector3(c.r, c.g, c.b); }
    static float Lum(Vector3 c) => Vector3.Dot(c, new Vector3(.25f, .6f, .15f));
    /// <summary>How bright the middle of the wall is at this hour (about 0 to 1).</summary>
    public static float Brightness(Hours.Light l) { var (_, t, b) = Colours[Mathf.Clamp(Colour, 0, Colours.Length - 1)]; float mix = t == 0 ? 0 : AllDay ? 1 : Mathf.SmoothStep(0, 1, l.night); return Mathf.Lerp(Lum(l.skyLow) * .5f + Lum(l.skyHigh) * .7f + Lum(l.glow) * .02f, (Lum(C(t)) * .5f + Lum(C(b)) * .3f) * (.85f + .32f * l.window) * Bright, mix) * Gain; }
    public static void Set(Material m, Hours.Light l)
    {
        var (_, t, b) = Colours[Mathf.Clamp(Colour, 0, Colours.Length - 1)]; float mix = t == 0 ? 0 : AllDay ? 1 : Mathf.SmoothStep(0, 1, l.night), g = (.85f + .32f * l.window) * Bright; Vector3 top = C(t) * g, low = C(b) * g, s = top + low;
        m.SetVector("_SkyHigh", l.skyHigh); m.SetVector("_SkyLow", l.skyLow); m.SetVector("_Glow", l.glow); m.SetVector("_WallTop", top); m.SetVector("_WallLow", low); m.SetFloat("_WallMix", mix); m.SetFloat("_WallGain", Gain);
        m.SetVector("_Spill", Vector3.Lerp(l.skyHigh * 1.2f, Vector3.Lerp(Vector3.one * Vector3.Dot(s, new Vector3(.25f, .6f, .15f)), s, .7f) * .6f, mix) * Gain);
    }
}
