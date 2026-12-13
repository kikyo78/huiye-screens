using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

/// <summary>Everything the user can set. Saved as readable text (settings.json); a new field here only needs a default value.</summary>
[Serializable]
public class Settings
{
    [Serializable] public class ScreenSet
    {
        public string page = "", hud = ""; public string before = "", pageOther = ""; public bool edited, editedOther; public string hudOther = ""; public float hudX, hudY, hudZoom = 1; public string font = "", colour = ""; public float glow = 1;   // before: the background shown before this one; hud "-": no text; edited: the layout was changed, its working copy is used; ...Other: the same for the side screen the other way round; font, colour: empty = those of the background's style
        public int play; public float minutes = 10; public List<string> list = new();                                                                // play: 0 one, 1 in order, 2 mixed; list: what takes part (empty = all of the same kind)
        public float bright = 1; public bool mirror, turn; public int filter; public float filterStrength = .5f; public bool split; public string right = ""; public bool wide;    // filter: 0 none, 1 rain, 2 smoke; split: another film on the right face; wide: the side screen lies on its side
    }
    public ScreenSet cooler = new() { page = "雨林图书馆 · 像素", hud = "三项 · 左下" }, side = new() { page = "雨林图书馆 · 像素", hud = "雨林图书馆 · 大字" };
    // send, sendSide: show the picture on the real screens
    public float hour = -1; public int wallColour = 1; public float wallBright = 1; public bool wallAllDay; public float wind = 1, wallSway = 1; public bool swayWeather = true; public bool hourLoop; public float loopMinutes = 10;   // hourLoop: the hours of a day run round in loopMinutes; wind: leaves in the room; wallSway: plants of the walls (outside); swayWeather: they follow the wind of the weather
    public bool send, sendSide; public bool fahrenheit, minimise = true, burnIn; public int sleepMinutes; public string network = ""; public string adb = "";
    public string city = ""; public int rainLook; public float rainAmount = 1, haze = 1; public bool weather;   // off until the user turns it on: it goes online and looks up the IP address   // weather: ask the weather services at all; city: where the weather is from, "" = by the IP address; rainLook: 0 the scene rains when it rains outside, 1 always (rainAmount: how hard), 2 never
    static string FilePath => Path.Combine(Application.persistentDataPath, "settings.json"); public static string Folder => Application.persistentDataPath;
    public static Settings Load() { try { if (File.Exists(FilePath)) return JsonUtility.FromJson<Settings>(File.ReadAllText(FilePath)) ?? new(); } catch (Exception e) { Debug.LogException(e); } return new(); }
    public void Save() => File.WriteAllText(FilePath, JsonUtility.ToJson(this, true));
}

/// <summary>Font and colour that fit a background (Content/主题风格.json). One font for each theme.</summary>
[Serializable]
public class PageStyle
{
    public string page = "", font = "Montserrat SemiBold", colour = "#ffffff"; public float glow, shade = .45f; [Serializable] class Table { public PageStyle[] styles = { }; } static PageStyle[] all;
    public static PageStyle For(string page) { if (all == null) { all = new PageStyle[0]; var f = Path.Combine(PageList.Content, "主题风格.json"); try { if (File.Exists(f)) all = JsonUtility.FromJson<Table>(File.ReadAllText(f)).styles; } catch (Exception e) { Debug.LogError("主题风格.json: " + e.Message); } } page = (page ?? "").Replace("（图）", ""); return all.FirstOrDefault(s => s.page == page) ?? ScenePacks.Style(page) ?? new PageStyle(); }   // what the user wrote counts more than what a scene pack brings
    public static void Refresh() => all = null;
}
