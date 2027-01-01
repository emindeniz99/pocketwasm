using System.IO;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;

namespace PocketWasm.Editor
{
    /// <summary>Imports .wasm files as <see cref="WasmFile"/>, and checks each: what is wrong with it is an error in the Console at once, not when a player starts it.</summary>
    [ScriptedImporter(1, "wasm")]
    public sealed class WasmImporter : ScriptedImporter
    {
        internal const string Ticks = "PocketWasm/ticks";

        // With another tick a module that was wrong can be right, and the other way round. So it is with another version of this package, whose code has another number. Unity imports all of them again then.
        [InitializeOnLoadMethod]
        static void TellTicks()
        {
            AssetDatabase.RegisterCustomDependency(
                Ticks,
                Hash128.Compute(WasmSettings.Compiled + typeof(Module).Module.ModuleVersionId)
            );
        }

        public override void OnImportAsset(AssetImportContext ctx)
        {
            ctx.DependsOnCustomDependency(Ticks);
            var file = ScriptableObject.CreateInstance<WasmFile>();
            file.bytes = File.ReadAllBytes(ctx.assetPath);
            try
            {
                Check(file.bytes);
#if !WASM_NO_VALIDATOR
                file.isChecked = true;
#endif
            }
            catch (WasmTrap e)
            {
                ctx.LogImportError(
                    ctx.assetPath + ": " + e.Kind + ": " + e.Message + WasmSettings.Hint(e.Message),
                    file
                );
            }
            // References to the asset hold an id made from this name: it must never change.
            ctx.AddObjectToAsset("module", file);
            ctx.SetMainObject(file);
        }

        static void Check(byte[] file)
        {
#if WASM_COMPONENTS
            // A game reads it with new ComponentFile(file.Bytes).
            if (ComponentFile.Is(file))
            {
                new ComponentFile(file);
                return;
            }
#endif
            var module = new Module(file);
#if WASM_NO_LOWERED || WASM_NO_PIECES
            // It would only say so when the game starts it.
            string[] names = module.ImportNames;
            for (int i = 0; i < names.Length; i += 2)
                if (names[i] == "lower")
                    throw new WasmTrap(
                        TrapKind.Unlinkable,
                        "the module was translated by tools/lower, and WASM_NO_LOWERED took what it needs out of this build"
                    );
#endif
        }
    }

#if !WASM_NO_BEHAVIOUR
    /// <summary>The fields of the component that do something: those for a server only when the module comes from one.</summary>
    [CustomEditor(typeof(WasmBehaviour)), CanEditMultipleObjects]
    sealed class WasmBehaviourInspector : UnityEditor.Editor
    {
        static readonly string[] asset =
            {
                "Place",
                "PublicKey",
                "SignedName",
                "LowestVersion",
                "HighestVersion",
                "TimeoutSeconds",
                "MaxDownloadMegabytes",
            },
            file =  { "Asset", "TimeoutSeconds", "MaxDownloadMegabytes" },
            url =  { "Asset" },
            none =  { };

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            SerializedProperty source = serializedObject.FindProperty("Source");
            DrawPropertiesExcluding(
                serializedObject,
                source.hasMultipleDifferentValues ? none
                    : source.enumValueIndex == (int)WasmSource.Asset ? asset
                    : source.enumValueIndex == (int)WasmSource.File ? file
                    : url
            );
            serializedObject.ApplyModifiedProperties();
        }
    }
#endif

    /// <summary>Shows what a module exports and imports.</summary>
    [CustomEditor(typeof(WasmFile))]
    sealed class WasmFileInspector : UnityEditor.Editor
    {
        string text;

        public override void OnInspectorGUI()
        {
            if (text == null)
                text = Describe((WasmFile)target);
            EditorGUILayout.LabelField(text, EditorStyles.wordWrappedLabel);
        }

        internal static string Describe(WasmFile file)
        {
            string kb = (file.Bytes.Length + 1023) / 1024 + " KB";
            Module m;
            try
            {
#if WASM_COMPONENTS
                if (ComponentFile.Is(file.Bytes))
                {
                    var c = new ComponentFile(file.Bytes);
                    string needs = string.Join(", ", c.ImportNames);
                    return kb
                        + ", a component: new ComponentFile(file.Bytes) in C#\nExports: "
                        + string.Join(", ", c.ExportNames)
                        + "\nImports: "
                        + (needs.Length > 0 ? needs : "none");
                }
#endif
                m = new Module(file.Bytes, false);
            }
            catch (WasmTrap e)
            {
                return e.Kind + ": " + e.Message;
            }
            string text = kb + "\nExports: " + string.Join(", ", m.ExportNames) + "\nImports: ";
            string[] names = m.ImportNames;
            for (int i = 0; i < names.Length; i += 2)
                text += (i > 0 ? ", " : "") + names[i] + "." + names[i + 1];
            return names.Length > 0 ? text : text + "none";
        }
    }
}
