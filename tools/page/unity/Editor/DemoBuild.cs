// Builds the games of the demo page and the event demo for WebGL, as one build for two pages. ../make.sh writes the project, and unity/MAC.md has the two lines that start this.
//   Unity -batchmode -quit -buildTarget WebGL -projectPath PROJECT -executeMethod DemoBuild.Prepare     the settings. Unity compiles anew at its next start
//   Unity -batchmode -quit -buildTarget WebGL -projectPath PROJECT -executeMethod DemoBuild.Build       the scene and the build, into PROJECT/web
// .github/workflows/games.yml does both on GitHub. STRIPPING=Minimal: with this level of Managed Stripping, in place of High, with which the build has 7.7 MB and not 8.2.
using System;
using System.IO;
using System.Linq;
using PocketWasm;
using PocketWasm.Samples.Events;
using PocketWasm.Samples.Games;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class DemoBuild
{
    public static void Prepare()
    {
        // A new project has the ticks of Tiny already: the package gives it those. These are "One class for all guests" and "The browser's engine".
        PlayerSettings.GetScriptingDefineSymbols(NamedBuildTarget.WebGL, out string[] symbols);
        PlayerSettings.SetScriptingDefineSymbols(
            NamedBuildTarget.WebGL,
            symbols.Union(new[] { "WASM_GUESTS", "WASM_BROWSER" }).ToArray()
        );
        PlayerSettings.companyName = "PocketWasm";
        PlayerSettings.productName = "Games made of scripts";
        PlayerSettings.WebGL.template = "PROJECT:ScriptGames";
        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
        // A browser keeps files for some minutes, and the code of one build with the data of another one does not start.
        PlayerSettings.WebGL.nameFilesAsHashes = true;
        // Its logo stands there for more than two seconds. Unity 6 lets everybody leave it out, and 2022.3 only who pays.
        PlayerSettings.SplashScreen.show = false;
        // A server that says nothing of gzip, as Pages of GitHub.
        PlayerSettings.WebGL.decompressionFallback = true;
        if (!Enum.TryParse(Environment.GetEnvironmentVariable("STRIPPING"), out ManagedStrippingLevel level))
            level = ManagedStrippingLevel.High;
        PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.WebGL, level);
        // Otherwise the path of this Unity stands in the build, in messages of its C++.
        PlayerSettings.SetAdditionalIl2CppArgs(
            "--compiler-flags=-fmacro-prefix-map=" + EditorApplication.applicationContentsPath + "=Unity"
        );
        AssetDatabase.SaveAssets();
    }

#if !WASM_GUESTS
    // In a new project the samples are without their fields until Prepare has set the ticks.
    public static void Build()
    {
        throw new InvalidOperationException("DemoBuild.Prepare comes first, in a start of Unity of its own");
    }
#else
    public static void Build()
    {
        const string scene = "Assets/Demo.unity";
        // With a camera, which the event demo does not make: its screen is all canvas.
        var made = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        var page = new GameObject("Page").AddComponent<DemoPage>();
        ScriptGames games = Off<ScriptGames>("Script Games");
        games.JavaScript = Engine("quickjs");
        games.Lua = Engine("lua");
        page.Games = games.gameObject;
        EventDemo events = Off<EventDemo>("Event Demo");
        events.Engine = Engine("quickjs");
        page.Events = events.gameObject;
        EditorSceneManager.SaveScene(made, scene);

        string to = Path.Combine(Path.GetDirectoryName(Application.dataPath), "web");
        BuildReport r = BuildPipeline.BuildPlayer(
            new BuildPlayerOptions
            {
                scenes = new[] { scene },
                locationPathName = to,
                target = BuildTarget.WebGL,
                targetGroup = BuildTargetGroup.WebGL,
            }
        );
        Debug.Log("DEMO BUILD " + r.summary.result + ", " + r.summary.totalTime);
        if (r.summary.result != BuildResult.Succeeded)
        {
            if (Application.isBatchMode)
                EditorApplication.Exit(1);
            return;
        }
        // tools/page/build.mjs looks for it.
        File.WriteAllText(Path.Combine(to, "pages.json"), "[\"games\", \"events\"]\n");
    }

    static T Off<T>(string name)
        where T : MonoBehaviour
    {
        var o = new GameObject(name);
        o.SetActive(false);
        return o.AddComponent<T>();
    }

    static WasmFile Engine(string name)
    {
        string path = "Packages/com.emindeniz99.pocketwasm/Engines/" + name + ".wasm";
        return AssetDatabase.LoadAssetAtPath<WasmFile>(path) ?? throw new FileNotFoundException(path);
    }
#endif
}
