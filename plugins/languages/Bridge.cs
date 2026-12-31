#if !WASM_NO_GC || !WASM_NO_LOWERED && !WASM_NO_PIECES
using System;
using System.Runtime.InteropServices;

#nullable disable
#if UNITY_5_3_OR_NEWER
// Without these lines a WebGL build does not check arrays. The attribute is in Runtime/Checks.cs of the package, src/PocketWasm/Checks.cs here: copy that file too, once.
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, true)]
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, true)]
#endif

namespace PocketWasm.Languages
{
#if !WASM_NO_GC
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
        public Kept List(Instance program, string[] texts)
        {
            var r = new Kept(program, list.Call(texts.Length));
            for (int i = 0; i < texts.Length; i++)
                set.Call(r.Reference, i, helper.Store.Reference(texts[i]));
            return r;
        }

        /// <summary>Writes a text into an array of characters of 16 bits.</summary>
        public void Write(Call c, long array, int to, string text)
        {
            for (int at = 0; at < text.Length; at += Most)
            {
                ReadOnlySpan<char> part = text.AsSpan(at, Math.Min(text.Length - at, Most));
                helper.Memory.Write(0, MemoryMarshal.AsBytes(part));
                write16.Call(array, to + at, part.Length);
            }
        }
    }

    /// <summary>An object of a module that C# needs later.</summary>
    public sealed class Kept
    {
        readonly Held held;

        public Kept(Instance program, long reference)
        {
            held = program.Store.Hold(reference);
        }

        /// <summary>The reference, to give it back to the module.</summary>
        public long Reference
        {
            get { return held.Reference; }
        }

        /// <summary>C# does not need it any more. Here C#'s own collector finds that out.</summary>
        public void Release() { }
    }
#else
    /// <summary>The same for a module that tools/lower made for a small app: its objects stand in its own memory, and a reference to one is a place there.</summary>
    public sealed class Bridge
    {
        // build.sh writes this line.
        const string Bytes = "AGFzbQEAAAABBQFgAXAAAwIBAAQEAXAAAQcQAgV0YWJsZQEABGhvbGQAAAoKAQgAQQAgACYACw==";

        readonly Function hold;
        readonly Table table;

        public Bridge(Store store)
        {
            var helper = new Instance(new Module(Convert.FromBase64String(Bytes)), null, store);
            hold = helper.Function("hold");
            table = (Table)helper.Export("table");
        }

        /// <summary>The function behind a reference that a module gave. Null for the reference to nothing.</summary>
        public Function Of(long reference)
        {
            hold.Call(reference);
            return table[0];
        }

        // Where the elements of an array begin: its type, its length and the elements stand one behind the other, and null is -1.
        static int Array(Call c, long array, int from, int count)
        {
            int at = (int)array;
            if (at == -1)
                throw new WasmTrap(TrapKind.Trap, "null array reference");
            int length = c.Memory.ReadInt(at + 5);
            if (from < 0 || count < 0 || from > length - count)
                throw new WasmTrap(TrapKind.Trap, "out of bounds array access");
            return at + 9;
        }

        /// <summary>A text from an array of characters of 16 bits, or of bytes that each are a character.</summary>
        public string Text(Call c, long array, int from, int count, bool bytes = false)
        {
            int at = Array(c, array, from, count);
            JsStrings.Room(c, count);
            if (!bytes)
                return new string(MemoryMarshal.Cast<byte, char>(c.Memory.Read(at + from * 2, count * 2)));
            var said = new System.Text.StringBuilder(count);
            foreach (byte one in c.Memory.Read(at + from, count))
                said.Append((char)one);
            return said.ToString();
        }

        /// <summary>A list with a reference to each text, as Dart takes the arguments of a program. Here it is always empty, because only the module could put something in.</summary>
        public Kept List(Instance program, string[] texts)
        {
            if (texts.Length > 0)
                throw new NotSupportedException(
                    "a program that tools/lower made simple takes no arguments: give them to it with a function of the game"
                );
            // References, none of them, 4 bytes each.
            return new Kept(program, Calls.Call(program.Function("lower.array"), 2, 0, 2));
        }

        /// <summary>Writes a text into an array of characters of 16 bits.</summary>
        public void Write(Call c, long array, int to, string text)
        {
            c.Memory.Write(Array(c, array, to, text.Length) + to * 2, MemoryMarshal.AsBytes(text.AsSpan()));
        }
    }

    /// <summary>An object of a module that C# needs later. The module's collector does not see the variables of C#, so it is told.</summary>
    public sealed class Kept
    {
        readonly Instance program;
        readonly long number;

        public Kept(Instance program, long reference)
        {
            this.program = program;
            Reference = reference;
            number = Calls.Call(program.Function("lower.hold"), reference);
        }

        /// <summary>The reference, to give it back to the module.</summary>
        public readonly long Reference;

        /// <summary>C# does not need it any more.</summary>
        public void Release()
        {
            Calls.Call(program.Function("lower.release"), number);
        }
    }
#endif
}
#endif
