// Builds the two apps of Fresh.cs: Guests has the tick for one class for all guests, Tiny what the page of settings calls so. FRESH_ID: the name of the app, FRESH_OUT: the file or folder.
using System;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class FreshEditor
{
    static readonly NamedBuildTarget[] targets = { NamedBuildTarget.Android, NamedBuildTarget.iOS };

    public static void Guests()
    {
        foreach (var t in targets)
            PlayerSettings.SetScriptingDefineSymbols(t, "WASM_GUESTS");
        AssetDatabase.SaveAssets();
    }

    // Through the page's own code, so that the list of its ticks stands in one place.
    public static void Tiny()
    {
        const BindingFlags any =
            BindingFlags.Static | BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        Type page = AppDomain
            .CurrentDomain.GetAssemblies()
            .First(a => a.GetName().Name == "PocketWasm.Editor")
            .GetType("PocketWasm.Editor.WasmSettings");
        foreach (object part in (Array)page.GetField("Parts", any).GetValue(null))
            if (!(bool)part.GetType().GetField("IsExtra", any).GetValue(part))
                page.GetMethod("Tick", any)
                    .Invoke(null, new[] { part, part.GetType().GetField("InTiny", any).GetValue(part) });
        page.GetMethod("Apply", any).Invoke(null, null);
        foreach (var t in targets)
            Debug.Log("FRESH symbols " + t.TargetName + " " + PlayerSettings.GetScriptingDefineSymbols(t));
        AssetDatabase.SaveAssets();
    }

    public static void Android()
    {
        Build(NamedBuildTarget.Android, BuildTarget.Android);
    }

    public static void Ios()
    {
        Build(NamedBuildTarget.iOS, BuildTarget.iOS);
    }

    static void Build(NamedBuildTarget name, BuildTarget target)
    {
        PlayerSettings.SetApplicationIdentifier(name, Environment.GetEnvironmentVariable("FRESH_ID"));
        PlayerSettings.iOS.targetOSVersionString = "15.0";
        Debug.Log(
            "FRESH build with "
                + PlayerSettings.GetScriptingBackend(name)
                + ", "
                + PlayerSettings.GetManagedStrippingLevel(name)
                + ", "
                + PlayerSettings.GetScriptingDefineSymbols(name)
        );
        EditorSceneManager.SaveScene(
            EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single),
            "Assets/Fresh.unity"
        );
        BuildReport r = BuildPipeline.BuildPlayer(
            new[] { "Assets/Fresh.unity" },
            Environment.GetEnvironmentVariable("FRESH_OUT"),
            target,
            BuildOptions.None
        );
        Debug.Log("FRESH build " + r.summary.result);
        if (r.summary.result != BuildResult.Succeeded)
            EditorApplication.Exit(1);
    }
}
