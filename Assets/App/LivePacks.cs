using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEngine;
using Debug = UnityEngine.Debug;

/// <summary>
/// Real-time scenes that live outside the program: Content/实时场景/(name)/ with 场景.dll (its Page classes), 场景.bundle (its models and pictures) and perhaps 缩略图.
/// Put the folder there and the scene is in the list, take it away and it is gone; the program is not built again.
/// Unlike a .huiye pack it contains a program. So nothing here unpacks or fetches one: it only counts when the user has put the folder there by hand.
/// Unity serializes (JsonUtility with nested classes, ScriptableObjects, scripts on prefabs) only code that it knew when it started. So the dll is copied to Managed and written into ScriptingAssemblies.json, and the program starts once more when that has changed.
/// </summary>
public static class LivePacks
{
    [Serializable] class Listed { public List<string> names; public List<int> types; }
    static string Root => Path.Combine(PageList.Content, "实时场景"); static string Managed => Path.Combine(Application.dataPath, "Managed");
    static string Ours => Path.Combine(Managed, "实时场景.txt");   // the dlls in Managed that came from a pack, one name in a line
    static readonly Dictionary<string, string> dirs = new(); static readonly Dictionary<string, AssetBundle> bundles = new(); const string Again = "-packsdone";

    /// <summary>The folder this code came from; null: it is built into the program.</summary>
    public static string Folder(Assembly a) => dirs.GetValueOrDefault(NameOf(a));
    /// <summary>The bundle of the pack this code came from, opened when first asked for; null: built in, use Resources.</summary>
    public static AssetBundle Bundle(Assembly a)
    {
        var n = NameOf(a); if (!dirs.TryGetValue(n, out var d)) return null; if (bundles.TryGetValue(n, out var b) && b) return b;
        b = AssetBundle.LoadFromFile(Path.Combine(d, "场景.bundle")); if (!b) throw new Exception("实时场景打不开：" + Path.GetFileName(d)); return bundles[n] = b;
    }
    /// <summary>Is this the folder of a real-time scene?</summary>
    public static bool Has(string dir) => dirs.ContainsValue(dir);
    static string Doomed => Path.Combine(Managed, "实时场景.删.txt");
    /// <summary>These folders go into the recycle bin at the next start: while the program runs, their code is in use and Windows does not let them go.</summary>
    public static void Later(IEnumerable<string> folders) => File.AppendAllLines(Doomed, folders.Select(Path.GetFileName));   // Append: two deleted one after the other
    static void Bury() { if (!File.Exists(Doomed)) return; var l = File.ReadAllLines(Doomed); File.Delete(Doomed); foreach (var d in l.Where(n => n != "" && n == Path.GetFileName(n)).Select(n => Path.Combine(Root, n)).Where(Directory.Exists)) if (!Bin.Put(d)) Debug.LogError("实时场景没删掉：" + d); }
    public static string NameOf(Assembly a) => a.FullName.Split(',')[0];   // GetName() fails for some assemblies when the path has Chinese characters in it

    /// <summary>Folders that are complete: while the Explorer still copies a file, it cannot be opened.</summary>
    static bool Complete(string dir) => Free(Dll(dir)) && Free(Path.Combine(dir, "场景.bundle"));
    static IEnumerable<string> Folders() => Directory.Exists(Root) ? Directory.GetDirectories(Root).OrderBy(d => d) : Enumerable.Empty<string>();
    static bool Free(string f) { try { using var s = File.Open(f, FileMode.Open, FileAccess.Read, FileShare.Read); return s.Length > 0; } catch (IOException) { return false; } }
    static List<string> Had() => File.Exists(Ours) ? File.ReadAllLines(Ours).ToList() : new List<string>();
    static string Dll(string dir) => Path.Combine(dir, "场景.dll"); static string InManaged(string name) => Path.Combine(Managed, name + ".dll"); static string Stamp(string dir) => dir + "|" + File.GetLastWriteTimeUtc(Dll(dir)).Ticks;
    static bool Same(string a, string b) { var x = new FileInfo(a); var y = new FileInfo(b); return x.Exists && y.Exists && x.Length == y.Length && x.LastWriteTimeUtc == y.LastWriteTimeUtc; }

    /// <summary>Brings Managed and the list into line with the folders. True: something has changed, it counts from the next start on. If it is broken off at any point, the next start does the rest.</summary>
    static bool Sync()
    {
        bool changed = false; var had = Had(); dirs.Clear();
        foreach (var d in Folders().Where(Complete)) try { var n = AssemblyName.GetAssemblyName(Dll(d)).Name; if (dirs.ContainsKey(n) || File.Exists(InManaged(n)) && !had.Contains(n)) throw new Exception("名字和别的程序重复：" + n); dirs[n] = d; } catch (Exception e) { Bad(d, e); }
        if (!dirs.Keys.All(had.Contains)) File.WriteAllLines(Ours, had = had.Union(dirs.Keys).ToList());   // first the note that they are ours, then the files
        foreach (var (n, d) in dirs.ToList()) try { if (Same(Dll(d), InManaged(n))) continue; Aside(InManaged(n)); File.Copy(Dll(d), InManaged(n)); changed = true; } catch (Exception e) { dirs.Remove(n); Bad(d, e); }
        var file = Path.Combine(Application.dataPath, "ScriptingAssemblies.json"); var l = JsonUtility.FromJson<Listed>(File.ReadAllText(file)); var ours = had.Select(n => n + ".dll").ToHashSet();
        if (!l.names.Where(ours.Contains).OrderBy(n => n).SequenceEqual(dirs.Keys.Select(n => n + ".dll").OrderBy(n => n)))
        {
            for (int i = l.names.Count - 1; i >= 0; i--) if (ours.Contains(l.names[i])) { l.names.RemoveAt(i); l.types.RemoveAt(i); } foreach (var n in dirs.Keys) { l.names.Add(n + ".dll"); l.types.Add(16); }   // 16: code of the user, like Assembly-CSharp
            File.WriteAllText(file + ".new", JsonUtility.ToJson(l)); File.Replace(file + ".new", file, null); changed = true;   // Replace: never half a list, the program would not start with it
        }
        foreach (var n in had.Where(n => !dirs.ContainsKey(n))) Aside(InManaged(n)); if (had.Count != dirs.Count) File.WriteAllLines(Ours, dirs.Keys);
        foreach (var f in Directory.GetFiles(Managed, "*.old")) try { File.Delete(f); } catch (Exception) { }   // put aside the last time
        return changed;
    }
    static void Bad(string dir, Exception e) { tried.Add(Stamp(dir)); Debug.LogError("实时场景 " + Path.GetFileName(dir) + ": " + e.Message); }   // a broken pack does not take the others away
    static void Aside(string f) { if (File.Exists(f)) File.Move(f, f + "." + DateTime.Now.Ticks + ".old"); }   // a dll in use cannot be deleted or written over, but it can get another name

    /// <summary>Before anything of the program runs. After a change this start ends here, nothing has been opened yet.</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Begin()
    {
        if (Application.isEditor) return;
        try { Bury(); } catch (Exception e) { Debug.LogError("实时场景: " + e.Message); }
        try { if (Sync() && !Environment.GetCommandLineArgs().Contains(Again)) { After(Again); Process.GetCurrentProcess().Kill(); } } catch (Exception e) { Stuck(e); }
        // Unity calls these methods only for code that was there when the program was built
        foreach (var (t, m) in UnityEngine.Assemblies.CurrentAssemblies.GetLoadedAssemblies().Where(a => Folder(a) != null).SelectMany(PageList.Types).SelectMany(t => t.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)).Select(m => (m.GetCustomAttribute<RuntimeInitializeOnLoadMethodAttribute>(), m)).Where(q => q.Item1 != null).OrderBy(q => Array.IndexOf(Order, q.Item1.loadType)))
            try { m.Invoke(null, null); } catch (Exception e) { Debug.LogException(e.InnerException ?? e); }
    }
    /// <summary>The program's folder cannot be written (unpacked into Program Files): scenes that are in Managed already stay, the others are left out, and it does not start again for them.</summary>
    static void Stuck(Exception e)
    {
        stuck = true; Debug.LogError("实时场景: " + e.Message); var here = UnityEngine.Assemblies.CurrentAssemblies.GetLoadedAssemblies().Select(NameOf).ToHashSet(); foreach (var n in dirs.Keys.Where(n => !here.Contains(n)).ToList()) dirs.Remove(n);
        Window.Tell("实时场景装不上：" + (e is UnauthorizedAccessException ? "这个文件夹不能写，换个地方解压" : e.Message));
    }
    static bool stuck;
    static readonly RuntimeInitializeLoadType[] Order = { RuntimeInitializeLoadType.SubsystemRegistration, RuntimeInitializeLoadType.AfterAssembliesLoaded, RuntimeInitializeLoadType.BeforeSplashScreen, RuntimeInitializeLoadType.BeforeSceneLoad, RuntimeInitializeLoadType.AfterSceneLoad };

    /// <summary>For the running program: a folder was put there, replaced or taken away. A folder that cannot be used counts only once, it must not make the program start again and again.</summary>
    public static bool Changed() => !Application.isEditor && !stuck && (dirs.Any(p => !File.Exists(Dll(p.Value)) || !Same(Dll(p.Value), InManaged(p.Key)) && Complete(p.Value)) || Folders().Any(d => !dirs.ContainsValue(d) && Complete(d) && tried.Add(Stamp(d))));
    static readonly HashSet<string> tried = new();

    /// <summary>Starts the program again as soon as this one has ended (only one may run at a time).</summary>
    public static void After(string more = "")
    {
        using var me = Process.GetCurrentProcess(); string Q(string s) => "'" + s.Replace("'", "''") + "'"; var args = string.Join(" ", Environment.GetCommandLineArgs().Skip(1).Where(a => a != Again).Append(more).Where(a => a != "").Select(a => "\"" + a + "\""));
        var c = $"Wait-Process -Id {me.Id} -ErrorAction SilentlyContinue; Start-Process -FilePath {Q(me.MainModule.FileName)}" + (args == "" ? "" : " -ArgumentList " + Q(args));
        Child.Free(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "WindowsPowerShell/v1.0/powershell.exe"), "-NoProfile -WindowStyle Hidden -EncodedCommand " + Convert.ToBase64String(Encoding.Unicode.GetBytes(c))) { WorkingDirectory = Environment.SystemDirectory }).Dispose();
    }
}
