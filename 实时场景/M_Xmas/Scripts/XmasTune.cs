using System;
using System.IO;
using UnityEngine;

/// <summary>The music box's own settings (its options in 辉叶's window), kept in persistentDataPath/M_Xmas.json next to settings.json.</summary>
[Serializable]
public class XmasTune
{
    public int starMode;                 // 0 spins about the vertical, 1 spins in the picture's plane, 2 stands still (its glow breathes)
    public float starSpin = 45, starGlow = 1.3f;
    public float snow = 380, fall = .28f;
    public bool firOn = true, garOn = true; public float firDim = .35f, garDim = .4f, firPeriod = 2.5f, garPeriod = 2.5f;   // the firs' bulbs beside the tower, the tower's garland
    public bool santa = true; public float gap = 90;
    public float mist = 1, fire = .35f;
    public bool sparkOn = true; public float sparkCount = 6;                       // gold sparkles round the star
    public bool meteorOn = true; public float meteorGap = 25, meteorTail = 7;      // shooting stars
    public bool glintOn = true, sheenOn; public float glintCount = 4, sheenGain = .5f;   // the ice: glints, a slow band of moonlight (off by default)
    public bool walkOn = true; public float walkPause = 4;   // the people in the rooms
    public bool steamOn = true; public float steam = 2.5f;   // steam over the dining table
    public int fps = 15;   // frames a second at most (15 / 20 / 30)
    public float viewYaw, viewPitch, turn;   // turn: the turntable (degrees)   // where you sit (degrees round the screen's middle)
    public bool sideLive = true; public int sideRate;   // the side screen (M_Xmas · 竖版): its own camera live; 0 as the cooler, 1 half
    public bool skySnow = true, hudNoSnow = true; public float skyAmount = 1;   // sky snow over the readings, none beside them
    public bool sideIce; public float sideStar = .5f;   // the side's ice mirror (off: dark ice), its star glow

    static XmasTune now; static float saveAt = -1;
    public static XmasTune I { get { if (now == null) Load(); return now; } }
    static string FilePath => Path.Combine(Application.persistentDataPath, "M_Xmas.json");
    static void Load() { try { now = File.Exists(FilePath) ? JsonUtility.FromJson<XmasTune>(File.ReadAllText(FilePath)) : null; } catch (Exception e) { Debug.LogWarning("M_Xmas.json: " + e.Message); } now ??= new XmasTune(); }
    public static void Reset() { now = new XmasTune(); Changed(); }
    /// <summary>Only the side page's settings back to their defaults (the cooler's stay).</summary>
    public static void ResetSide() { var d = new XmasTune(); var t = I; t.sideLive = d.sideLive; t.sideRate = d.sideRate; t.skySnow = d.skySnow; t.hudNoSnow = d.hudNoSnow; t.skyAmount = d.skyAmount; t.sideIce = d.sideIce; t.sideStar = d.sideStar; Changed(); }
    public static void Changed() => saveAt = Time.unscaledTime + 1;   // written a second after the last change
    public static void Tick(bool force = false)
    {
        if (saveAt < 0 || (!force && Time.unscaledTime < saveAt)) return; saveAt = -1;
        try { File.WriteAllText(FilePath, JsonUtility.ToJson(now, true)); } catch (Exception e) { Debug.LogWarning("M_Xmas.json: " + e.Message); }
    }
    /// <summary>Into the running box.</summary>
    public void Apply(XmasView v, XmasMotion m)
    {
        if (v)
        {
            v.starTurn = starMode == 0; v.starSpin = starMode == 2 ? 0 : starSpin; v.starSway.x = 0; v.starBreath = starGlow;
            v.maxFps = fps == 20 || fps == 30 ? fps : 15;
            v.steamOn = steamOn; v.steamAmount = Mathf.Clamp(steam, 0, 3);
            var sk = walkOn ? XmasView.SkatersAndCook : XmasView.SkatersOnly;
            if (v.skaters.Length != sk.Length) { v.skaters = sk; v.Rescan(); }
            v.sparkCount = sparkOn ? Mathf.RoundToInt(sparkCount) : 0;
            v.glintRate = glintOn ? glintCount : 0;
            v.sheenGain = sheenOn ? .25f * sheenGain : 0;   // .25: linear gain, first guess
            v.viewYaw = Mathf.Clamp(viewYaw, -8, 8); v.viewPitch = Mathf.Clamp(viewPitch, -8, 4); float lim = Mathf.Min(10, 15 - Mathf.Abs(v.viewYaw)); v.turn = Mathf.Clamp(turn, -lim, lim);   // the two together within 15° (the rooms' back walls)
            v.firTwinkle = new Vector2(firOn ? firDim : 1, firPeriod); v.garlandChase = new Vector2(garOn ? garDim : 1, garPeriod);   // dim 1: steady
            v.mistDrift = new Vector2(16, 5) * mist;
            v.sideRate = sideLive ? Mathf.Clamp(sideRate, 0, 1) : 2; v.sideIce = sideIce; v.sideStar = Mathf.Clamp(sideStar, .3f, 1.5f); v.SideRefresh();
        }
        if (m) { m.snowCount = Mathf.RoundToInt(snow); m.snowFall = fall; m.santaOn = santa; m.santaGap = new Vector2(gap * .7f, gap * 1.3f); m.flicker.x = fire; }
        if (m) { m.meteorOn = meteorOn; m.meteorGap = meteorGap; m.meteorTail = meteorTail; }
        if (m) { m.walkOn = walkOn; m.walkPause = walkPause; }
        if (m) m.skyAmount = skySnow ? Mathf.Clamp(skyAmount, .5f, 2) : 0;
    }
}
