#if WASM_GUESTS
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using PocketWasm.Guests.Generator;
using UnityEditor;
using UnityEngine;

namespace PocketWasm.Editor
{
    /// <summary>
    /// The files for who writes plugins and scripts, made from the classes with [Guest("name")]: name.wit, name.kt with guest.kt, name.d.ts, name.d.lua and name.pyi.
    /// The menu asks for their folder once. From then on Unity writes them after each compile, and only those that say something else than before.
    /// </summary>
    static class WasmGuests
    {
        // In git, so that the whole team has it.
        const string Chosen = "ProjectSettings/WebAssemblyGuests.txt";

        /// <summary>The folder for the files, as somebody chose it: from the project's folder on when it is near. Null: nobody has.</summary>
        internal static string Folder
        {
            get
            {
                return File.Exists(Chosen)
                    ? File.ReadAllLines(Chosen).Select(l => l.Trim()).FirstOrDefault(l => l != "" && l[0] != '#')
                    : null;
            }
            private set
            {
                if (value == null)
                    File.Delete(Chosen);
                else
                    File.WriteAllText(
                        Chosen,
                        "# Unity writes the files for scripts and plugins into this folder after each compile. Change it in Project Settings > WebAssembly.\n"
                            + value
                            + "\n"
                    );
            }
        }

        [MenuItem("Tools/WebAssembly/Write Files For Guests")]
        internal static void Write()
        {
            string folder = EditorUtility.SaveFolderPanel(
                "The folder of your scripts: Unity writes the files into it, now and after each compile",
                Folder == null ? "" : Path.GetFullPath(Folder),
                ""
            );
            if (string.IsNullOrEmpty(folder))
                return;
            folder = Near(folder);
            // Unity puts all that lies there into the game, and players need none of it.
            string packed = folder.Split('/').FirstOrDefault(p => p == "Resources" || p == "StreamingAssets");
            if (packed != null)
            {
                Debug.LogError(
                    "WebAssembly: "
                        + folder
                        + " is no place for these files, for all that lies in a folder "
                        + packed
                        + " goes into the game. Choose another one, such as Assets/Scripts"
                );
                return;
            }
            Folder = folder;
            Write(true);
        }

        [InitializeOnLoadMethod]
        internal static void Compiled()
        {
            // Unity imports with more than one process, and each of them loads this code.
            if (!AssetDatabase.IsAssetImportWorkerProcess() && Folder != null)
                Write(false);
        }

        internal static void Write(bool isAsked)
        {
            string folder = Folder;
            if (!Directory.Exists(folder))
            {
                Once(
                    "the folder "
                        + folder
                        + " for the files of scripts and plugins is not there. Choose another one in Project Settings > WebAssembly, or stop writing them there"
                );
                return;
            }
            SortedDictionary<string, string> files = Made();
            if (files.Count == 0)
            {
                if (isAsked)
                    Debug.LogWarning("WebAssembly: no class of this project has [Guest(\"name\")]");
                return;
            }
            bool isBuilt = IsBuilt(folder);
            List<string> written = new List<string>(),
                mine = new List<string>();
            try
            {
                files = WasmApps.Types(folder, files, text => Once(text));
                // Unity takes a .kt file below Assets for a part of an Android app.
                foreach (
                    string one in files
                        .Keys.Where(n => isBuilt && n.EndsWith(".kt", StringComparison.Ordinal))
                        .ToArray()
                )
                    files.Remove(one);
                foreach (KeyValuePair<string, string> one in files)
                {
                    string at = Path.Combine(folder, one.Key);
                    if (File.Exists(at) && !ScriptTypes.IsMade(File.ReadAllText(at)))
                        mine.Add(one.Key);
                    else if (Put(at, one.Value))
                        written.Add(one.Key);
                }
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning(
                    "WebAssembly: the files for scripts and plugins are old now, for Unity cannot write them: "
                        + e.Message
                        + ". Is one of them read-only? Then allow writing, and choose Tools > WebAssembly > Write Files For Guests"
                );
            }
            if (mine.Count > 0)
                Once(
                    string.Join(", ", mine)
                        + " in "
                        + folder
                        + (
                            mine.Count == 1
                                ? " is not from Unity, for \"Made from\" does not stand at its top, so it stays as it is. Give yours another name"
                                : " are not from Unity, for \"Made from\" does not stand at their top, so they stay as they are. Give yours other names"
                        )
                        + ", and choose Tools > WebAssembly > Write Files For Guests",
                    true
                );
            string left = string.Join(", ", Left(folder, files));
            if (left != "")
                Once(
                    left
                        + " in "
                        + folder
                        + " belong to a class that this game no longer has. Delete them: a script that uses it looks right in an editor and fails in the game"
                );
            if (isAsked)
                Debug.Log(
                    "WebAssembly: the files for scripts and plugins are in "
                        + folder
                        + ". Unity writes them again when your classes change"
                        + (isBuilt ? ". Those for Kotlin are not, for Unity would build them into an Android app" : "")
                );
            else if (written.Count > 0)
                Debug.Log(
                    "WebAssembly: your classes have changed, and so have "
                        + string.Join(", ", written)
                        + " in "
                        + folder
                );
            // A build knows nothing of these files. Unity only shows them, and writes a .meta file for each.
            if (written.Count > 0 && isBuilt)
                EditorApplication.delayCall += AssetDatabase.Refresh;
        }

        // The generator writes one such class into each assembly that has a class with a name.
        internal static SortedDictionary<string, string> Made()
        {
            var files = new SortedDictionary<string, string>(StringComparer.Ordinal);
            IEnumerable<Assembly> loaded =
#if UNITY_6000_6_OR_NEWER
                // That of .NET can have classes of before a compile there, and the Console warns of it at each compile.
                UnityEngine.Assemblies.CurrentAssemblies.GetLoadedAssemblies();
#else
            AppDomain.CurrentDomain.GetAssemblies();
#endif
            foreach (Assembly one in loaded.OrderBy(a => a.FullName, StringComparer.Ordinal))
            {
                System.Type made = one.GetType("PocketWasm.Generated.GuestFiles");
                if (made == null)
                    continue;
                var all = (string[])made.GetField("All").GetValue(null);
                for (int i = 0; i < all.Length; i += 2)
                    // One file says for all classes that scripts in Python know them.
                    files[all[i]] =
                        all[i] == Builtins && files.TryGetValue(Builtins, out string other)
                            ? other
                                + string.Concat(
                                    all[i + 1].Split('\n').Where(l => l != "" && l[0] != '#').Select(l => l + "\n")
                                )
                            : all[i + 1];
            }
            return files;
        }

        const string Builtins = "__builtins__.pyi";

        // Whether it wrote something: a file with the same lines stays, also when git gave it the line ends of Windows.
        static bool Put(string at, string text)
        {
            if (File.Exists(at) && File.ReadAllText(at).Replace("\r\n", "\n") == text)
                return false;
            File.WriteAllText(at, text);
            return true;
        }

        // Files of before, whose class is gone or has another name.
        static IEnumerable<string> Left(string folder, SortedDictionary<string, string> files)
        {
            return new[] { "*.d.lua", "*.d.ts", "*.kt", "*.pyi", "*.wit" }
                .SelectMany(end => Directory.GetFiles(folder, end).OrderBy(at => at, StringComparer.Ordinal))
                .Where(at => !files.ContainsKey(Path.GetFileName(at)) && ScriptTypes.IsMade(File.ReadAllText(at)))
                .Select(Path.GetFileName);
        }

        static bool IsBuilt(string folder)
        {
            string[] parts = folder.Split('/');
            return (parts[0] == "Assets" || parts[0] == "Packages")
                && !parts.Any(p =>
                    p.StartsWith(".", StringComparison.Ordinal) || p.EndsWith("~", StringComparison.Ordinal)
                );
        }

        // As the settings keep it: the same for everybody who has the project, unless it is on another disk.
        static string Near(string folder)
        {
            string[] to = Path.GetFullPath(folder).Replace('\\', '/').TrimEnd('/').Split('/'),
                from = Path.GetFullPath(".").Replace('\\', '/').TrimEnd('/').Split('/');
            int same = 0;
            while (same < to.Length && same < from.Length && to[same] == from[same])
                same++;
            if (same < 2)
                return string.Join("/", to);
            string near = string.Join("/", from.Skip(same).Select(x => "..").Concat(to.Skip(same)));
            return near == "" ? "." : near;
        }

        // Once in each start of the editor: a line after each compile is one that nobody reads.
        static void Once(string text, bool isError = false)
        {
            if (SessionState.GetBool(text, false))
                return;
            SessionState.SetBool(text, true);
            if (isError)
                Debug.LogError("WebAssembly: " + text);
            else
                Debug.LogWarning("WebAssembly: " + text);
        }

        /// <summary>Its part of Project Settings > WebAssembly.</summary>
        internal static void Show()
        {
            string folder = Folder;
            EditorGUILayout.LabelField(
                "Files that tell an editor for code what your classes with [Guest] have: "
                    + (
                        folder == null
                            ? "nobody has chosen a folder yet."
                            : "in " + folder + ". Unity writes them after each compile that changes them."
                    ),
                EditorStyles.wordWrappedMiniLabel
            );
            // Not from here: a window of the system in the middle of a page confuses Unity.
            if (
                GUILayout.Button(
                    folder == null ? "Choose their folder" : "Choose another folder",
                    GUILayout.ExpandWidth(false)
                )
            )
                EditorApplication.delayCall += Write;
            if (folder == null)
                return;
            if (GUILayout.Button("Stop writing them", GUILayout.ExpandWidth(false)))
                Folder = null;
            WasmApps.Show(folder);
        }
    }
}
#endif
