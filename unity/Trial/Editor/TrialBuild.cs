// Builds the app from the command line: Unity -batchmode -quit -projectPath PROJECT -executeMethod TrialBuild.Android (or TrialBuild.Ios). It writes PROJECT/trial.apk, with SMALL=1 PROJECT/trial-small.apk, or the Xcode project PROJECT/trial-ios.
using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class TrialBuild
{
    // run.sh starts it by this name.
    const string Name = "com.example.wasmtrial";

    public static void Android()
    {
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        PlayerSettings.Android.forceInternetPermission = true;
        // The tick of the page of settings, as Apply writes it.
        bool isSmall = Environment.GetEnvironmentVariable("SMALL") == "1";
        PlayerSettings.SetScriptingDefineSymbols(
            NamedBuildTarget.Android,
            isSmall ? new[] { "WASM_ANDROID_FLAGS" } : new string[0]
        );
        Build(BuildTarget.Android, NamedBuildTarget.Android, isSmall ? "trial-small.apk" : "trial.apk");
    }

    public static void Ios()
    {
        PlayerSettings.iOS.targetOSVersionString = "15.0";
        PlayerSettings.iOS.appleEnableAutomaticSigning = true;
        Build(BuildTarget.iOS, NamedBuildTarget.iOS, "trial-ios");
    }

    static void Build(BuildTarget target, NamedBuildTarget named, string to)
    {
        PlayerSettings.productName = "WasmTrial";
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
        PlayerSettings.SetApplicationIdentifier(named, Name);
        PlayerSettings.SetScriptingBackend(named, ScriptingImplementation.IL2CPP);
        PlayerSettings.SetManagedStrippingLevel(named, ManagedStrippingLevel.High);
        // The server of the app has no TLS.
        PlayerSettings.insecureHttpOption = InsecureHttpOption.AlwaysAllowed;
        const string scene = "Assets/Trial/Empty.unity";
        EditorSceneManager.SaveScene(
            EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single),
            scene
        );
        BuildReport r = BuildPipeline.BuildPlayer(
            new BuildPlayerOptions
            {
                scenes = new[] { scene },
                locationPathName = Path.Combine(Path.GetDirectoryName(Application.dataPath), to),
                target = target,
                targetGroup = named.ToBuildTargetGroup(),
                extraScriptingDefines = File.ReadAllText("Assets/Trial/defines.txt").Trim().Split(';'),
            }
        );
        Debug.Log(
            "TRIAL BUILD " + r.summary.result + ", " + r.summary.totalSize / 1000000 + " MB, " + r.summary.totalTime
        );
        if (r.summary.result != BuildResult.Succeeded && Application.isBatchMode)
            EditorApplication.Exit(1);
    }
}
