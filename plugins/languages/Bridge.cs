#if !WASM_NO_GC
using System;
using System.Runtime.InteropServices;

#if UNITY_5_3_OR_NEWER
// Without these lines a WebGL build does not check arrays. The attribute is in Runtime/Checks.cs of the package, src/WasmCore/Checks.cs here: copy that file too, once.
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, true)]
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, true)]
#endif

namespace WasmCore.Languages
{
    /// <summary>Reads and writes arrays of a module's garbage collection, and calls functions that C# got as a reference: a module of 300 bytes does it, bridge.wat. For the other files here; one for each <see cref="Store"/>.</summary>
    public sealed class Bridge
    {
        // build.sh writes this line.
        const string Bytes =
            "AGFzbQEAAAABKQhedwFeeAFebwFgAXAAYANjAH9/AGADYwF/fwBgAX8BZAJgA2MCf28AAwcGAwQEBQYHBAQBcAABBQMBAAEHQQgGbWVtb3J5AgAFdGFibGUBAARob2xkAAAGcmVhZDE2AAEHd3JpdGUxNgACBXJlYWQ4AAMEbGlzdAAEA3NldAAFCqUBBggAQQAgACYACywBAX8CQANAIAMgAk8NASADQQF0IAAgASADavsNADsBACADQQFqIQMMAAsLCywBAX8CQANAIAMgAk8NASAAIAEgA2ogA0EBdC8BAPsOACADQQFqIQMMAAsLCywBAX8CQANAIAMgAk8NASADQQF0IAAgASADavsNATsBACADQQFqIQMMAAsLCwcAIAD7BwILCwAgACABIAL7DgIL";

        readonly Instance helper;
        readonly Function hold,
            read16,
            write16,
            read8,
            list,
            set;
        readonly Table table;
        const int Most = 32768;

        public Bridge(Store store)
        {
            helper = new Instance(new Module(Convert.FromBase64String(Bytes)), null, store);
            hold = helper.Function("hold");
            read16 = helper.Function("read16");
            write16 = helper.Function("write16");
            read8 = helper.Function("read8");
            list = helper.Function("list");
            set = helper.Function("set");
            table = (Table)helper.Export("table");
        }

        /// <summary>The function behind a reference that a module gave. Null for the reference to nothing.</summary>
        public Function Of(long reference)
        {
            hold.Call(reference);
            return table[0];
        }

        /// <summary>A text from an array of characters of 16 bits, or of bytes that each are a character.</summary>
        public string Text(Call c, long array, int from, int count, bool bytes = false)
        {
            if (count < 0)
                throw new WasmTrap(TrapKind.Trap, "a length below zero");
            JsStrings.Room(c, count);
            var said = new System.Text.StringBuilder();
            for (int at = 0; at < count; at += Most)
            {
                int part = Math.Min(count - at, Most);
                (bytes ? read8 : read16).Call(array, from + at, part);
                said.Append(new string(MemoryMarshal.Cast<byte, char>(helper.Memory.Read(0, part * 2))));
            }
            return said.ToString();
        }

        /// <summary>A list with a reference to each text, as Dart takes the arguments of a program.</summary>
        public Held List(string[] texts)
        {
            Held r = helper.Store.Hold(list.Call(texts.Length));
            for (int i = 0; i < texts.Length; i++)
                set.Call(r.Reference, i, helper.Store.Reference(texts[i]));
            return r;
        }

        /// <summary>Writes a text into an array of characters of 16 bits.</summary>
        public void Write(long array, int to, string text)
        {
            for (int at = 0; at < text.Length; at += Most)
            {
                ReadOnlySpan<char> part = text.AsSpan(at, Math.Min(text.Length - at, Most));
                helper.Memory.Write(0, MemoryMarshal.AsBytes(part));
                write16.Call(array, to + at, part.Length);
            }
        }
    }
}
#endif
