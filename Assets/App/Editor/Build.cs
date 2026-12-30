using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Makes the start scene and the finished program.</summary>
public static class Build
{
    const string Scene = "Assets/App/Main.unity";
    [MenuItem("雨林图书馆/做启动场景")] public static void MakeScene() { var s = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); new GameObject("程序", typeof(App), typeof(Window)); EditorSceneManager.SaveScene(s, Scene); EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(Scene, true) }; }
    [MenuItem("雨林图书馆/打包程序")] public static void Make()
    {
        PlayerSettings.companyName = "Huiye"; PlayerSettings.productName = Window.Title; PlayerSettings.bundleVersion = Window.Version; PlayerSettings.fullScreenMode = FullScreenMode.Windowed; PlayerSettings.defaultScreenWidth = 1440; PlayerSettings.defaultScreenHeight = 900; PlayerSettings.resizableWindow = true; PlayerSettings.runInBackground = true; PlayerSettings.visibleInBackground = true; PlayerSettings.SplashScreen.show = false; PlayerSettings.forceSingleInstance = false;   // Tray.OnlyOne does it: Unity would stop the start after a new real-time scene with "Fatal error"
        var icon = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/App/Window/icon.png"); if (icon) PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any); var keep = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset")[0]); var list = keep.FindProperty("m_AlwaysIncludedShaders");
        foreach (var n in new[] { "Library3D/Flat", "Library3D/Layers" }) { var sh = Shader.Find(n); bool there = false; for (int i = 0; i < list.arraySize; i++) there |= list.GetArrayElementAtIndex(i).objectReferenceValue == sh; if (!there) { list.InsertArrayElementAtIndex(list.arraySize); list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = sh; } } keep.ApplyModifiedProperties();
        var dir = "Build/" + Window.Title + " " + Window.Version; Directory.CreateDirectory(dir); var r = BuildPipeline.BuildPlayer(new[] { Scene }, dir + "/" + Window.Title + ".exe", BuildTarget.StandaloneWindows64, BuildOptions.None); Debug.Log("BUILD " + r.summary.result + " " + r.summary.totalSize / 1048576 + " MB " + r.summary.totalErrors + " errors");
    }
}
