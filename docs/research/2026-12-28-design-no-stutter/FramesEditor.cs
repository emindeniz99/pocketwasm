// Builds the app of Frames.cs with what a new project of Unity has: IL2CPP, ARM64, Release, Minimal. -buildTarget says for which device. FRAMES_ID: the name of the app, FRAMES_OUT: the .apk, or the folder for Xcode. FRAMES_TEAM: the team that signs it for an iPad.
using System;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class FramesEditor
{
    static NamedBuildTarget Device
    {
        get { return EditorUserBuildSettings.activeBuildTarget == BuildTarget.iOS ? NamedBuildTarget.iOS : NamedBuildTarget.Android; }
    }

    // In a start of the editor of its own: the package is compiled anew after it.
    public static void Prepare()
    {
        // A new project has all of Tiny. Two ticks more: One class for all guests, and Saved starts.
        PlayerSettings.SetScriptingDefineSymbols(Device, Environment.GetEnvironmentVariable("FRAMES_TICKS"));
        AssetDatabase.SaveAssets();
    }

    public static void Build()
    {
        PlayerSettings.SetApplicationIdentifier(Device, Environment.GetEnvironmentVariable("FRAMES_ID"));
        PlayerSettings.SetScriptingBackend(Device, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        PlayerSettings.iOS.appleEnableAutomaticSigning = true;
        PlayerSettings.iOS.appleDeveloperTeamID = Environment.GetEnvironmentVariable("FRAMES_TEAM") ?? "";
        EditorSceneManager.SaveScene(EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single), "Assets/Scene.unity");
        BuildReport r = BuildPipeline.BuildPlayer(new[] { "Assets/Scene.unity" }, Environment.GetEnvironmentVariable("FRAMES_OUT"), EditorUserBuildSettings.activeBuildTarget, BuildOptions.None);
        if (r.summary.result != BuildResult.Succeeded)
            EditorApplication.Exit(1);
    }
}
