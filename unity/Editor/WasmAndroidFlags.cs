using System;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace WasmCore.Editor
{
    /// <summary>
    /// Two flags of clang and the linker that make the machine code of a whole game for Android smaller, with all that is not of this package.
    /// The arguments of il2cpp are the same for all platforms, and Apple's linker does not know the second flag. So they are there only while Unity builds for Android.
    /// </summary>
    sealed class WasmAndroidFlags : IPreprocessBuildWithReport, IPostprocessBuildWithReport
    {
        /// <summary>The tick, as a scripting define symbol of Android: so it is in the settings of the project, for each computer. No code asks for it.</summary>
        internal const string Symbol = "WASM_ANDROID_FLAGS";

        // Tables for a debugger that stops between two calls.
        const string Tables = "--compiler-flags=-fno-asynchronous-unwind-tables";

        // The addresses that Android puts in when it loads the library, in a short form. Android 6 is the first that reads it.
        const string Addresses = "--linker-flags=-Wl,--pack-dyn-relocs=android";

        public int callbackOrder
        {
            get { return 0; }
        }

        public void OnPreprocessBuild(BuildReport report)
        {
            PlayerSettings.GetScriptingDefineSymbols(NamedBuildTarget.Android, out string[] symbols);
            // A build that failed did not take them out.
            string args = Without(PlayerSettings.GetAdditionalIl2CppArgs());
            if (report.summary.platform == BuildTarget.Android && Array.IndexOf(symbols, Symbol) >= 0)
            {
                bool isOld = (int)PlayerSettings.Android.minSdkVersion < 23;
                // il2cpp takes each of the two once.
                if (args.Contains("--compiler-flags") || args.Contains("--linker-flags"))
                    Debug.LogWarning(
                        "WebAssembly: the tick for a smaller Android game does nothing, because the project has flags of its own in PlayerSettings.SetAdditionalIl2CppArgs. Add these to them: "
                            + Tables
                            + (isOld ? "" : " " + Addresses)
                    );
                else
                    args = (args + " " + Tables + (isOld ? "" : " " + Addresses)).Trim();
            }
            Set(args);
        }

        public void OnPostprocessBuild(BuildReport report)
        {
            Set(Without(PlayerSettings.GetAdditionalIl2CppArgs()));
        }

        static string Without(string args)
        {
            return (args ?? "").Replace(Tables, "").Replace(Addresses, "").Trim();
        }

        static void Set(string args)
        {
            if (args != (PlayerSettings.GetAdditionalIl2CppArgs() ?? ""))
                PlayerSettings.SetAdditionalIl2CppArgs(args);
        }
    }
}
