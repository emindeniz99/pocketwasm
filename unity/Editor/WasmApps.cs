#if WASM_GUESTS
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PocketWasm.Guests.Generator;
using UnityEditor;
using UnityEngine;

namespace PocketWasm.Editor
{
    /// <summary>
    /// Scripts for apps of different ages. The folder that <see cref="WasmGuests"/> writes into keeps what each version of the app offers, in apps/2.1, and its types say what an older app may lack.
    /// Nothing here has a part in a build: the version number of the project says which app it is, and a new number says that the one before is out.
    /// </summary>
    public static class WasmApps
    {
        /// <summary>
        /// Players get this version now. What it offers does not change any more, and the Console says what it breaks for scripts that are out.
        /// For who builds with a command: Unity -executeMethod PocketWasm.Editor.WasmApps.ThisVersionIsOut. Without it, the next version number says the same.
        /// </summary>
        [MenuItem("Tools/WebAssembly/This Version Is Out")]
        public static void ThisVersionIsOut()
        {
            string folder = WasmGuests.Folder,
                version = Application.version;
            if (folder == null || !Directory.Exists(folder))
            {
                NoFolder();
                return;
            }
            WasmGuests.Write(false);
            var apps = new Apps(folder);
            if (apps.Open != Apps.Name(version))
            {
                // Another offer with this number has its own line, which came just now.
                if (apps.IsOut(version))
                    Debug.Log("WebAssembly: players have app " + version + " already, says " + folder + "/apps.json");
                return;
            }
            List<string> breaks = apps.Breaks(WasmGuests.Made(), version);
            apps.Set("open", null);
            if (breaks.Count > 0)
                Debug.LogWarning(Broken(breaks));
            Debug.Log(
                "WebAssembly: app "
                    + version
                    + " is out. What it offers is in "
                    + At(folder, version)
                    + " and does not change any more: put it into git. Before you change your classes, raise the number in Project Settings > Player > Version"
            );
        }

        static void NoFolder()
        {
            Debug.LogWarning(
                "WebAssembly: Unity does not know the folder of your scripts yet. Choose it with Tools > WebAssembly > Write Files For Guests"
            );
        }

        static string At(string folder, string version)
        {
            return folder + "/apps/" + Apps.Name(version);
        }

        static string Another(string version)
        {
            return "players have app "
                + version
                + ", and your classes offer something else now. Give this one a new number in Project Settings > Player > Version. Did nobody get app "
                + version
                + "? Then delete "
                + At(WasmGuests.Folder, version);
        }

        static string Broken(List<string> breaks)
        {
            return "WebAssembly: this app breaks scripts that are out:\n" + string.Join("\n", breaks);
        }

        // The files for editors of code, with what older apps have too. It writes down what the app of today offers.
        internal static SortedDictionary<string, string> Types(
            string folder,
            SortedDictionary<string, string> files,
            Action<string> once
        )
        {
            string version = Application.version;
            try
            {
                var apps = new Apps(folder);
                List<string> breaks = apps.Breaks(files, version);
                string before = apps.Open;
                bool isNew = !apps.Versions().Contains(Apps.Name(version));
                if (files.Count > 0)
                    apps.AddSettings();
                apps.Keep(files, version);
                if (isNew && files.Count > 0)
                    Debug.Log(
                        "WebAssembly: "
                            + (
                                before == null
                                    ? ""
                                    : "the number of this project is new, so players have app "
                                        + before
                                        + ", and what it offers stays as it is. Did nobody get it? Then delete "
                                        + At(folder, before)
                                        + ". "
                            )
                            + "What app "
                            + version
                            + " offers to scripts stands in "
                            + At(folder, version)
                            + " and changes with your classes. Put it into git: later apps compare with it"
                    );
                if (apps.Today(files, version) == Apps.Next)
                    once(Another(version));
                if (breaks.Count > 0)
                    once(Broken(breaks).Substring("WebAssembly: ".Length));
                files = apps.Types(files, version);
            }
            catch (FormatException e)
            {
                once(e.Message);
            }
            foreach (string own in files.Keys.Where(n => n.EndsWith(ScriptApi.End, StringComparison.Ordinal)).ToList())
                files.Remove(own);
            return files;
        }

#if !WASM_NO_GUEST_SCRIPTS
        /// <summary>Asks for a folder, and writes each script into the folder of each app that it fits: 2.1/shop.js. TypeScript is JavaScript then.</summary>
        [MenuItem("Tools/WebAssembly/Write Scripts For Upload")]
        internal static void WriteScripts()
        {
            string folder = WasmGuests.Folder;
            if (folder == null || !Directory.Exists(folder))
            {
                NoFolder();
                return;
            }
            var apps = new Apps(folder);
            SortedDictionary<string, string> files = WasmGuests.Made();
            string version = Application.version;
            List<string> scripts = apps.Scripts();
            if (scripts.Count == 0 || apps.Roots(files).Count == 0)
            {
                Debug.LogWarning(
                    "WebAssembly: "
                        + (
                            scripts.Count == 0
                                ? "there is no script in "
                                    + folder
                                    + ": .ts, .js, .lua or .py, or one of them with .txt behind it"
                                : "no class of this project has [Guest(\"name\")]"
                        )
                );
                return;
            }
            if (Apps.Mix(scripts) is string mix)
            {
                Debug.LogError("WebAssembly: " + mix);
                return;
            }
            string to = EditorUtility.SaveFolderPanel(
                "The folder for your server: each app gets a folder of its own in it, such as 2.1/shop.js",
                "",
                ""
            );
            if (string.IsNullOrEmpty(to))
                return;
            try
            {
                List<string> versions = Versions(apps, files, version);
                if (versions.Contains(Apps.Next))
                {
                    Debug.LogError("WebAssembly: " + Another(version));
                    return;
                }
                var made = new Dictionary<string, string>();
                var found = new Dictionary<string, List<(string App, Problem Problem)>>();
                foreach (string script in scripts)
                {
                    string text = File.ReadAllText(Path.Combine(folder, script));
                    found[script] = Look(apps, script, text, files, version, versions);
                    try
                    {
                        made[script] = Plain(script, text);
                    }
                    catch (ScriptError e)
                    {
                        foreach (string line in e.Message.Split('\n'))
                            Debug.LogError("WebAssembly: " + folder + "/" + line);
                    }
                }
                foreach (string script in scripts)
                foreach (string line in Apps.Lines(folder + "/" + script, found[script]))
                    Debug.LogWarning("WebAssembly: " + line);
                var said = new List<string>();
                bool isGood = apps.Give(scripts, made, found, versions, to, said.Add);
                string all = "WebAssembly: " + string.Join("\n", said);
                if (isGood)
                    Debug.Log(all);
                else
                    Debug.LogError(all);
            }
            catch (Exception e) when (e is FormatException || e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogError("WebAssembly: " + e.Message);
            }
        }

        static List<string> Versions(Apps apps, SortedDictionary<string, string> files, string version)
        {
            return apps.Of(apps.Roots(files)[0], files, version).Select(a => a.Version).ToList();
        }

        static string Plain(string script, string text)
        {
            return TypeScript.Is(script) ? WasmTypeScript.Types.Strip(text, script) : text;
        }

        static List<(string App, Problem Problem)> Look(
            Apps apps,
            string script,
            string text,
            SortedDictionary<string, string> files,
            string version,
            List<string> versions
        )
        {
            return versions.SelectMany(v => apps.Look(script, text, v, files, version).Select(p => (v, p))).ToList();
        }

        // An editor for Lua says nothing of a call that an older app lacks, and one for Python neither. So Unity does when it sees that a script has changed.
        sealed class Changed : AssetPostprocessor
        {
            static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
            {
                string folder = WasmGuests.Folder;
                List<string> scripts = imported
                    .Where(a =>
                        folder != null
                        && a.StartsWith(folder + "/", StringComparison.Ordinal)
                        && ScriptLook.LanguageOf(a) != null
                        // It comes once more, as a script: one line is enough.
                        && !WasmTypeScriptFiles.Wants(a)
                    )
                    .ToList();
                if (scripts.Count == 0)
                    return;
                try
                {
                    var apps = new Apps(folder);
                    SortedDictionary<string, string> files = WasmGuests.Made();
                    if (apps.Roots(files).Count == 0)
                        return;
                    string version = Application.version;
                    List<string> versions = Versions(apps, files, version);
                    foreach (string script in scripts)
                    foreach (
                        string line in Apps.Lines(
                            script,
                            Look(apps, script, File.ReadAllText(script), files, version, versions)
                        )
                    )
                        Debug.LogWarning(
                            "WebAssembly: " + line,
                            AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(script)
                        );
                }
                catch (FormatException e)
                {
                    Debug.LogWarning("WebAssembly: " + e.Message);
                }
            }
        }
#endif

        static readonly string[] Ways =  { "keep", "stop", "warn" },
            WaysInWords =
            {
                "It keeps the script that it has",
                "Nobody gets a script until each one fits",
                "It gets the new script all the same",
            };

        /// <summary>Its part of Project Settings > WebAssembly.</summary>
        internal static void Show(string folder)
        {
            if (!Directory.Exists(folder))
                return;
            var apps = new Apps(folder);
            List<string> versions = apps.Versions();
            if (versions.Count == 0)
                return;
            List<string> players = versions.Where(v => v != apps.Open).ToList();
            EditorGUILayout.LabelField(
                (players.Count == 0 ? "No app of this project is out yet" : "Players have " + Apps.Each(players))
                    + (apps.Open == null ? "." : ". App " + apps.Open + " is still being made."),
                EditorStyles.wordWrappedMiniLabel
            );
            if (apps.Open != null && GUILayout.Button("App " + apps.Open + " is out", GUILayout.ExpandWidth(false)))
                EditorApplication.delayCall += ThisVersionIsOut;
            // One from before the first folder: [Since] in C# says what it lacks.
            if (apps.Oldest != null && !versions.Contains(apps.Oldest))
                versions.Insert(0, apps.Oldest);
            int oldest = versions.IndexOf(apps.Oldest) + 1,
                now = EditorGUILayout.Popup(
                    "Oldest app that counts",
                    oldest,
                    new[] { "All of them" }.Concat(versions).ToArray()
                );
            if (now != oldest)
            {
                apps.Set("oldest", now == 0 ? null : versions[now - 1]);
                EditorApplication.delayCall += WasmGuests.Compiled;
            }
            int way = Array.IndexOf(Ways, apps.OlderApps);
            now = EditorGUILayout.Popup("A new script does not fit an app", Math.Max(way, 0), WaysInWords);
            if (now != way)
                apps.Set("olderApps", Ways[now]);
        }
    }
}
#endif
