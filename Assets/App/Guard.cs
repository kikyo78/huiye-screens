using System;
using System.Diagnostics;
using System.IO;
using UnityEngine;

/// <summary>Opens this program again after a crash: a small script (StreamingAssets/看护) waits beside it and looks at how it ended. What the user or Windows closes stays closed.</summary>
public static class Guard
{
    static Process p;
    public static void Set(bool on)
    {
        if (p != null) { Child.End(p); p = null; } if (!on || Application.isEditor) return;
        try
        {
            using var me = Process.GetCurrentProcess(); var shell = Path.Combine(Environment.SystemDirectory, "WindowsPowerShell/v1.0/powershell.exe"); string Q(string s) => "\"" + s.Replace('/', '\\') + "\"";
            p = Child.Free(new ProcessStartInfo(shell, $"-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File {Q(Path.Combine(Application.streamingAssetsPath, "看护/看护.ps1"))} -Id {me.Id} -Exe {Q(me.MainModule.FileName)} -Folder {Q(Application.persistentDataPath)}") { WorkingDirectory = Environment.SystemDirectory });
        }
        catch (Exception e) { UnityEngine.Debug.LogError("看护: " + e.Message); }
    }
}
