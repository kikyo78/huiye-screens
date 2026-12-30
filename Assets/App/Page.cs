using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

public enum Panel { Cooler, Side }   // 水冷屏 2240x1080, 副屏 480x1920（竖放）或 1920x480（横放）

/// <summary>
/// Something a screen can show. To add your own: write a class that derives from Page and has no constructor arguments.
/// It is found at start and appears in the list by itself; nothing else has to change. Put it in Assets/App/Pages.
/// </summary>
public abstract class Page
{
    public abstract string Name { get; }
    public virtual string Group => "场景";            // where it stands in the list of the window
    public virtual string Thumb => "";                // small picture for the list, if there is one
    public virtual bool Fits(Panel p) => true;
    public virtual bool Bright => false;              // the ground is bright: writing that is set to 'auto' becomes dark
    public virtual DateTime Made => default;          // changes when its files are replaced by a newer version
    public virtual string Home => LivePacks.Folder(GetType().Assembly) ?? "";   // the file or folder it lives in: what is deleted when the user deletes it in the window; "": it is part of the program
    public virtual int Cell => 1;                     // pixel style: size of a pixel block; text that is laid over the page uses it too
    public virtual bool OwnBurnIn => false;           // it moves its picture itself against burnt-in pictures: the hourly change of pages leaves it alone
    public virtual bool OwnReadouts => false;         // time and temperatures are part of its picture: the first time it opens without writing over it; what the user picks afterwards is kept
    public virtual bool ShowsHour => false;           // its light follows ScenePage.Hour: the time can be set in the scene options
    public virtual bool ShowsRain => false;           // it can rain in it (WeatherReadings.Rain): the rain can be set in the scene options
    /// <summary>Called once for every page when the program starts, before anything is sent to a screen: for work that would make the first Open stutter.</summary>
    public virtual void WarmUp() { }
    public virtual void Open(Panel p) { }
    public abstract void Draw(RenderTexture screen);   // every frame, while it is shown
    public virtual void Close() { }
    /// <summary>The page's own options in the window, under the screen's options. A page with nothing to set draws nothing.</summary>
    public virtual void Options(PageOptions o) { }
}

/// <summary>Makes several pages, for example one for each file in a folder. Found in the same way as Page.</summary>
public abstract class PageSource { public abstract IEnumerable<Page> Pages(); }

/// <summary>What a page can put into the window's options column (Page.Options): rows in the window's own style, one under the other.
/// Each returns true when the user changed something.</summary>
public interface PageOptions
{
    void Section(string name);
    void Note(string text);
    bool Toggle(string name, ref bool on);
    bool Amount(string id, string name, ref float v, float min, float max, Func<float, string> show = null);
    bool Choice(string name, string[] options, ref int v);
    bool Button(string name);
}

public static class PageList
{
    public static bool SideWide;   // the side screen lies on its side
    /// <summary>Media that can be added to the finished program without building it again: drop files in, switch back to the window.</summary>
    public static string Content => Path.Combine(Application.streamingAssetsPath, "Content");
    public static IEnumerable<string> Files(string folder, params string[] ext) { var d = Path.Combine(Content, folder); return Directory.Exists(d) ? Directory.EnumerateFiles(d).Where(f => ext.Contains(Path.GetExtension(f).ToLower())).OrderBy(f => f) : Enumerable.Empty<string>(); }
    public static List<T> Make<T>() where T : class => UnityEngine.Assemblies.CurrentAssemblies.GetLoadedAssemblies().Where(a => a == typeof(Page).Assembly || a.GetReferencedAssemblies().Any(r => r.Name == LivePacks.NameOf(typeof(Page).Assembly))).SelectMany(Types).Where(t => typeof(T).IsAssignableFrom(t) && !t.IsAbstract && t.GetConstructor(Type.EmptyTypes) != null).Select(One<T>).Where(p => p != null).ToList();
    static T One<T>(Type t) where T : class { try { return (T)Activator.CreateInstance(t); } catch (Exception e) { Debug.LogError(t + ": " + (e.InnerException ?? e).Message); return null; } }   // one broken scene must not take the others away
    /// <summary>All classes of a program part. A real-time scene that was made for another version of the program is left out, the others stay.</summary>
    public static Type[] Types(System.Reflection.Assembly a) { try { return a.GetTypes(); } catch (System.Reflection.ReflectionTypeLoadException e) { Debug.LogError(LivePacks.NameOf(a) + ": " + e.LoaderExceptions.FirstOrDefault()?.Message); return Type.EmptyTypes; } }
    public static List<Page> Find()
    {
        var l = Make<Page>();
        foreach (var s in Make<PageSource>()) try { l.AddRange(s.Pages()); } catch (Exception e) { Debug.LogException(e); }   // one broken source must not take the others away
        l.RemoveAll(p => p.Home != "" && !File.Exists(p.Home) && !Directory.Exists(p.Home)); return l;   // a real-time scene that was just deleted: its code is there until the program starts again
    }
}
