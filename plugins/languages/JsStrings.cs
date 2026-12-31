#if !WASM_NO_GC || !WASM_NO_LOWERED && !WASM_NO_PIECES
using System;

#nullable disable
#if UNITY_5_3_OR_NEWER
// Without these lines a WebGL build does not check arrays. The attribute is in Runtime/Checks.cs of the package, src/PocketWasm/Checks.cs here: copy that file too, once.
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, true)]
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, true)]
#endif

namespace PocketWasm.Languages
{
    /// <summary>The texts that JavaScript lends to languages with garbage collection, "JS String Builtins" of WebAssembly 3.0, here with the texts of C#: Dart, Java (TeaVM), Scala.js and others ask for them.
    /// The functions are of the module "wasm:js-string", and each constant text is a variable whose name is the text.</summary>
    public static class JsStrings
    {
        const string Name = "wasm:js-string";

        /// <summary>Gives a module what it imports of them.</summary>
        /// <param name="constants">The module name of the constant texts. Each tool has its own: "" in Dart and Scala.js.</param>
        public static Imports AddTo(Imports imports, Module module, Store store, Bridge bridge, string constants = null)
        {
            string[] names = module.ImportNames;
            for (int i = 0; constants != null && i < names.Length; i += 2)
                if (names[i] == constants)
                    imports.Add(constants, names[i + 1], new Global(store, 'e', store.Reference(names[i + 1])));

            imports.Add(Name, "test", null, c => store.Object(c.Long(0)) is string ? 1 : 0);
            imports.Add(Name, "cast", null, c =>
            {
                Text(store, c.Long(0));
                return c.Long(0);
            });
            imports.Add(Name, "fromCharCodeArray", null, c =>
                New(c, store, bridge.Text(c, c.Long(0), c.Int(1), c.Int(2) - c.Int(1)))
            );
            imports.Add(Name, "intoCharCodeArray", null, c =>
            {
                string text = Text(store, c.Long(0));
                c.Spend(text.Length);
                bridge.Write(c, c.Long(1), c.Int(2), text);
                return text.Length;
            });
            imports.Add(Name, "fromCharCode", null, c => New(c, store, ((char)c.Int(0)).ToString()));
            imports.Add(Name, "fromCodePoint", null, c =>
            {
                if ((uint)c.Int(0) > 0x10FFFF)
                    throw new WasmTrap(TrapKind.Trap, "no character has this number");
                return New(c, store, Character(c.Int(0)));
            });
            imports.Add(Name, "charCodeAt", null, c => Text(store, c.Long(0))[Index(c, store)]);
            imports.Add(Name, "codePointAt", null, c =>
            {
                string text = Text(store, c.Long(0));
                int i = Index(c, store);
                return char.IsHighSurrogate(text[i]) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1])
                    ? char.ConvertToUtf32(text[i], text[i + 1])
                    : text[i];
            });
            imports.Add(Name, "length", null, c => Text(store, c.Long(0)).Length);
            imports.Add(Name, "concat", null, c => Join(c, store));
            imports.Add(Name, "substring", null, c =>
            {
                string text = Text(store, c.Long(0));
                uint from = (uint)c.Int(1),
                    to = Math.Min((uint)c.Int(2), (uint)text.Length);
                return New(c, store, from >= to ? "" : text.Substring((int)from, (int)(to - from)));
            });
            imports.Add(Name, "equals", null, c =>
            {
                string a = c.Long(0) == 0 ? null : Text(store, c.Long(0)),
                    b = c.Long(1) == 0 ? null : Text(store, c.Long(1));
                c.Spend((a?.Length ?? 0) >> 3);
                return a == b ? 1 : 0;
            });
            imports.Add(Name, "compare", null, c =>
            {
                string a = Text(store, c.Long(0));
                c.Spend(a.Length >> 3);
                return Math.Sign(string.CompareOrdinal(a, Text(store, c.Long(1))));
            });
            return imports;
        }

        /// <summary>The text behind a reference.</summary>
        public static string Text(Store store, long reference)
        {
            return store.Object(reference) as string ?? throw new WasmTrap(TrapKind.Trap, "not a text");
        }

        /// <summary>A character as a text; one that is half of a pair stays as it is.</summary>
        internal static string Character(int code)
        {
            return code < 0x10000 ? ((char)code).ToString() : char.ConvertFromUtf32(code);
        }

        // Texts are in the memory of C#, which Limits.Bytes does not count. Fuel limits them: eight steps for each character, so ten billion steps make 2.5 GB at most. And no text is longer than this.
        internal const int Most = 1 << 24;

        /// <summary>Call it before a text is made whose length the module chose.</summary>
        internal static void Room(Call c, long length)
        {
            if (length > Most)
                throw new WasmTrap(TrapKind.Limit, "a text of more than 16 million characters");
            c.Spend(20 + length * 8);
        }

        internal static long New(Call c, Store store, string text)
        {
            Room(c, text.Length);
            return store.Reference(text);
        }

        /// <summary>Two texts as one.</summary>
        internal static long Join(Call c, Store store)
        {
            string a = Text(store, c.Long(0)),
                b = Text(store, c.Long(1));
            Room(c, (long)a.Length + b.Length);
            return store.Reference(a + b);
        }

        static int Index(Call c, Store store)
        {
            int i = c.Int(1);
            if ((uint)i >= (uint)Text(store, c.Long(0)).Length)
                throw new WasmTrap(TrapKind.Trap, "out of bounds text access");
            return i;
        }
    }
}
#endif
