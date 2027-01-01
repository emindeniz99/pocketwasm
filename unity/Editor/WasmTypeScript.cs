#if WASM_GUESTS && !WASM_NO_GUEST_SCRIPTS
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

namespace PocketWasm.Editor
{
    /// <summary>
    /// A script in TypeScript, shop.ts, is a text in Unity as shop.js.txt is, and the text is JavaScript: pull it onto a field for a TextAsset. Its types are gone, and each line stays where it is.
    /// Another package can import .ts as well. Unity rejects both when two of them want the same end, so this one only offers itself, and <see cref="WasmTypeScriptFiles"/> chooses it where nobody else does.
    /// Nobody checks the types here. An editor for code does, with the files that <see cref="WasmGuests"/> writes. Those, game.d.ts, stay as they are.
    /// </summary>
    [ScriptedImporter(1, new string[0], new[] { "ts" })]
    public sealed class WasmTypeScript : ScriptedImporter
    {
        static TypeScript types;

        // The module that takes them away. No game has it: Unity does not see a folder with this end.
        internal static TypeScript Types
        {
            get
            {
                return types ??= new TypeScript(
                    File.ReadAllBytes(
                        PackageInfo.FindForAssembly(typeof(WasmTypeScript).Assembly).resolvedPath
                            + "/Tools~/typescript.wasm"
                    )
                );
            }
        }

        public override void OnImportAsset(AssetImportContext ctx)
        {
            // Another version of this package can make another text of it.
            ctx.DependsOnCustomDependency(WasmImporter.Ticks);
            string text = File.ReadAllText(ctx.assetPath),
                name = Path.GetFileNameWithoutExtension(ctx.assetPath);
            if (TypeScript.Is(ctx.assetPath))
                try
                {
                    text = Types.Strip(text, name);
                }
                catch (ScriptError e)
                {
                    foreach (string line in e.Message.Split('\n'))
                        ctx.LogImportError(ctx.assetPath + line.Substring(name.Length));
                    // Who presses Play reads it once more. An empty text would only say that a function is missing.
                    text = "throw " + Quoted(e.Message.Split('\n')[0]);
                }
            var script = new TextAsset(text);
            // References to the asset hold an id made from this name: it must never change.
            ctx.AddObjectToAsset("script", script);
            ctx.SetMainObject(script);
        }

        static string Quoted(string text)
        {
            return "\""
                + string.Concat(
                    text.Select(c =>
                        c < 32 || c == '"' || c == '\\' || c > 126 ? "\\u" + ((int)c).ToString("x4") : c + ""
                    )
                )
                + "\"";
        }
    }

    /// <summary>Chooses <see cref="WasmTypeScript"/> for a .ts file of the project that no importer takes. The choice stands in the .meta of the file. What somebody chose in the Inspector stays, and so does the importer of another package.</summary>
    sealed class WasmTypeScriptFiles : AssetPostprocessor
    {
        // Files that were there before this package or its tick: Unity says nothing of them. Once in each start of the editor.
        [InitializeOnLoadMethod]
        static void Started()
        {
            const string key = "WebAssembly: looked for .ts";
            if (AssetDatabase.IsAssetImportWorkerProcess() || SessionState.GetBool(key, false))
                return;
            SessionState.SetBool(key, true);
            EditorApplication.delayCall += () => Choose(AssetDatabase.GetAllAssetPaths());
        }

        static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            Choose(imported.Concat(moved).Distinct().ToArray());
            // It was shop.ts and is shop.js.txt now.
            foreach (string one in moved)
                if (!IsTypeScript(one) && AssetDatabase.GetImporterOverride(one) == typeof(WasmTypeScript))
                    AssetDatabase.ClearImporterOverride(one);
        }

        static void Choose(string[] all)
        {
            string[] mine = all.Where(Wants).ToArray();
            if (mine.Length == 0)
                return;
            // All of a folder in one import.
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (string one in mine)
                    AssetDatabase.SetImporterOverride<WasmTypeScript>(one);
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }
        }

        static bool IsTypeScript(string path)
        {
            return path.EndsWith(".ts", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Whether it is a file for this importer that does not know it yet: Unity imports it once more then.</summary>
        internal static bool Wants(string path)
        {
            return IsTypeScript(path)
                && path.StartsWith("Assets/", StringComparison.Ordinal)
                && !AssetDatabase.IsValidFolder(path)
                && AssetDatabase.GetImporterOverride(path) == null
#if UNITY_2022_3_OR_NEWER
                && AssetDatabase.GetDefaultImporter(path) == null;
#else
                // 2021.3 cannot say it. A file that nobody takes has Unity's own importer, which is no ScriptedImporter.
                && !(AssetImporter.GetAtPath(path) is ScriptedImporter);
#endif
        }
    }
}
#endif
