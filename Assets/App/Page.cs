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
    public virtual int Cell => 1;                     // pixel style: size of a pixel block; text that is laid over the page uses it too
    public virtual void Open(Panel p) { }
    public abstract void Draw(RenderTexture screen);   // every frame, while it is shown
    public virtual void Close() { }
}

/// <summary>Makes several pages, for example one for each file in a folder. Found in the same way as Page.</summary>
public abstract class PageSource { public abstract IEnumerable<Page> Pages(); }

public static class PageList
{
    public static bool SideWide;   // the side screen lies on its side
    /// <summary>Media that can be added to the finished program without building it again: drop files in, switch back to the window.</summary>
    public static string Content => Path.Combine(Application.streamingAssetsPath, "Content");
    public static IEnumerable<string> Files(string folder, params string[] ext) { var d = Path.Combine(Content, folder); return Directory.Exists(d) ? Directory.EnumerateFiles(d).Where(f => ext.Contains(Path.GetExtension(f).ToLower())).OrderBy(f => f) : Enumerable.Empty<string>(); }
    public static List<T> Make<T>() => UnityEngine.Assemblies.CurrentAssemblies.GetLoadedAssemblies().Where(a => a.GetName().Name == "Assembly-CSharp" || a.GetReferencedAssemblies().Any(r => r.Name == "Assembly-CSharp")).SelectMany(a => a.GetTypes()).Where(t => typeof(T).IsAssignableFrom(t) && !t.IsAbstract && t.GetConstructor(Type.EmptyTypes) != null).Select(t => (T)Activator.CreateInstance(t)).ToList();
    public static List<Page> Find()
    {
        var l = Make<Page>();
        foreach (var s in Make<PageSource>()) try { l.AddRange(s.Pages()); } catch (Exception e) { Debug.LogException(e); }   // one broken source must not take the others away
        return l;
    }
}
