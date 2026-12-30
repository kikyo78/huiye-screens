using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using UnityEngine;

/// <summary>Two screens. Each shows a background (scene, film or picture) and a HUD over it. Looks for new pages and layouts whenever the window comes to the front.</summary>
public class App : MonoBehaviour
{
    public class Output
    {
        public Panel panel; public RenderTexture picture; public Page page, right; public Hud hud; public Settings.ScreenSet set; public double since; public bool asleep;
        public RenderTexture work, half0, half1;   // only there while they are needed
        public const string OwnGround = "HUD 自带背景";
    }
    public static App I { get; private set; }
    public readonly Output[] outputs = { new Output { panel = Panel.Cooler }, new Output { panel = Panel.Side } };
    public List<Page> Pages { get; private set; } = new(); public List<Hud> Huds { get; private set; } = new(); public Settings S { get; private set; }
    [StructLayout(LayoutKind.Sequential)] struct Last { public uint size, time; } [DllImport("user32")] static extern bool GetLastInputInfo(ref Last l);
    float saveAt = -1, hudAt = -1; double checkAt; public Sender ToCooler { get; private set; } public Sender ToSide { get; private set; }

    void Awake()
    {
        I = this; Application.runInBackground = true; Hud.Owner[0] = Hud.Owner[1] = null; Application.targetFrameRate = 30; QualitySettings.vSyncCount = 0; S = Settings.Load(); outputs[0].set = S.cooler; outputs[1].set = S.side;
        outputs[0].picture = new RenderTexture(2240, 1080, 0) { name = "水冷屏" }; outputs[0].picture.Create(); MakeSide(); Pages = PageList.Find(); foreach (var p in Pages) Safe(p.WarmUp); Huds = Hud.Find(); foreach (var o in outputs) { Show(o, o.set.page); if (o.set.split) ShowRight(o, o.set.right); }
        Encoder.Choose(); var log = System.IO.Path.Combine(Application.persistentDataPath, "推送记录.txt"); ToCooler = new CoolerSender(System.IO.Path.Combine(Application.streamingAssetsPath, "接收端/stream.jar"), log); var clear = new Texture2D(480, 1920, TextureFormat.RGBA32, false); clear.SetPixels32(new Color32[480 * 1920]); ToSide = new SideSender(clear.EncodeToPNG(), log); Destroy(clear);
        var a = Environment.GetCommandLineArgs(); double Arg(string n) { int i = Array.IndexOf(a, n); return i > 0 && i + 1 < a.Length && double.TryParse(a[i + 1], out var v) ? v : 0; } double c = Arg("-send"), d = Arg("-sendside"); if (c > 0 || S.send) ToCooler.Set(true, c); Guard.Set(S.reopen); if (d > 0 || S.sendSide) ToSide.Set(true, d);   // -send 600: for ten minutes, for tests
    }
    void MakeSide() { PageList.SideWide = S.side.wide; var o = outputs[1]; if (o.picture) o.picture.Release(); if (o.work) { o.work.Release(); Destroy(o.work); o.work = null; } o.picture = S.side.wide ? new RenderTexture(1920, 480, 0) { name = "副屏" } : new RenderTexture(480, 1920, 0) { name = "副屏" }; o.picture.Create(); }
    /// <summary>The side screen stands or lies: scene, HUD and lists change with it.</summary>
    public void Turn(bool wide)
    {
        var o = outputs[1]; if (wide == S.side.wide) return; SaveHuds(); o.set.Put(Mark(o)); var n = o.set.pageOther; o.set.pageOther = o.set.page; if (n == "") n = o.set.page == Output.OwnGround ? "" : o.set.page; o.page?.Close(); o.page = null; o.hud?.Close(); S.side.wide = wide; MakeSide(); Hud.Owner[1] = OwnerOf(Named(o, n));
        if (!o.set.Take(Mark(o)) && !o.set.Take(Mark(o, ""))) { (o.set.hud, o.set.hudOther) = (o.set.hudOther, o.set.hud); (o.set.edited, o.set.editedOther) = (o.set.editedOther, o.set.edited); o.set.hudX = o.set.hudY = 0; o.set.hudZoom = 1; }   // the first time this way round
        o.hud = FirstHud(o); o.set.hud = o.hud?.name ?? "-"; if (!o.set.Has(Mark(o, ""))) o.set.Put(Mark(o, "")); Show(o, n);
    }
    public IEnumerable<Page> For(Panel p) => Pages.Where(x => x.Fits(p));
    /// <summary>Layouts that fit the way the screen stands.</summary>
    public IEnumerable<Hud> HudsFor(Panel p) => Huds.Where(h => h.panel == p && !h.Turned);
    /// <summary>Settings are written a moment after the last change, not for every step of a slider.</summary>
    public void Changed() => saveAt = Time.unscaledTime + 1;
    /// <summary>A page that cannot be opened stays black and says why; it must not take the rest of the program away.</summary>
    static void Open(Output o, Page p) { if (p == null || o.asleep) return; try { p.Open(o.panel); } catch (Exception e) { Debug.LogError(e.Message); Window.Tell(e.Message); } }
    public void Show(Output o, string name)
    {
        bool own = name == Output.OwnGround; var next = own ? null : Named(o, name); if (!own && next == o.page && next != null) return;
        if (next != null && next == o.right) { if (o.page is FilePage) { (o.page, o.right) = (o.right, o.page); o.set.before = o.right.Name; o.set.page = o.page.Name; o.set.right = o.right.Name; o.since = Time.unscaledTimeAsDouble; Changed(); return; } o.right.Close(); o.right = null; }   // it is already open on the right face: they change places
        if (o.page != null && next != null) o.set.before = o.page.Name; o.page?.Close(); o.page = next; o.since = Time.unscaledTimeAsDouble; o.set.page = own ? name : next?.Name ?? ""; Open(o, next); Writing(o); if (o.hud != null) { o.hud.Close(); o.hud.Open(next == null && !o.asleep); } Changed();
    }
    Page Named(Output o, string name) => For(o.panel).FirstOrDefault(x => x.Name == name) ?? For(o.panel).FirstOrDefault();
    static string OwnerOf(Page p) => p == null ? Output.OwnGround : p is FilePage ? "" : p.Name;
    static string Mark(Output o, string owner = null) => (o.panel == Panel.Side && PageList.SideWide ? "横放 " : "") + (owner ?? Hud.Owner[(int)o.panel]);   // the name its writing is put aside under
    public int Swaps { get; private set; }   // counts how often other writing came with a page: the window then forgets its steps of undo
    /// <summary>Every scene keeps its own writing, films and pictures share one. Puts the old page's away and brings the new page's; a scene that has none yet starts with the shared one.</summary>
    void Writing(Output o)
    {
        string was = Hud.Owner[(int)o.panel], now = OwnerOf(o.page), from = was; if (was == now) return; if (was == null) { Hud.Owner[(int)o.panel] = now; o.hud = FirstHud(o); if (!o.set.Has(Mark(o, ""))) o.set.Put(Mark(o, "")); return; }   // at the start: what is set counts
        SaveHuds(); o.set.Put(Mark(o)); o.hud?.Close(); Hud.Owner[(int)o.panel] = now; bool theme = was == Output.OwnGround;   // a theme chosen before a film or picture stays over it
        if (theme && now == "" || !o.set.Take(Mark(o))) { if (o.page is { OwnReadouts: true }) { o.set.hud = "-"; o.set.edited = false; from = null; } else if (!theme && o.set.Take(Mark(o, ""))) from = ""; } else from = null; o.hud = FirstHud(o, from); Swaps++;
    }
    /// <summary>Shows a template. Changes the user makes go into a working copy (see Edited).</summary>
    public void ShowHud(Output o, string name)
    {
        var next = HudsFor(o.panel).FirstOrDefault(x => x.name == name); o.hud?.Close(); o.hud = next; o.set.hud = next?.name ?? "-";   // "-": no text, chosen by the user
        o.set.edited = false; next?.Open(o.page == null && o.set.page == Output.OwnGround); Changed();
    }
    /// <summary>The layout was changed: from now on the working copy counts; it is saved a moment later.</summary>
    public void Edited(Output o) { if (o.hud == null) return; if (!o.set.edited || o.hud.dir != Hud.WorkDir(o.panel)) { var w = o.hud.WorkCopy(); if (w != o.hud) { w.Open(o.page == null); o.hud = w; } o.set.edited = true; } hudAt = Time.unscaledTime + 1; Changed(); }
    /// <summary>from: the page whose changed layout is copied for this one; without it only if this one has no copy yet (settings of an older version).</summary>
    Hud FirstHud(Output o, string from = null)
    {
        var d = Hud.WorkDir(o.panel); var c = Hud.WorkDir(o.panel, from ?? ""); if (o.set.edited && c != d && System.IO.Directory.Exists(c) && (from != null || !System.IO.Directory.Exists(d))) { if (System.IO.Directory.Exists(d)) System.IO.Directory.Delete(d, true); System.IO.Directory.CreateDirectory(d); foreach (var f in System.IO.Directory.GetFiles(c)) System.IO.File.Copy(f, System.IO.Path.Combine(d, System.IO.Path.GetFileName(f))); }
        if (o.set.edited && System.IO.File.Exists(System.IO.Path.Combine(d, "theme.json"))) try { var t = JsonUtility.FromJson<Hud.Theme>(System.IO.File.ReadAllText(System.IO.Path.Combine(d, "theme.json"))); return new Hud(o.panel, d, o.set.hud, !t.foreign, t.films); } catch (Exception e) { Debug.LogException(e); } o.set.edited = false; if (o.set.hud == "-") return null; return HudsFor(o.panel).FirstOrDefault(x => x.name == o.set.hud) ?? HudsFor(o.panel).FirstOrDefault(x => x.own);
    }
    void SaveHuds() { hudAt = -1; foreach (var o in outputs) if (o.set.edited && o.hud != null && o.hud.dir == Hud.WorkDir(o.panel)) o.hud.Save(o.hud.dir); }
    /// <summary>name "": the right face shows the same as the left again.</summary>
    public void ShowRight(Output o, string name) { var next = For(o.panel).FirstOrDefault(x => x is FilePage && x.Name == name); if (next == o.right || next == o.page) return; o.right?.Close(); o.right = next; o.set.right = next?.Name ?? ""; Open(o, next); Changed(); }
    public Hud.Look LookFor(Output o)
    {
        var s = PageStyle.For(o.page?.Name); ColorUtility.TryParseHtmlString(string.IsNullOrEmpty(o.set.colour) ? s.colour : o.set.colour, out var c); bool dark = o.page?.Bright ?? false; Color ink = new(.09f, .08f, .06f), light = new(.96f, .90f, .80f);
        return new Hud.Look { ink = dark ? ink : light, paper = dark ? light : ink, accent = new Color(1, .64f, .30f), theme = c, font = string.IsNullOrEmpty(o.set.font) ? s.font : o.set.font, glow = s.glow * o.set.glow, shade = s.shade, cell = o.panel == Panel.Cooler ? o.page?.Cell ?? 1 : 1 };
    }
    void LateUpdate()
    {
        LookForPacks();
        Readings.Fahrenheit = S.fahrenheit; WindowsReadings.Network = S.network; WeatherReadings.On = S.weather; WeatherReadings.City = (S.city ?? "").Trim(); WeatherReadings.Look = S.rainLook; WeatherReadings.Amount = S.rainAmount; Readings.Tick(); ScenePage.Hour = S.hourLoop ? Hours.Loop(S.loopMinutes) : S.hour; ScenePage.Wind = S.wind; ScenePage.Haze = S.haze; ScenePage.WallSway = S.wallSway; ScenePage.SwayWeather = S.swayWeather; Wall.Colour = S.wallColour; Wall.Bright = S.wallBright; Wall.AllDay = S.wallAllDay;
        if (saveAt > 0 && Time.unscaledTime > saveAt) { saveAt = -1; S.Save(); } if (hudAt > 0 && Time.unscaledTime > hudAt) SaveHuds(); if (Time.unscaledTimeAsDouble > checkAt) { checkAt = Time.unscaledTimeAsDouble + 1; Safe(EverySecond); } foreach (var o in outputs) if (!o.asleep) Safe(() => Draw(o)); ToCooler.Frame(outputs[0].picture); ToSide.Frame(outputs[1].picture, S.side.wide);
    }
    string failed = ""; void Safe(Action a) { try { a(); } catch (Exception e) { if (e.Message != failed) Debug.LogException(e); failed = e.Message; } }   // one broken page must not take the other screen away; told once
    void EverySecond()
    {
        var l = new Last { size = 8 }; bool idle = S.sleepMinutes > 0 && GetLastInputInfo(ref l) && unchecked((uint)Environment.TickCount - l.time) > S.sleepMinutes * 60000u;
        foreach (var o in outputs)
        {
            if (idle != o.asleep) { o.asleep = idle; bool own = o.page == null && o.set.page == Output.OwnGround; if (idle) { o.page?.Close(); o.right?.Close(); o.hud?.Close(); Black(o.picture); } else { Open(o, o.page); if (o.set.split) Open(o, o.right); if (o.hud != null) { o.hud.Close(); o.hud.Open(own); } } }   // asleep: black, nothing is drawn
            if (!o.set.split && o.right != null) { o.right.Close(); o.right = null; } if (idle) continue; double on = Time.unscaledTimeAsDouble - o.since;
            if (o.set.play > 0 && o.page != null && on > o.set.minutes * 60) { var l2 = For(o.panel).Where(p => p != o.right && (o.set.list.Count > 0 ? o.set.list.Contains(p.Name) : p.Group == o.page.Group)).ToList(); if (l2.Count > 1) { int i = l2.IndexOf(o.page); Show(o, l2[o.set.play == 1 ? (i + 1) % l2.Count : (i + UnityEngine.Random.Range(1, l2.Count)) % l2.Count].Name); } o.since = Time.unscaledTimeAsDouble; }
            else if (S.burnIn && o.set.play == 0 && o.page != null && !o.page.OwnBurnIn && on > 3600) { var b = o.set.before != "" && o.set.before != o.page.Name && For(o.panel).Any(p => p.Name == o.set.before && p != o.right) ? o.set.before : For(o.panel).FirstOrDefault(p => p != o.page && p != o.right && p.Group == o.page.Group)?.Name; if (b != null) Show(o, b); }   // against burnt-in pictures: every hour the two pages used last change places
        }
        Application.targetFrameRate = idle ? 4 : 30;
    }
    static RenderTexture Need(ref RenderTexture t, bool need, int w, int h) { if (need && !t) { t = new RenderTexture(w, h, 0); t.Create(); } if (!need && t) { t.Release(); Destroy(t); t = null; } return t; }
    static void Black(RenderTexture t) { var a = RenderTexture.active; RenderTexture.active = t; GL.Clear(false, true, Color.black); RenderTexture.active = a; }
    /// <summary>Background, its mirror or filter, the writing over it (never mirrored), brightness, and turned as the screen is mounted.</summary>
    void Draw(Output o)
    {
        var s = o.set; int w = o.picture.width, h = o.picture.height; int filter = s.filter; float k = s.filterStrength; if (filter == 0 && o.panel == Panel.Side && o.page is ScenePage sp && sp.SideRain && WeatherReadings.Rain > .02f) { filter = 1; k = .8f * WeatherReadings.Rain; }   // rain outside: the frosted glass of the side screen gets wet
        bool split = s.split && o.right != null && o.page is FilePage, change = s.mirror || filter > 0; Need(ref o.work, change || s.turn, w, h); Need(ref o.half0, split, w / 2, h); Need(ref o.half1, split, w / 2, h); var m = Pen.Mat; var ground = change ? o.work : o.picture;
        Black(ground); if (split) { Black(o.half0); Black(o.half1); o.page.Draw(o.half0); o.right.Draw(o.half1); Graphics.CopyTexture(o.half0, 0, 0, 0, 0, w / 2, h, ground, 0, 0, 0, 0); Graphics.CopyTexture(o.half1, 0, 0, 0, 0, w / 2, h, ground, 0, 0, w / 2, 0); } else o.page?.Draw(ground);
        if (change) { m.SetVector("_End", new Vector4(o.page?.Cell ?? 1, s.mirror ? 1 : 0, 0, filter)); m.SetVector("_Rain", new Vector4(k, (float)(Time.timeAsDouble % (1000 * Math.PI)), w, h)); Graphics.Blit(o.work, o.picture, m, 5); }
        // the cooler has an AMOLED panel: the text wanders by a few pixels, so slowly that nobody sees it, and does not burn in at one place
        var look = LookFor(o); double min = o.panel == Panel.Cooler ? Time.timeAsDouble / 60 : 0; float step = Mathf.Max(1, look.cell); float Wander(double speed) => Mathf.Round(12 * (float)Math.Sin(min * speed) / step) * step;
        o.hud?.Draw(o.picture, look, s.hudX * w + Wander(.21), s.hudY * h + Wander(.13), s.hudZoom); if (s.bright < 1) { Pen.Begin(o.picture, w, h); Pen.Box(0, 0, w, h, new Color(0, 0, 0, 1 - s.bright)); Pen.End(); }
        if (s.turn) { Graphics.CopyTexture(o.picture, o.work); m.SetVector("_End", new Vector4(0, 0, 1, 0)); Graphics.Blit(o.work, o.picture, m, 5); }
    }
    void OnApplicationFocus(bool front) { if (front && Pages.Count > 0) Refresh(); }
    /// <summary>Looks for new files.</summary>
    public void Refresh()
    {
        Fonts.Refresh(); PageStyle.Refresh();
        Pages = PageList.Find().Select(n => Pages.FirstOrDefault(p => p.Name == n.Name && p.GetType() == n.GetType() && p.Fits(Panel.Cooler) == n.Fits(Panel.Cooler) && p.Made == n.Made) ?? n).ToList(); Huds = Hud.Find().Select(n => Huds.FirstOrDefault(p => p.dir == n.dir && (!p.own || outputs.Any(o => o.hud == p))) ?? n).ToList();   // what is open stays as it is
        // a newer version of a scene that is shown: close it on both screens first, only then is the old one out of memory
        var old = outputs.Where(o => o.page is ScenePage && !Pages.Contains(o.page) && Pages.Any(p => p.Name == o.page.Name)).ToList(); foreach (var o in old) { o.page.Close(); o.page = null; } foreach (var o in old) Show(o, o.set.page);
    }
    /// <summary>Deletes backgrounds: films and pictures for good, scenes (a folder with all its pages) into the recycle bin. What a screen shows of them is closed first.</summary>
    public void Remove(IEnumerable<string> homes) => StartCoroutine(Removing(homes.ToHashSet()));
    System.Collections.IEnumerator Removing(HashSet<string> homes)
    {
        bool Gone(Page p) => p != null && homes.Contains(p.Home);
        foreach (var o in outputs) if (Gone(o.page) || Gone(o.right)) { ShowRight(o, ""); if (Gone(o.page)) { var l = For(o.panel).Where(p => !Gone(p)).ToList(); Show(o, (l.FirstOrDefault(p => p.Name == o.set.before) ?? l.FirstOrDefault())?.Name ?? Output.OwnGround); } }
        yield return new WaitForSecondsRealtime(.5f);   // a film lets go of its file only after this frame
        bool Away(string h) { if (Pages.FirstOrDefault(p => p.Home == h) is not FilePage f) return Bin.Put(h); try { System.IO.File.Delete(h); if (f.Thumb != h && System.IO.File.Exists(f.Thumb)) System.IO.File.Delete(f.Thumb); return true; } catch (Exception e) { Debug.LogError(h + ": " + e.Message); return false; } }
        var live = homes.Where(LivePacks.Has).ToList(); var left = homes.Except(live).Where(h => !Away(h)).Select(System.IO.Path.GetFileNameWithoutExtension).ToList();
        if (live.Count > 0) { LivePacks.Later(live); againAt = Time.unscaledTime + 3; Window.Tell("删实时场景，马上自动重开一次"); } if (left.Count > 0) Window.Tell("没删掉：" + string.Join("、", left)); Refresh();
    }
    float packsAt = 5, againAt;
    /// <summary>Every five seconds: was a real-time scene put there or taken away? Then the program starts once more, by itself.</summary>
    void LookForPacks()
    {
        float t = Time.unscaledTime; if (againAt > 0) { if (t > againAt) { againAt = float.MaxValue; LivePacks.After(); Window.Leave(); } return; }
        if (t < packsAt) return; packsAt = t + 5; try { if (LivePacks.Changed()) { againAt = t + 3; Window.Tell("实时场景有变化，马上自动重开一次"); } } catch (Exception e) { Debug.LogError("实时场景: " + e.Message); packsAt = t + 600; }
    }
    void OnDestroy() { Guard.Set(false); ToCooler?.Close(); ToSide?.Close(); if (saveAt > 0) S.Save(); if (hudAt > 0) SaveHuds(); foreach (var o in outputs) { o.page?.Close(); o.right?.Close(); o.hud?.Close(); if (o.picture) o.picture.Release(); } Readings.Close(); }
}
