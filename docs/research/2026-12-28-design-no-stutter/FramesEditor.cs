// Builds the app of Frames.cs with what a new project of Unity has: IL2CPP, ARM64, Release, Minimal. FRAMES_ID: the name of the app, FRAMES_OUT: the file.
using System;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class FramesEditor
{
    // In a start of the editor of its own: the package is compiled anew after it.
    public static void Prepare()
    {
        // A new project has all of Tiny. Two ticks more: One class for all guests, and Saved starts.
        PlayerSettings.SetScriptingDefineSymbols(NamedBuildTarget.Android, Environment.GetEnvironmentVariable("FRAMES_TICKS"));
        AssetDatabase.SaveAssets();
    }

    public static void Android()
    {
        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, Environment.GetEnvironmentVariable("FRAMES_ID"));
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        EditorSceneManager.SaveScene(EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single), "Assets/Scene.unity");
        BuildReport r = BuildPipeline.BuildPlayer(new[] { "Assets/Scene.unity" }, Environment.GetEnvironmentVariable("FRAMES_OUT"), BuildTarget.Android, BuildOptions.None);
        if (r.summary.result != BuildResult.Succeeded)
            EditorApplication.Exit(1);
    }
}
