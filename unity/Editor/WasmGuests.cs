#if WASM_GUESTS
using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace PocketWasm.Editor
{
    /// <summary>The files for who writes plugins and scripts, made from the classes with [Guest("name")]: name.wit, name.kt with guest.kt, name.d.ts, name.d.lua and name.pyi.</summary>
    static class WasmGuests
    {
        [MenuItem("Tools/WebAssembly/Write Files For Guests")]
        internal static void Write()
        {
            string folder = EditorUtility.SaveFolderPanel("Files for plugins and scripts", "", "");
            if (string.IsNullOrEmpty(folder))
                return;
            int count = 0;
            // The generator writes one such class into each assembly that has a class with a name.
            foreach (Assembly one in AppDomain.CurrentDomain.GetAssemblies())
            {
                System.Type files = one.GetType("PocketWasm.Generated.GuestFiles");
                if (files == null)
                    continue;
                files.GetMethod("Write").Invoke(null, new object[] { folder });
                count++;
            }
            if (count > 0)
                Debug.Log("WebAssembly: the files for plugins and scripts are in " + folder);
            else
                Debug.LogWarning("WebAssembly: no class of this project has [Guest(\"name\")]", null);
        }
    }
}
#endif
