// What a new project of Unity 6000.3 has: IL2CPP, ARM64, Release, Minimal, "Faster runtime". Only the name, the symbols and the oldest iOS that Xcode takes are set.
using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class Builds
{
    public static void Prepare()
    {
        foreach (NamedBuildTarget one in new[] { NamedBuildTarget.Android, NamedBuildTarget.iOS })
        {
            PlayerSettings.SetScriptingDefineSymbols(one, File.ReadAllText("defines.txt").Trim());
            PlayerSettings.SetApplicationIdentifier(one, Environment.GetEnvironmentVariable("BENCH_ID") ?? "org.wasmtest.bench");
        }
        PlayerSettings.iOS.targetOSVersionString = "15.0";
        AssetDatabase.SaveAssets();
    }

    public static void Android()
    {
        Build(NamedBuildTarget.Android, BuildTarget.Android, "bench.apk");
    }

    public static void Ios()
    {
        Build(NamedBuildTarget.iOS, BuildTarget.iOS, "bench-ios");
    }

    static void Build(NamedBuildTarget name, BuildTarget target, string to)
    {
        Debug.Log("BUILD with " + PlayerSettings.GetScriptingBackend(name) + ", " + PlayerSettings.GetManagedStrippingLevel(name) + ", " + PlayerSettings.GetIl2CppCompilerConfiguration(name) + ", " + PlayerSettings.GetIl2CppCodeGeneration(name) + ", " + PlayerSettings.GetScriptingDefineSymbols(name));
        EditorSceneManager.SaveScene(EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single), "Assets/Empty.unity");
        BuildReport report = BuildPipeline.BuildPlayer(new[] { "Assets/Empty.unity" }, to, target, BuildOptions.None);
        Debug.Log("BUILD " + target + " " + report.summary.result);
        if (report.summary.result != BuildResult.Succeeded)
            EditorApplication.Exit(1);
    }
}
