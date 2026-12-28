using System;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class LiveEditor
{
    static NamedBuildTarget Named
    {
        get { return EditorUserBuildSettings.activeBuildTarget == BuildTarget.iOS ? NamedBuildTarget.iOS : NamedBuildTarget.Android; }
    }

    public static void Prepare()
    {
        PlayerSettings.SetScriptingDefineSymbols(Named, Environment.GetEnvironmentVariable("LIVE_TICKS"));
        AssetDatabase.SaveAssets();
    }

    public static void Build()
    {
        bool isIos = Named == NamedBuildTarget.iOS;
        PlayerSettings.productName = "WasmLive";
        PlayerSettings.SetApplicationIdentifier(Named, "org.wasmtest.live");
        PlayerSettings.SetScriptingBackend(Named, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        PlayerSettings.iOS.targetOSVersionString = "15.0";
        PlayerSettings.iOS.appleEnableAutomaticSigning = true;
        // The small server in the local network has no TLS. A game of yours leaves this as it is.
        PlayerSettings.insecureHttpOption = InsecureHttpOption.AlwaysAllowed;
        EditorSceneManager.SaveScene(EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single), "Assets/Empty.unity");
        Debug.Log("LIVE build with " + PlayerSettings.GetManagedStrippingLevel(Named) + ", " + PlayerSettings.GetScriptingDefineSymbols(Named));
        BuildReport r = BuildPipeline.BuildPlayer(new[] { "Assets/Empty.unity" }, Environment.GetEnvironmentVariable("LIVE_OUT"), EditorUserBuildSettings.activeBuildTarget, BuildOptions.None);
        Debug.Log("LIVE build " + r.summary.result);
        if (r.summary.result != BuildResult.Succeeded)
            EditorApplication.Exit(1);
    }
}
