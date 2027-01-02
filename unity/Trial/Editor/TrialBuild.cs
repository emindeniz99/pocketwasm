// Builds the app from the command line: Unity -batchmode -quit -projectPath PROJECT -executeMethod TrialBuild.Android (or TrialBuild.Ios, TrialBuild.Simulator). It writes PROJECT/trial.apk or the Xcode project PROJECT/trial-ios or trial-simulator.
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
        Build(BuildTarget.Android, NamedBuildTarget.Android, "trial.apk");
    }

    public static void Ios()
    {
        PlayerSettings.iOS.targetOSVersionString = "15.0";
        PlayerSettings.iOS.appleEnableAutomaticSigning = true;
        PlayerSettings.iOS.sdkVersion = iOSSdkVersion.DeviceSDK;
        Build(BuildTarget.iOS, NamedBuildTarget.iOS, "trial-ios");
    }

    public static void Simulator()
    {
        PlayerSettings.iOS.targetOSVersionString = "15.0";
        PlayerSettings.iOS.sdkVersion = iOSSdkVersion.SimulatorSDK;
#if UNITY_2022_3_OR_NEWER
        // 2021.3 makes an app for Intel alone, and there is no such simulator for iOS 27.
        PlayerSettings.iOS.simulatorSdkArchitecture = AppleMobileArchitectureSimulator.ARM64;
#endif
        Build(BuildTarget.iOS, NamedBuildTarget.iOS, "trial-simulator");
    }

    static void Build(BuildTarget target, NamedBuildTarget named, string to)
    {
        PlayerSettings.productName = "WasmTrial";
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
        // APP: for an account of Apple that cannot take this one.
        string other =
            named == NamedBuildTarget.iOS && to == "trial-ios"
                ? System.Environment.GetEnvironmentVariable("APP")
                : null;
        PlayerSettings.SetApplicationIdentifier(named, string.IsNullOrEmpty(other) ? Name : other);
        PlayerSettings.SetScriptingBackend(named, ScriptingImplementation.IL2CPP);
        PlayerSettings.SetManagedStrippingLevel(named, ManagedStrippingLevel.High);
#if UNITY_2022_3_OR_NEWER
        // The server of the app has no TLS. 2021.3 never asks.
        PlayerSettings.insecureHttpOption = InsecureHttpOption.AlwaysAllowed;
#endif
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
