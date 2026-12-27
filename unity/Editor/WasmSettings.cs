using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace WasmCore.Editor
{
    /// <summary>
    /// The page <c>WebAssembly</c> in the project's settings: which parts of the engine a game contains. Each tick is a scripting define symbol. Unity compiles nothing of a part that is off,
    /// so a game has nothing of it, whatever its stripping level is.
    /// </summary>
    static class WasmSettings
    {
        internal sealed class Part
        {
            public string Name,
                Symbol,
                Text,
                Without,
                Needs, // Needs: the symbol of a part that this one does not work without
                Inside; // the symbol of an extra that has this one in it: the page shows it with that one only
            public bool InTiny,
                IsExtra; // an extra is not in Full

            // Whether the symbol leaves the part out, or takes it in.
            public bool IsLeftOut
            {
                get { return Symbol.StartsWith("WASM_NO_", StringComparison.Ordinal); }
            }
        }

        // Full is each finished part of WebAssembly. A line for each symbol: ../stage.sh reads this list too, and the errors of the component say these names.
        internal static readonly Part[] Parts =
        {
            new Part
            {
                Name = "Validator",
                Symbol = "WASM_NO_VALIDATOR",
                InTiny = true,
                Text = "refuses a wrong module before it runs, in the importer too",
                Without =
                    "a wrong module can give wrong results or a WasmTrap in the middle. It still cannot reach the game's memory",
            },
            new Part
            {
                Name = "SIMD",
                Symbol = "WASM_NO_SIMD",
                Text = "operations on 128 bits, which compilers use for images, sound and mathematics",
                Without = "Malformed: the module needs a part that WASM_NO_SIMD took out of this build",
            },
            new Part
            {
                Name = "Relaxed SIMD",
                Symbol = "WASM_NO_RELAXED_SIMD",
                Needs = "WASM_NO_SIMD",
                Text = "a few more of them, which may round in another way on another device",
                Without = "Malformed: the module needs a part that WASM_NO_RELAXED_SIMD took out of this build",
            },
            new Part
            {
                Name = "Exceptions",
                Symbol = "WASM_NO_EXCEPTIONS",
                Text =
                    "try, catch and throw of C++ and others, as WebAssembly 3.0 has them. The events of the panel do without",
                Without = "Malformed: the module needs a part that WASM_NO_EXCEPTIONS took out of this build",
            },
            new Part
            {
                Name = "Tail calls",
                Symbol = "WASM_NO_TAIL_CALLS",
                Text = "calls that end a function without taking stack, for functional languages and some interpreters",
                Without = "Malformed: the module needs a part that WASM_NO_TAIL_CALLS took out of this build",
            },
            new Part
            {
                Name = "Typed references",
                Symbol = "WASM_NO_FUNCTION_REFERENCES",
                Text = "references to functions of one type, which some compilers use",
                Without = "Malformed: the module needs a part that WASM_NO_FUNCTION_REFERENCES took out of this build",
            },
            new Part
            {
                Name = "Objects",
                Symbol = "WASM_NO_GC",
                Needs = "WASM_NO_FUNCTION_REFERENCES",
                Text = "objects that the engine frees by itself (WasmGC), for Kotlin, Dart, Java and others",
                Without = "Malformed: the module needs a part that WASM_NO_GC took out of this build",
            },
            new Part
            {
                Name = "Other memories",
                Symbol = "WASM_NO_MEMORIES",
                Text = "several memories in a module, addresses of 64 bits, pages of 1 byte, memory.discard",
                Without = "Malformed: the module needs a part that WASM_NO_MEMORIES took out of this build",
            },
            new Part
            {
                Name = "Memory in pieces",
                Symbol = "WASM_NO_PIECES",
                Text = "memory takes room where a module wrote to it, and grows without a copy",
                Without = "all pages of a module take room from the start. Scripts run some percent faster",
                InTiny = true,
            },
            new Part
            {
                Name = "WASI",
                Symbol = "WASM_NO_WASI",
                Text =
                    "what programs of C, Rust and others need to start and to print: the Console gets their text. No files and no network",
                Without = "Unlinkable: unknown import: wasi_snapshot_preview1.fd_write",
            },
            new Part
            {
                Name = "Saved states",
                Symbol = "WASM_NO_SNAPSHOTS",
                Text =
                    "Instance.Save, Restore and Continue: the state of a module as bytes, to go back to it after a script that ran too long, or to go on from it at the next start of the game",
                Without = "C# that uses a state does not compile",
            },
            new Part
            {
                Name = "Saved starts",
                Symbol = "WASM_NO_SAVED_START",
                Needs = "WASM_NO_SNAPSHOTS",
                Text =
                    "the component WebAssembly Saved Start, which does a long start once and keeps its state on the device. A module that tools/started has started on your computer needs nothing of it",
                Without = "each start is a first one",
            },
            new Part
            {
                Name = "Pausing",
                Symbol = "WASM_NO_PAUSE",
                Text = "calls that go on in the next frame, and C# functions whose result comes later",
                Without = "a function of a frame that takes too many steps ends in an error",
                InTiny = true,
            },
            new Part
            {
                Name = "Stacks",
                Symbol = "WASM_NO_STACKS",
                Text =
                    "the class Stacks, with which a plugin keeps many calls that go on by turns, for tasks and async",
                Without = "C# that uses it does not compile",
                InTiny = true,
            },
            new Part
            {
                Name = "Joining",
                Symbol = "WASM_NO_JOIN",
                Text =
                    "the class Joiner, with which a module can write code for itself while it runs. The game decides who may",
                Without = "C# that uses it does not compile",
            },
            new Part
            {
                Name = "Services",
                Symbol = "WASM_NO_SERVICES",
                Text =
                    "the class Services: files in one folder, the time, random bytes, streams. A plugin makes WASI of them. With the stripping level High it is only in a game that uses it",
                Without = "C# that uses it does not compile",
                InTiny = true,
            },
            new Part
            {
                Name = "Calls of a trap",
                Symbol = "WASM_NO_TRACES",
                Text =
                    "an error says which functions of the module ran and where each was, also in a finished game. tools/where.mjs of the repository finds the lines of the source",
                Without = "an error says what went wrong, and not where",
            },
            new Part
            {
                Name = "Unity components",
                Symbol = "WASM_NO_BEHAVIOUR",
                InTiny = true,
                Text =
                    "the components WebAssembly and WebAssembly Saved Start, which run a module of a scene. A game that makes its modules in C#, with new Instance, needs neither. With High they are only in a game that uses them",
                Without =
                    "the scripts are missing in scenes that have these components, and C# that uses WasmBehaviour does not compile, the samples too",
            },
            new Part
            {
                Name = "Modules from a server",
                Symbol = "WASM_NO_URL",
                Needs = "WASM_NO_BEHAVIOUR",
                Text =
                    "the source Url of the component. If nothing else in the game uses UnityWebRequest, a phone downloads some 620 KB more, most of it Unity's own C++",
                Without = "modules from a server are not in this game",
            },
            new Part
            {
                Name = "Kept modules",
                Symbol = "WASM_NO_LOADER",
                InTiny = true,
                Text =
                    "a module of a server stays on the device, so the next start does not wait for the server and works without a network. Also the class Loader",
                Without = "each start asks the server, and C# that uses Loader does not compile",
            },
            new Part
            {
                Name = "Translated modules",
                Symbol = "WASM_LOWERED",
                Needs = "WASM_NO_PIECES",
                IsExtra = true,
                Text =
                    "modules with objects, such as those of Kotlin, that tools/lower of the repository translated before you published them. They run without the ticks Objects, Exceptions and SIMD. "
                    + "With C++ and other languages without objects a translated module needs no tick",
                Without = "Unlinkable: unknown import: lower.clean",
            },
            new Part
            {
                Name = "Programs for threads",
                Symbol = "WASM_ATOMICS",
                IsExtra = true,
                Text =
                    "atomic instructions and shared memories, so that a module that was built for threads runs on one. No thread starts by itself. "
                    + "Not in Full, because it is no part of WebAssembly 3.0",
                Without = "Malformed: illegal opcode: atomic instructions need a build with WASM_ATOMICS",
            },
            new Part
            {
                Name = "The browser's engine",
                Symbol = "WASM_BROWSER",
                IsExtra = true,
                Text =
                    "the class Browser, with which a WebGL game gives a module to the browser's own WebAssembly, 14 to 19 times as fast as the interpreter. The game says for which modules. "
                    + "A WebGL build with it is some 13 KB larger with Brotli. Other platforms get nothing but a method that says no",
                Without = "C# that uses it does not compile, and modules are interpreted in a browser too",
            },
            new Part
            {
                Name = "Signed modules",
                Symbol = "WASM_SIGNATURES",
                Needs = "WASM_NO_LOADER",
                IsExtra = true,
                Text =
                    "takes only modules that your key signed (Ed25519), for their name and version. "
                    + "No expert has checked this code. Not in Full, because it is no part of WebAssembly, and a game that trusts its server and HTTPS does not need it",
                Without = "signatures are not in this game",
            },
            new Part
            {
                Name = "One class for all guests",
                Symbol = "WASM_GUESTS",
                Needs = "WASM_NO_PAUSE",
                IsExtra = true,
                Text =
                    "write [Guest] on a class of the game, and plugins in Rust, C, C++ or Go and scripts in JavaScript or Lua can use it. "
                    + "The menu Tools > WebAssembly writes the files for who makes them. With the stripping level High the size above is for a game that does not use it yet",
                Without = "C# with [Guest] does not compile",
            },
            new Part
            {
                Name = "Plugins for them",
                Symbol = "WASM_NO_GUEST_PLUGINS",
                Inside = "WASM_GUESTS",
                IsExtra = true,
                Text = "the functions of these classes for compiled plugins, over a .wit file",
                Without = "the method AddTo of such a class is not there, so only scripts can use it",
            },
            new Part
            {
                Name = "Scripts for them",
                Symbol = "WASM_NO_GUEST_SCRIPTS",
                Inside = "WASM_GUESTS",
                IsExtra = true,
                Text = "the class ScriptHost, for QuickJS, Lua and other script engines",
                Without = "C# that uses ScriptHost does not compile",
            },
            new Part
            {
                Name = "Component Model",
                Symbol = "WASM_COMPONENTS",
                Needs = "WASM_NO_PAUSE",
                IsExtra = true,
                Text =
                    "the classes ComponentFile and ComponentInstance: functions with texts, lists and records, and programs of WASI 0.2 and 0.3. "
                    + "Not in Full, because the component of this package runs modules only. With the stripping level High it is only in a game that uses it",
                Without = "components end in an error, and C# that uses these classes does not compile",
            },
            new Part
            {
                Name = "Async in components",
                Symbol = "WASM_NO_ASYNC",
                Inside = "WASM_COMPONENTS",
                IsExtra = true,
                Text =
                    "functions with async, streams, futures and threads. WASI 0.3 needs them, WASI 0.2 does not. A function of yours can give its result later in both",
                Without = "Malformed: the module needs a part that WASM_NO_ASYNC took out of this build",
            },
        };

        /// <summary>For an error that names a symbol: which tick it is.</summary>
        internal static string Hint(string message)
        {
            Part best = null;
            foreach (Part p in Parts)
                if (message.Contains(p.Symbol) && (best == null || p.Symbol.Length > best.Symbol.Length))
                    best = p;
            return best == null
#if !WASM_NO_BEHAVIOUR
                ? WasmBehaviour.Hint(message)
#else
                ? ""
#endif
                : ". It is the tick \"" + best.Name + "\" in Project Settings > WebAssembly";
        }

        /// <summary>The parts that this editor was compiled with.</summary>
        internal static string Compiled
        {
            get
            {
                string on = "";
#if !WASM_NO_VALIDATOR
                on += "validator ";
#endif
#if !WASM_NO_SIMD
                on += "simd ";
#endif
#if !WASM_NO_EXCEPTIONS
                on += "exceptions ";
#endif
#if !WASM_NO_TAIL_CALLS
                on += "tail-calls ";
#endif
#if !WASM_NO_RELAXED_SIMD
                on += "relaxed-simd ";
#endif
#if !WASM_NO_FUNCTION_REFERENCES
                on += "typed-references ";
#endif
#if !WASM_NO_GC
                on += "objects ";
#endif
#if WASM_LOWERED
                on += "translated ";
#endif
#if WASM_COMPONENTS
                on += "components ";
#endif
                return on;
            }
        }

        static NamedBuildTarget Selected
        {
            get { return NamedBuildTarget.FromBuildTargetGroup(EditorUserBuildSettings.selectedBuildTargetGroup); }
        }
        static readonly Dictionary<string, bool> changes = new Dictionary<string, bool>(); // ticks that Apply has not written yet, by their symbol
        static bool isCustom; // chosen, though the ticks are those of Full or Tiny

        [SettingsProvider]
        internal static SettingsProvider Page()
        {
            changes.Clear();
            isCustom = false;
            return new SettingsProvider(
                "Project/WebAssembly",
                SettingsScope.Project,
                new[] { "WebAssembly", "wasm", "size" }.Concat(Parts.Select(p => p.Name))
            )
            {
                guiHandler = search => Show(),
            };
        }

        static void Show()
        {
            bool isHigh = PlayerSettings.GetManagedStrippingLevel(Selected) == ManagedStrippingLevel.High;
            Part[] own = Parts.Where(p => !p.IsExtra).ToArray();
            bool isFull = own.All(IsTicked),
                isTiny = own.All(p => IsTicked(p) == p.InTiny);
            int before =
                isCustom || !isFull && !isTiny ? 2
                : isFull ? 0
                : 1;
            int full = WasmSizes.Of("FULL", isHigh),
                tiny = WasmSizes.Of("TINY", isHigh);
            int choice = EditorGUILayout.Popup(
                "WebAssembly in the game",
                before,
                new[] { "Full (" + KB(full) + ")", "Tiny (" + KB(tiny) + ")", "Custom" }
            );
            if (choice != before)
            {
                isCustom = choice == 2;
                foreach (Part p in own)
                    if (choice < 2)
                        Tick(p, choice == 0 || p.InTiny);
            }
            Text(
                "Tiny saves "
                    + KB(full - tiny)
                    + " of download. It leaves out "
                    + string.Join(", ", own.Where(p => !p.InTiny).Select(p => p.Name))
                    + "."
            );
            Text(
                "A module that needs a part that is off gets an error with the name of its tick, in the editor when its file is imported."
            );
            if (choice == 2)
                foreach (Part p in own)
                    Show(p, isHigh);
            EditorGUILayout.Space();
            foreach (Part p in Parts)
                if (p.IsExtra && (p.Inside == null || IsTicked(Parts.First(x => x.Symbol == p.Inside))))
                    Show(p, isHigh);
            bool isSmall = HasFlags;
            // The numbers of docs/research/2026-12-26-what-tiny-weighs.md.
            if (
                EditorGUILayout.ToggleLeft("Smaller code for Android, of the whole game (some 7 %)", isSmall) != isSmall
            )
                changes[WasmAndroidFlags.Symbol] = !isSmall;
            EditorGUI.indentLevel += 2;
            Text(
                "builds all C++ of the game with two more flags, that of Unity's il2cpp too: a small game had 2.51 MB to download in place of 2.72. It runs as fast. "
                    + "A crash report of a phone can have fewer lines, and below Android 6 as the lowest version only a third of it is saved. Not tried on a phone yet."
            );
            EditorGUI.indentLevel -= 2;
            EditorGUILayout.Space();
            Text(
                "KB are what a phone downloads, measured with the stripping level "
                    + (isHigh ? "High, which this project has" : "Minimal")
                    + " (Player > Managed Stripping Level). These ticks are for all platforms."
            );
            using (new EditorGUI.DisabledScope(changes.Count == 0))
                if (GUILayout.Button("Apply: Unity compiles again", GUILayout.ExpandWidth(false)))
                    Apply();
        }

        static void Show(Part p, bool isHigh)
        {
            bool isOn = IsTicked(p);
            if (EditorGUILayout.ToggleLeft(p.Name + " (" + KB(WasmSizes.Of(p.Symbol, isHigh)) + ")", isOn) != isOn)
                Tick(p, !isOn);
            EditorGUI.indentLevel += 2;
            Text(p.Text + ". Without it: " + p.Without + ".");
            EditorGUI.indentLevel -= 2;
        }

        static void Text(string text)
        {
            EditorGUILayout.LabelField(text, EditorStyles.wordWrappedMiniLabel);
        }

        static string KB(int bytes)
        {
            return (bytes / 1000.0).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " KB";
        }

        static bool IsTicked(Part p)
        {
            return changes.TryGetValue(p.Symbol, out bool isOn) ? isOn : IsOn(p, Selected);
        }

        static bool HasFlags
        {
            get
            {
                PlayerSettings.GetScriptingDefineSymbols(NamedBuildTarget.Android, out string[] symbols);
                return changes.TryGetValue(WasmAndroidFlags.Symbol, out bool isOn)
                    ? isOn
                    : Array.IndexOf(symbols, WasmAndroidFlags.Symbol) >= 0;
            }
        }

        // A part that needs another one goes with it.
        static void Tick(Part p, bool on)
        {
            if (IsOn(p, Selected) == on)
                changes.Remove(p.Symbol);
            else
                changes[p.Symbol] = on;
            foreach (Part other in Parts)
                if ((on ? other.Symbol == p.Needs : other.Needs == p.Symbol) && IsTicked(other) != on)
                    Tick(other, on);
        }

        internal static bool IsOn(Part p, NamedBuildTarget target)
        {
            PlayerSettings.GetScriptingDefineSymbols(target, out string[] symbols);
            return Array.IndexOf(symbols, p.Symbol) >= 0 != p.IsLeftOut;
        }

        // For all platforms, so that a game is the same on each: also what another platform had of its own. Unity compiles again by itself.
        static void Apply()
        {
            bool[] on = Parts.Select(IsTicked).ToArray();
            bool isSmall = HasFlags;
            foreach (
                NamedBuildTarget target in new[]
                {
                    NamedBuildTarget.Standalone,
                    NamedBuildTarget.Server,
                    NamedBuildTarget.iOS,
                    NamedBuildTarget.Android,
                    NamedBuildTarget.WebGL,
                    Selected,
                }.Distinct()
            )
            {
                PlayerSettings.GetScriptingDefineSymbols(target, out string[] symbols);
                var all = new List<string>(symbols);
                for (int i = 0; i < Parts.Length; i++)
                {
                    bool isThere = on[i] != Parts[i].IsLeftOut;
                    if (isThere == all.Contains(Parts[i].Symbol))
                        continue;
                    if (isThere)
                        all.Add(Parts[i].Symbol);
                    else
                        all.RemoveAll(x => x == Parts[i].Symbol);
                }
                all.RemoveAll(x => x == WasmAndroidFlags.Symbol);
                if (isSmall && target.Equals(NamedBuildTarget.Android))
                    all.Add(WasmAndroidFlags.Symbol);
                if (!all.SequenceEqual(symbols))
                    PlayerSettings.SetScriptingDefineSymbols(target, all.ToArray());
            }
            changes.Clear();
        }
    }
}
