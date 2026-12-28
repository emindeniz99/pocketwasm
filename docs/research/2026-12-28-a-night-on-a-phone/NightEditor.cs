// Builds the app of Night.cs with what a new project of Unity 6000.3 has: IL2CPP, ARM64, Release, Minimal. NIGHT_ID: the name of the app, NIGHT_OUT: the file.
using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class NightEditor
{
    public static void Prepare()
    {
        PlayerSettings.SetScriptingDefineSymbols(NamedBuildTarget.Android, "WASM_GUESTS");
        AssetDatabase.SaveAssets();
    }

    public static void Android()
    {
        NamedBuildTarget a = NamedBuildTarget.Android;
        PlayerSettings.SetApplicationIdentifier(a, Environment.GetEnvironmentVariable("NIGHT_ID"));
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
        string[] scenes = Enumerable.Range(0, 3).Select(i => "Assets/Scene" + i + ".unity").ToArray();
        foreach (string one in scenes)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            Camera.main.transform.position = new Vector3(0, 0, -8);
            EditorSceneManager.SaveScene(scene, one);
        }
        Debug.Log("NIGHT build with " + PlayerSettings.GetScriptingBackend(a) + ", " + PlayerSettings.GetManagedStrippingLevel(a) + ", " + PlayerSettings.GetIl2CppCompilerConfiguration(a) + ", " + PlayerSettings.Android.targetArchitectures + ", " + PlayerSettings.GetScriptingDefineSymbols(a) + ", incremental collector " + PlayerSettings.gcIncremental);
        BuildReport r = BuildPipeline.BuildPlayer(scenes, Environment.GetEnvironmentVariable("NIGHT_OUT"), BuildTarget.Android, BuildOptions.None);
        Debug.Log("NIGHT build " + r.summary.result);
        if (r.summary.result != BuildResult.Succeeded)
            EditorApplication.Exit(1);
    }
}
