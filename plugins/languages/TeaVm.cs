#if !WASM_NO_GC || !WASM_NO_LOWERED && !WASM_NO_PIECES
using System;
using System.Collections.Generic;
using System.Text;

#nullable disable
#if UNITY_5_3_OR_NEWER
// Without these lines a WebGL build does not check arrays. The attribute is in Runtime/Checks.cs of the package, src/PocketWasm/Checks.cs here: copy that file too, once.
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, true)]
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, true)]
#endif

namespace PocketWasm.Languages
{
    /// <summary>
    /// What Java programs want that TeaVM 0.17 made for its target WEBASSEMBLY_GC: time, lines to print, the texts of JsStrings.cs, and the few objects of JavaScript that main needs. The program can export functions with @Export and import some with @Import(module, name).
    /// <para>JSO, TeaVM's way to use JavaScript from Java, is not here: a call of it is a trap.</para>
    /// </summary>
    public sealed class TeaVm
    {
        // What stands for a function of JavaScript.
        sealed class Closure
        {
            public Function Function;
        }

        static readonly object Undefined = new object();

        /// <summary>Gets each line that the program prints, and whether it is an error.</summary>
        public Action<string, bool> Print;

        readonly Store store;
        readonly Bridge bridge;

        public TeaVm(Store store)
        {
            this.store = store;
            bridge = new Bridge(store);
        }

        /// <summary>Gives a module what it imports.</summary>
        /// <param name="file">The bytes of the module: at their end stands how much memory it wants.</param>
        public Imports AddTo(Imports imports, Module module, byte[] file)
        {
            string end = Encoding.ASCII.GetString(file, Math.Max(0, file.Length - 4096), Math.Min(file.Length, 4096));
            int pages = Number(end, "\"min\":"),
                data = Number(end, "\"dataSize\":");
            JsStrings.AddTo(imports, module, store, bridge, "teavm");
#if !WASM_NO_GC
            imports.Add("env", "memory", new Memory(store, pages, 32768));
#else
            // tools/lower put the objects behind it, so it is larger than TeaVM says.
            Memory memory = store.MemoryFor(module);
            if (memory != null)
                imports.Add("env", "memory", memory);
#endif
            imports.Add("teavmMemory", "heapOffset", new Global(store, 'i', data + 7 & ~7));
            imports.Add("teavmMemory", "maxSize", new Global(store, 'i', int.MaxValue));
            imports.Add("teavmMemory", "notifyHeapResized", null, c => 0);
            foreach (bool error in new[] { false, true })
            {
                var line = new StringBuilder();
                imports.Add("teavmConsole", error ? "putcharStderr" : "putcharStdout", null, c =>
                {
                    if (c.Int(0) != '\n' && line.Length < 100000)
                    {
                        line.Append((char)c.Int(0));
                        return 0;
                    }
                    string text = line.ToString();
                    line.Clear();
                    Print?.Invoke(text, error);
                    return 0;
                });
            }
            imports.Add("teavmDate", "currentTimeMillis", null, c =>
                Bits.Of((double)((DateTime.UtcNow.Ticks - 621355968000000000) / 10000))
            );
            // No stack: Java shows an exception without its places.
            imports.Add("teavm", "takeStackTrace", null, c => 0);
            imports.Add("teavm", "decorateException", null, c => 0);

            Add(imports, "stringBuiltinsSupported", c => 1);
            Add(imports, "isUndefined", c => store.Object(c.Long(0)) == Undefined ? 1 : 0);
            Add(imports, "defineFunction", c => store.Reference(new Closure { Function = bridge.Of(c.Long(0)) }));
            // Classes that Java shows to JavaScript: nobody makes one here.
            Add(imports, "createClass", c => store.Reference(new object()));
            Add(imports, "defineStaticMethod", c => 0);
            // Lines of JavaScript, here for the stack of an exception: it is empty.
            for (int i = 0; i < 5; i++)
            {
                Add(imports, "createFunction" + i, c => store.Reference(new object()));
                Add(imports, "callFunction" + i, c => store.Reference(Undefined));
            }
            // main reads the length of its arguments and then each one.
            Add(imports, "getProperty", c =>
            {
                object name = store.Object(c.Long(1)),
                    from = store.Object(c.Long(0));
                if (from is string[] list)
                {
                    if (name is string s && s == "length")
                        return store.Reference(list.Length);
                    if (name is int i && (uint)i < (uint)list.Length)
                        return store.Reference(list[i]);
                }
                return store.Reference(Undefined);
            });
            Add(imports, "wrapInt", c => store.Reference(c.Int(0)));
            Add(imports, "unwrapInt", c => store.Object(c.Long(0)) is int x ? x : 0);
            return imports;
        }

        /// <summary>Runs main.</summary>
        public void Run(Instance program, params string[] arguments)
        {
            var main = program.Export("main") as Global;
            if (main == null || !(store.Object(main.Value) is Closure closure))
                throw new WasmTrap(TrapKind.Unlinkable, "the program has no main");
            Calls.Call(closure.Function, store.Reference(arguments));
        }

        static int Number(string text, string name)
        {
            int at = text.LastIndexOf(name, StringComparison.Ordinal),
                r = 0;
            if (at < 0)
                throw new WasmTrap(TrapKind.Unlinkable, "no module of TeaVM: it does not say how much memory it wants");
            for (at += name.Length; at < text.Length && text[at] >= '0' && text[at] <= '9' && r < 100000000; at++)
                r = r * 10 + text[at] - '0';
            return r;
        }

        static void Add(Imports imports, string name, HostFunction function)
        {
            imports.Add("teavmJso", name, null, function);
        }
    }
}
#endif
