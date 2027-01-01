#if WASM_GUESTS && !WASM_NO_GUEST_SCRIPTS
using System;
using System.IO;
using System.Linq;
using UnityEditor.AssetImporters;
using UnityEditor.PackageManager;
using UnityEngine;

namespace PocketWasm.Editor
{
    /// <summary>
    /// A script in TypeScript, shop.ts, is a text in Unity as shop.js.txt is, and the text is JavaScript: pull it onto a field for a TextAsset. Its types are gone, and each line stays where it is.
    /// Nobody checks the types here. An editor for code does, with the files that <see cref="WasmGuests"/> writes. Those, game.d.ts, stay as they are.
    /// </summary>
    [ScriptedImporter(1, "ts")]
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
}
#endif
