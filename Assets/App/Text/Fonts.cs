using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.TextCore.Text;

/// <summary>A font straight from its file. Any .ttf/.otf dropped into Content/字体 can be used by its family name.</summary>
public class FontFile
{
    public const int Size = 72; public FontAsset font; public string path; public float ascent; readonly HashSet<char> none = new();   // ascent: from the top of the line to the base line, as share of the size (as Windows measures it)
    public bool Has(char c) { if (font.characterLookupTable.ContainsKey(c)) return true; if (none.Contains(c)) return false; if (font.TryAddCharacters(c.ToString())) return true; none.Add(c); return false; }
}

public static class Fonts
{
    static Dictionary<string, (string path, float ascent)> index, loose; static readonly Dictionary<string, FontFile> open = new();
    public static IEnumerable<string> Names { get { Index(); return own.OrderBy(x => x); } } static readonly SortedSet<string> own = new();
    static string Key(string n, bool bold) => n.Trim().ToLowerInvariant() + (bold ? "|b" : "|r");
    public static void Refresh() => index = null;
    static void Index()
    {
        if (index != null) return; index = new(); loose = new(); own.Clear();
        foreach (var (dir, mine) in new[] { (Path.Combine(PageList.Content, "字体"), true), (ScenePacks.Root, true), (Environment.GetFolderPath(Environment.SpecialFolder.Fonts), false), (Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft/Windows/Fonts"), false) })
            if (Directory.Exists(dir)) foreach (var f in Directory.EnumerateFiles(dir, "*", mine ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly).Where(f => Path.GetExtension(f).ToLower() is ".ttf" or ".otf" or ".ttc")) try { Read(f, mine); } catch (Exception) { }   // a damaged font file is left out
    }
    static void Read(string file, bool mine)
    {
        using var s = File.OpenRead(file); var r = new BinaryReader(s); int U2() { int a = r.ReadByte(); return a << 8 | r.ReadByte(); } long U4() { long a = U2(); return a << 16 | (uint)U2(); }
        if (U4() == 0x74746366) { s.Position = 12; s.Position = U4() + 4; } int n = U2(); s.Position += 6; long name = 0, os2 = 0, head = 0; for (int i = 0; i < n; i++) { var tag = Encoding.ASCII.GetString(r.ReadBytes(4)); U4(); long o = U4(); U4(); if (tag == "name") name = o; else if (tag == "OS/2") os2 = o; else if (tag == "head") head = o; }
        s.Position = head + 18; float em = U2(); float asc = .9f; if (os2 > 0) { s.Position = os2 + 74; asc = U2() / em; } s.Position = name + 2; int c = U2(), so = U2(); var rec = new List<(int id, string t)>(); var at = new List<(int p, int id, int l, int o)>(); for (int i = 0; i < c; i++) { int p = U2(); U2(); U2(); int id = U2(), l = U2(), o = U2(); if (id is 1 or 2 or 4 or 16 or 17) at.Add((p, id, l, o)); }
        foreach (var (p, id, l, o) in at) { s.Position = name + so + o; var b = r.ReadBytes(l); rec.Add((id, p == 1 ? Encoding.ASCII.GetString(b) : Encoding.BigEndianUnicode.GetString(b))); }
        bool Style(string w) => rec.Any(x => x.id == 2 && x.t.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0); bool bold = Style("bold"); if (Style("italic") || Style("oblique")) { foreach (var (_, t) in rec.Where(x => x.id == 4)) { index.TryAdd(Key(t, bold), (file, asc)); if (mine) own.Add(t); } return; }   // slanted letters only by their full name
        foreach (var (_, t) in rec.Where(x => x.id is 1 or 4)) { index.TryAdd(Key(t, bold), (file, asc)); if (mine && t.Replace(" ", "") is var q && !(q.EndsWith("Regular") && rec.Any(x => x.id == 1 && x.t.Replace(" ", "") + "Regular" == q))) own.Add(t); }
        bool plain = !rec.Any(x => x.id == 17 && x.t != "Regular"); foreach (var (_, t) in rec.Where(x => x.id == 16)) if (plain) loose[Key(t, bold)] = (file, asc); else loose.TryAdd(Key(t, bold), (file, asc));   // the name of the whole family, for any weight
    }
    /// <summary>For signs a font does not have, such as Chinese in a Latin font.</summary>
    public static FontFile Spare => Get("Noto Sans SC");
    public static FontFile Get(string family, bool bold = false)
    {
        var k = Key(family ?? "", bold); if (open.TryGetValue(k, out var f) && f.font && f.font.atlasTexture) return f; Index(); (string path, float ascent) hit = default;
        for (var n = family ?? ""; n.Length > 0 && hit.path == null; n = n.Contains(' ') ? n[..n.LastIndexOf(' ')] : "") if (!index.TryGetValue(Key(n, bold), out hit) && !index.TryGetValue(Key(n, !bold), out hit)) loose.TryGetValue(Key(n, bold), out hit);   // "Bahnschrift SemiBold" is in the file of "Bahnschrift"
        if (hit.path == null && !index.TryGetValue(Key("Noto Sans SC", false), out hit)) hit = index.Values.First();
        var a = FontAsset.CreateFontAsset(hit.path, 0, FontFile.Size, 7, GlyphRenderMode.SDFAA, 1024, 1024); a.isMultiAtlasTexturesEnabled = true; a.hideFlags = HideFlags.DontSave; return open[k] = new FontFile { font = a, path = hit.path, ascent = hit.ascent };   // letters are added as they are needed
    }
}
