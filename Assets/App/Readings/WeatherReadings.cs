using System;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.Networking;

/// <summary>
/// The weather where the user is, from Open-Meteo (free, no key; data CC BY 4.0, named in the settings). Where: the city written in the settings,
/// else the city of the IP address (ipwho.is, then geojs.io). Only that place, rounded to 0.1 degree (about 10 km), goes to the weather service. Off (On = false): nothing is sent.
/// One request at a time, driven from Read (main thread): the forecast every 30 minutes, the place again every 6 hours; after a failure 15 s, 30 s ... up to 10 minutes. Older than 3 hours: "--".
/// Numbers: WEATHERTEMP, TODAYHITEMP, TODAYLOTEMP, RAINPROB (today), RAIN1..RAIN12 (% for the next hours), RAINH1..RAINH12 (their hour); words: Sky, Place.
/// </summary>
public class WeatherReadings : ReadingSource
{
    public static bool On; public static string City = "", Place = "", Sky = ""; public static int Look; public static float Amount = 1;   // Amount: how hard it rains when Look is 1. City: from the settings, "" = by the IP address. Look: 0 rain in the scene as outside, 1 always, 2 never
    static float from, aim, target, bFrom, bAim = -1, breeze = -1, cFrom, cAim = -1, clouds = -1; static double since = -99, bSince = -99, cSince = -99;   // breeze: 0..1 from the wind speed, clouds: 0..1 from the cloud cover, -1 = not known
    /// <summary>0..1, how hard it rains in the scene; follows the weather slowly (20 s).</summary>
    public static float Rain => Mathf.Lerp(from, aim, (float)Math.Min(1, Math.Max(0, (Time.realtimeSinceStartupAsDouble - since) / 20)));
    /// <summary>The wind outside for leaves behind glass: 0 calm .. 1 storm (from km/h, eased over 30 s); -1 = not known (weather off or old). Gusty: 0..1.</summary>
    public static float Breeze => bAim < 0 ? -1 : Mathf.Lerp(bFrom < 0 ? bAim : bFrom, bAim, (float)Math.Min(1, Math.Max(0, (Time.realtimeSinceStartupAsDouble - bSince) / 30)));
    public static float Gusty;
    /// <summary>How much of the sky is covered: 0 clear .. 1 overcast (eased over 60 s); -1 = not known (weather off or old).</summary>
    public static float Cloud => cAim < 0 ? -1 : Mathf.Lerp(cFrom < 0 ? cAim : cFrom, cAim, (float)Math.Min(1, Math.Max(0, (Time.realtimeSinceStartupAsDouble - cSince) / 60)));

    [Serializable] class Ip { public bool success; public string city = ""; public float latitude = float.NaN, longitude = float.NaN; }
    [Serializable] class GeoJs { public string city = "", latitude = "", longitude = ""; }
    [Serializable] class Found { public Spot[] results; } [Serializable] class Spot { public string name = ""; public float latitude, longitude; }
    [Serializable] class Forecast { public int utc_offset_seconds; public Now current; public Hours hourly; public Days daily; }
    [Serializable] class Now { public float temperature_2m, precipitation, wind_speed_10m = -999, wind_gusts_10m = -999, cloud_cover = -999; public int weather_code = -1; }
    [Serializable] class Hours { public string[] time = { }; public float[] precipitation_probability = { }; }
    [Serializable] class Days { public string[] time = { }; public int[] weather_code = { }; public float[] temperature_2m_max = { }, temperature_2m_min = { }, precipitation_probability_max = { }; }

    UnityWebRequest req; string step = "", wanted = "", placeFor = null, ipCity = ""; float lat = float.NaN, lon = float.NaN; double wantedAt; int fails; DateTime placeAt, nextTry, got; Forecast f;
    const string Api = "https://api.open-meteo.com/v1/forecast", Names = "https://geocoding-api.open-meteo.com/v1/search?language=zh&format=json&count=", IpWho = "https://ipwho.is/?fields=success,city,latitude,longitude";

    public override void Read()
    {
        double t = Time.realtimeSinceStartupAsDouble; var now = DateTime.UtcNow;
        if (!On) { Close(); f = null; placeFor = null; Place = ""; }
        else if (req != null) { if (!req.isDone) return; var ok = req.result == UnityWebRequest.Result.Success; var text = ok ? req.downloadHandler.text : ""; req.Dispose(); req = null; try { Done(ok, text); } catch (Exception e) { Debug.LogWarning("weather: " + e.Message); if (step == "name") Where(lat, lon, ipCity); else if (step == "forecast") Fail(); else Lost(); } }
        if (On && req == null)
        {
            if (City != wanted) { wanted = City; wantedAt = t; nextTry = default; }   // wait until the user has stopped typing
            if (now >= nextTry)
            {
                if (placeFor != wanted && t - wantedAt > 2) { placeFor = wanted; lat = lon = float.NaN; f = null; Place = ""; if (wanted != "") Get("city", Names + "1&name=" + UnityWebRequest.EscapeURL(wanted)); else Get("ip", IpWho); }
                else if (wanted == "" && placeFor == "" && (now - placeAt).TotalHours > 6) Get("ip", IpWho);
                else if (placeFor == wanted && !float.IsNaN(lat) && (f == null || (now - got).TotalMinutes >= 30)) Get("forecast", Api + "?latitude=" + R(lat) + "&longitude=" + R(lon) + "&current=temperature_2m,weather_code,precipitation,wind_speed_10m,wind_gusts_10m,cloud_cover&hourly=precipitation_probability&daily=weather_code,temperature_2m_max,temperature_2m_min,precipitation_probability_max&timezone=auto&forecast_days=2");
            }
        }
        Show(now);
        float a = Look == 1 ? Mathf.Clamp01(Amount) : Look == 2 ? 0 : target; if (Mathf.Abs(a - aim) > .01f) { from = Rain; since = Time.realtimeSinceStartupAsDouble; aim = a; }   // a new aim: go there from where it is now
        if (Mathf.Abs(breeze - bAim) > .01f) { bFrom = Breeze; bSince = Time.realtimeSinceStartupAsDouble; bAim = breeze; }
        if (Mathf.Abs(clouds - cAim) > .01f) { cFrom = Cloud; cSince = Time.realtimeSinceStartupAsDouble; cAim = clouds; }
    }
    static string R(float v) => (Mathf.Round(v * 10) / 10).ToString("F1", CultureInfo.InvariantCulture);
    void Get(string s, string url) { step = s; req = UnityWebRequest.Get(url); req.timeout = 15; req.SendWebRequest(); }
    void Fail() => nextTry = DateTime.UtcNow.AddSeconds(Mathf.Min(600, 15 << Mathf.Min(fails++, 6)));   // 15 s, 30 s ... 10 min: at start the network is often not up yet
    void Lost() { if (float.IsNaN(lat)) placeFor = null; else placeAt = DateTime.UtcNow; Fail(); }   // no place yet: look again later; an old place is kept for 6 more hours
    void Where(float a, float b, string name) { lat = a; lon = b; Place = name; placeAt = DateTime.UtcNow; nextTry = default; fails = 0; }
    static string NoNull(string s) => Regex.Replace(s, @"\bnull\b", "-999");   // JsonUtility cannot read null in a list of numbers

    void Done(bool ok, string text)
    {
        if (!ok) { if (step == "ip") { Get("ip2", "https://get.geojs.io/v1/ip/geo.json"); return; } if (step == "name") { Where(lat, lon, ipCity); return; } if (step is "city" or "ip2") Lost(); else Fail(); return; }
        switch (step)
        {
            case "city": { var r = JsonUtility.FromJson<Found>(text); if (r?.results is { Length: > 0 }) Where(r.results[0].latitude, r.results[0].longitude, r.results[0].name); else { Lost(); Place = "找不到“" + wanted + "”"; placeFor = wanted; nextTry = DateTime.UtcNow.AddHours(6); } break; }   // a name not found stays not found: try again when it is changed
            case "ip": { var r = JsonUtility.FromJson<Ip>(text); if (r != null && r.success && !float.IsNaN(r.latitude)) Named(r.latitude, r.longitude, r.city); else Get("ip2", "https://get.geojs.io/v1/ip/geo.json"); break; }
            case "ip2": { var r = JsonUtility.FromJson<GeoJs>(text); if (r != null && float.TryParse(r.latitude, NumberStyles.Float, CultureInfo.InvariantCulture, out var a) && float.TryParse(r.longitude, NumberStyles.Float, CultureInfo.InvariantCulture, out var b)) Named(a, b, r.city); else Lost(); break; }
            case "name":   // the city of the IP address in Chinese: the nearest place of that name, if it is near
            {
                var s = JsonUtility.FromJson<Found>(text)?.results?.OrderBy(q => (q.latitude - lat) * (q.latitude - lat) + (q.longitude - lon) * (q.longitude - lon)).FirstOrDefault();
                Where(lat, lon, s != null && Mathf.Abs(s.latitude - lat) < .5f && Mathf.Abs(s.longitude - lon) < .5f ? s.name : ipCity); break;
            }
            case "forecast": { var r = JsonUtility.FromJson<Forecast>(NoNull(text)); if (r?.daily?.time is { Length: > 0 } && r.hourly?.time is { Length: > 0 } && r.current != null) { f = r; got = DateTime.UtcNow; fails = 0; } else Fail(); break; }
        }
    }
    void Named(float a, float b, string city)
    {
        if (!(Mathf.Abs(a - lat) < .05f && Mathf.Abs(b - lon) < .05f)) got = default;   // moved: fetch the forecast of the new place at once
        lat = a; lon = b; ipCity = city ?? ""; if (ipCity == "") Where(a, b, "IP 定位"); else Get("name", Names + "10&name=" + UnityWebRequest.EscapeURL(ipCity));
    }

    void Show(DateTime now)
    {
        bool fresh = f != null && (now - got).TotalHours < 3; float N(float v) => fresh && v > -900 ? v : float.NaN;
        var here = now.AddSeconds(f?.utc_offset_seconds ?? 0); string day = here.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), hour = here.ToString("yyyy-MM-dd'T'HH", CultureInfo.InvariantCulture);   // the clock of that place
        int d = f == null ? -1 : Array.IndexOf(f.daily.time, day), h = f == null ? -1 : Array.FindIndex(f.hourly.time, s => s.StartsWith(hour, StringComparison.Ordinal));
        float At(float[] a, int i) => a != null && i >= 0 && i < a.Length ? N(a[i]) : float.NaN;
        Readings.Set("WEATHERTEMP", fresh ? N(f.current.temperature_2m) : float.NaN); Readings.Set("TODAYHITEMP", At(f?.daily.temperature_2m_max, d)); Readings.Set("TODAYLOTEMP", At(f?.daily.temperature_2m_min, d)); Readings.Set("RAINPROB", At(f?.daily.precipitation_probability_max, d));
        for (int k = 0; k < 12; k++)
        {
            int i = h + k; bool has = fresh && h >= 0 && i < f.hourly.time.Length && f.hourly.time[i].Length >= 13;
            Readings.Set("RAIN" + (k + 1), has ? At(f.hourly.precipitation_probability, i) : float.NaN); Readings.Set("RAINH" + (k + 1), has ? int.Parse(f.hourly.time[i].Substring(11, 2), CultureInfo.InvariantCulture) : float.NaN);
        }
        int code = fresh ? f.current.weather_code : -1; Sky = Words(code); target = fresh ? Wet(code, f.current.precipitation) : 0;
        float ws = fresh ? N(f.current.wind_speed_10m) : float.NaN, wg = fresh ? N(f.current.wind_gusts_10m) : float.NaN; Readings.Set("WINDSPEED", ws); Readings.Set("WINDGUST", wg);
        breeze = float.IsNaN(ws) ? -1 : Mathf.Clamp01((ws - 2) / 38); Gusty = float.IsNaN(wg) || float.IsNaN(ws) ? .5f : Mathf.Clamp01((wg - ws) / 25);   // 2 km/h: still; 40 km/h: a storm
        float cc = fresh ? N(f.current.cloud_cover) : float.NaN; clouds = float.IsNaN(cc) ? -1 : Mathf.Clamp01(cc / 100);
    }
    /// <summary>WMO weather code in words.</summary>
    static string Words(int c) => c switch { 0 => "晴", 1 => "晴间多云", 2 => "多云", 3 => "阴", 45 or 48 => "雾", 51 or 53 or 55 => "毛毛雨", 56 or 57 => "冻毛毛雨", 61 => "小雨", 63 => "中雨", 65 => "大雨", 66 or 67 => "冻雨", 71 => "小雪", 73 => "中雪", 75 => "大雪", 77 => "米雪", 80 => "阵雨", 81 => "中阵雨", 82 => "强阵雨", 85 or 86 => "阵雪", 95 => "雷雨", 96 or 99 => "雷雨冰雹", _ => "" };
    /// <summary>How hard it rains, 0..1 (snow is not rain here).</summary>
    static float Wet(int c, float mm) { float k = c switch { 51 => .2f, 53 => .3f, 55 => .4f, 56 or 57 => .3f, 61 => .45f, 63 => .7f, 65 => 1, 66 => .5f, 67 => .8f, 80 => .5f, 81 => .75f, 82 => 1, 95 => .9f, 96 or 99 => 1, _ => 0 }; return k > 0 ? Mathf.Max(k, Mathf.Clamp01(mm / 4)) : 0; }
    public override void Close() { req?.Abort(); req?.Dispose(); req = null; }
}
