// wasi:logging for components: lines for the log of the game. The draft 0.1.0-draft, github.com/WebAssembly/wasi-logging at d31c41d0, which can still change.
using System;
using System.Diagnostics;
#if !WASM_COMPONENTS
using PocketWasm.Converted;
#endif

#nullable disable
#if UNITY_5_3_OR_NEWER
// Without these lines a WebGL build does not check arrays. The attribute is in Runtime/Checks.cs of the package, src/PocketWasm/Checks.cs here: copy that file too, once.
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, true)]
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, true)]
#endif

namespace PocketWasm.Components
{
    public sealed class WasiLogging
    {
        readonly Action<int, string, string> log;
        long minute;
        int inMinute;

        /// <summary>0 for trace, then debug, info, warnings, errors and critical. Less important lines go nowhere.</summary>
        public int Level = 2;

        /// <summary>More lines are dropped, and longer ones cut, without an error: a program that says too much is no reason to end it.</summary>
        public int LinesInMinute = 100,
            LettersInLine = 1000;

        /// <param name="log">Gets the level, the context, which is a word of the program's choice, and the line.</param>
        public WasiLogging(Action<int, string, string> log)
        {
            this.log = log ?? throw new ArgumentNullException(nameof(log));
        }

        public ComponentImports AddTo(ComponentImports imports)
        {
            return imports.Add("wasi:logging/logging@0.1.0-draft", "log", c =>
            {
                var of = c[0] as Case;
                var context = c[1] as string;
                var line = c[2] as string;
                // A component says itself what it gives. The levels go to 5, and a game may look for its word or colour for each.
                if (of == null || of.Index > 5 || context == null || line == null)
                    throw new WasmTrap(TrapKind.Trap, "wasi:logging gets a level and two texts");
                int level = of.Index;
                if (level < Level)
                    return null;
                long now = Stopwatch.GetTimestamp();
                if (minute <= now)
                {
                    minute = now + 60 * Stopwatch.Frequency;
                    inMinute = 0;
                }
                if (inMinute++ < LinesInMinute)
                    log(level, Cut(context), Cut(line));
                return null;
            });
        }

        string Cut(string s)
        {
            return s.Length > LettersInLine ? s.Substring(0, LettersInLine) + "..." : s;
        }
    }
}
