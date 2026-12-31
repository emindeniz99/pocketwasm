#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace PocketWasm.Samples
{
    /// <summary>Makes the files for a server: choose the prefabs of windows in the Project window, then Assets > Build Windows For A Server. Each prefab is one file, for each system whose module this editor has. Its name is that of the prefab.</summary>
    public static class BuildWindows
    {
        [MenuItem("Assets/Build Windows For A Server")]
        static void Choose()
        {
            string to = EditorUtility.SaveFolderPanel("Folder for the server", "", "windows");
            if (string.IsNullOrEmpty(to))
                return;
            var paths = new List<string>();
            foreach (Object one in Selection.objects)
                if (one is GameObject)
                    paths.Add(AssetDatabase.GetAssetPath(one));
            Build(to, paths.ToArray());
        }

        /// <summary>For a build script too.</summary>
        public static void Build(string to, string[] prefabs)
        {
            var files = new List<AssetBundleBuild>();
            foreach (string path in prefabs)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab == null || prefab.GetComponent<WindowParts>() == null)
                {
                    Debug.LogError("No window, for it has no component Window Parts: " + path);
                    return;
                }
                files.Add(
                    new AssetBundleBuild
                    {
                        assetBundleName = Path.GetFileNameWithoutExtension(path),
                        assetNames = new[] { path },
                    }
                );
                Say(prefab);
            }
            // The folders have the names of Windows.Platform.
            foreach (
                (string folder, BuildTarget target, BuildTargetGroup group) in new[]
                {
                    ("android", BuildTarget.Android, BuildTargetGroup.Android),
                    ("ios", BuildTarget.iOS, BuildTargetGroup.iOS),
                    ("web", BuildTarget.WebGL, BuildTargetGroup.WebGL),
                    (
                        "other",
                        Application.platform == RuntimePlatform.OSXEditor ? BuildTarget.StandaloneOSX
                        : Application.platform == RuntimePlatform.WindowsEditor ? BuildTarget.StandaloneWindows64
                        : BuildTarget.StandaloneLinux64,
                        BuildTargetGroup.Standalone
                    ),
                }
            )
            {
                if (!BuildPipeline.IsBuildTargetSupported(group, target))
                {
                    Debug.LogWarning("Not built: this editor has no module for " + target);
                    continue;
                }
                Directory.CreateDirectory(Path.Combine(to, folder));
                // LZ4: a window is read without unpacking the whole file.
                BuildPipeline.BuildAssetBundles(
                    Path.Combine(to, folder),
                    files.ToArray(),
                    BuildAssetBundleOptions.ChunkBasedCompression | BuildAssetBundleOptions.StrictMode,
                    target
                );
                // A font or a large picture is in here, also one that the app has already.
                foreach (AssetBundleBuild one in files)
                {
                    long bytes = new FileInfo(Path.Combine(to, folder, one.assetBundleName)).Length;
                    Debug.Log(folder + "/" + one.assetBundleName + ": " + bytes / 1000 + " KB");
                }
            }
            Debug.Log("The windows are in " + to);
        }

        // What the app has to have already. Nobody but the team knows whether the one in the store does.
        static void Say(GameObject prefab)
        {
            var names = new SortedSet<string>();
            foreach (Object one in EditorUtility.CollectDependencies(new Object[] { prefab }))
                if (one is MonoBehaviour script)
                    names.Add(script.GetType().FullName);
                else if (one is Shader shader)
                    names.Add("shader " + shader.name);
                else if (one is Component && !(one is Transform))
                    names.Add(one.GetType().FullName);
            Debug.Log(prefab.name + " wants of the app: " + string.Join(", ", names));
            foreach (Component c in prefab.GetComponentsInChildren<Component>(true))
                if (c == null)
                    Debug.LogError(prefab.name + " has a script that is missing in this project");
        }

#if WASM_SAMPLE_UI && WASM_GUESTS && !WASM_NO_GUEST_SCRIPTS
        [MenuItem("Tools/WebAssembly/Example Windows As Prefabs")]
        static void Examples()
        {
            foreach (GameObject one in new[] { ExampleWindows.Offer(), ExampleWindows.Shop() })
            {
                one.SetActive(true);
                PrefabUtility.SaveAsPrefabAsset(one, "Assets/" + one.name + "-1.prefab");
                Object.DestroyImmediate(one);
            }
        }
#endif
    }

#if WASM_SAMPLE_TMP
    /// <summary>Looks at each build of the app. Without its base files a text of TextMeshPro stays empty in a window from a server, and nobody can bring them into an app that is out.</summary>
    sealed class TextsOfWindows : UnityEditor.Build.IPreprocessBuildWithReport
    {
        public int callbackOrder => 0;

        public void OnPreprocessBuild(UnityEditor.Build.Reporting.BuildReport report)
        {
            if (Resources.Load<TMPro.TMP_Settings>("TMP Settings") == null)
                Debug.LogWarning(
                    "Windows from a server cannot show texts of TextMeshPro in this app: choose Window > TextMeshPro > Import TMP Essential Resources, and build again. After the release nobody can repair it. When you never want such texts, this is no mistake."
                );
        }
    }
#endif
}
#endif
