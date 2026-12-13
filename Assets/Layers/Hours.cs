using UnityEngine;

/// <summary>The light of every hour, from the web version (its HOURS table). The layers were rendered at 17:30 with the sun and window colours of Dusk; each light is given relative to that.</summary>
public static class Hours
{
    public struct Light { public Vector3 sun, day, skyHigh, skyLow, glow; public float lamp, nixie, night, desk, window, hang, table; }   // sun, day, lamp: 1 = as at 17:30; hang, table: the hanging lamps and the lamps on the desks alone, 1 = as rendered (for packs with the K layers: P then holds only the hanging lamps); desk: 1 = the lamps in the room are on; window: brightness of the window light
    struct Row { public float h, lp, ld, ln, ex, night; public Vector3 sun, win, hzT, hzL, glow; }
    static Vector3 C(int hex, float k) { var c = new Color((hex >> 16) / 255f, (hex >> 8 & 255) / 255f, (hex & 255) / 255f).linear; return new Vector3(c.r, c.g, c.b) * k; }
    static Row R(float h, int s, float sk, int w, float wk, int t, float tk, int l, float lk, int g, float gk, float lp, float ld, float ln, float ex, float night) => new Row { h = h, sun = C(s, sk), win = C(w, wk), hzT = C(t, tk), hzL = C(l, lk), glow = C(g, gk), lp = lp, ld = ld, ln = ln, ex = ex, night = night };
    static readonly Row[] T = {
        R(0, 0x86bce0, 2.3f, 0x5f9fc4, .62f, 0x2c5a70, 1.25f, 0x16303c, .9f, 0x7cc4dc, 2.4f, 0, 1, .85f, 1.15f, 1), R(4.9f, 0x86bce0, 1.7f, 0x5f9fc4, .6f, 0x2c5a70, 1.25f, 0x16303c, .9f, 0x7cc4dc, 1.2f, 0, 1, .85f, 1.15f, 1),
        R(6.3f, 0xffc09a, 2.2f, 0xc9b6b0, 1.2f, 0xb08a86, 1, 0x4c5450, .9f, 0xffcfa8, 1.2f, .5f, .8f, .9f, 1, .3f), R(8.6f, 0xfff0c4, 10, 0xd6e0a0, 2.6f, 0x9db860, 1.1f, 0x6f8450, .85f, 0xfbffd8, 4.6f, 0, 0, .9f, 1, 0), R(15.2f, 0xffeebc, 10, 0xd8de9a, 2.6f, 0xa2b45c, 1.1f, 0x74824c, .85f, 0xfffbd0, 4.6f, 0, 0, .9f, 1, 0),
        R(17.5f, 0xffa050, 9, 0xf0a45a, 1.9f, 0xc08438, 1.15f, 0x75582a, .8f, 0xffb868, 6, 1, .8f, 1, 1, 0), R(18.7f, 0xff7a48, 2.6f, 0xb87870, 1.05f, 0x8a5048, 1, 0x3c3436, .85f, 0xff9468, 1.3f, 1, 1, 1, 1.05f, .25f), R(20.2f, 0x9cc8e6, 1.6f, 0x5f98bc, .6f, 0x2c566c, 1.2f, 0x182f3c, .9f, 0x7cc4dc, 1, .12f, 1, .9f, 1.15f, 1), R(24, 0x86bce0, 2.3f, 0x5f9fc4, .62f, 0x2c5a70, 1.25f, 0x16303c, .9f, 0x7cc4dc, 2.4f, 0, 1, .85f, 1.15f, 1) };
    static readonly Vector3 DuskSun = new Vector3(1, .60f, .27f) * 9, DuskWin = new Vector3(1, .66f, .34f) * 1.9f;   // as in library.blend
    static Hours() { T[5].sun = DuskSun; T[5].win = DuskWin; }
    static Vector3 Div(Vector3 a, Vector3 b) => new(a.x / b.x, a.y / b.y, a.z / b.z);
    public static float Now => (float)System.DateTime.Now.TimeOfDay.TotalHours;
    public static float Loop(float minutes) { minutes = Mathf.Max(minutes, 1); return (float)(System.DateTime.Now.Ticks / 6e8 % minutes / minutes * 24); }   // a whole day in so many minutes, counted from year 1 so midnight does not jump; 1440 is the real time
    public static Light At(float h)
    {
        int i = 0; while (i < T.Length - 2 && h >= T[i + 1].h) i++; var (a, b) = (T[i], T[i + 1]); float t = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a.h, b.h, h)), gap = Mathf.Min(Mathf.Abs(h - 5.5f), Mathf.Abs(h - 19.5f)), ex = Mathf.Lerp(a.ex, b.ex, t), night = Mathf.Lerp(a.night, b.night, t);
        return new Light { sun = Div(Vector3.Lerp(a.sun, b.sun, t), DuskSun) * Mathf.SmoothStep(0, 1, gap / .55f) * ex, day = Div(Vector3.Lerp(a.win, b.win, t), DuskWin) * ex, skyHigh = Vector3.Lerp(a.hzT, b.hzT, t) * ex, skyLow = Vector3.Lerp(a.hzL, b.hzL, t) * ex, glow = Vector3.Lerp(a.glow, b.glow, t) * ex, lamp = Mathf.Lerp(a.lp * .6f + a.ld * .5f, b.lp * .6f + b.ld * .5f, t) * ex, nixie = Mathf.Lerp(a.ln, b.ln, t) * ex, night = night, desk = Mathf.Max(Mathf.Lerp(a.lp, b.lp, t), Mathf.Lerp(a.ld, b.ld, t)), hang = Mathf.Lerp(a.lp, b.lp, t) * ex, table = Mathf.Lerp(a.ld, b.ld, t) * ex, window = Vector3.Dot(Vector3.Lerp(a.win, b.win, t), new Vector3(.25f, .6f, .15f)) };
    }
}
