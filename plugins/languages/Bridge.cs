#if !WASM_NO_GC || WASM_LOWERED_VALUES
using System;
using System.Runtime.InteropServices;

#if UNITY_5_3_OR_NEWER
// Without these lines a WebGL build does not check arrays. The attribute is in Runtime/Checks.cs of the package, src/WasmCore/Checks.cs here: copy that file too, once.
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, true)]
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, true)]
#endif

namespace WasmCore.Languages
{
    /// <summary>An object of a module that C# keeps between two calls.</summary>
    public sealed class Kept
    {
        public readonly long Reference;
#if !WASM_NO_GC
        readonly Held held;

        public Kept(Store store, Instance program, long reference)
        {
            Reference = reference;
            held = store.Hold(reference);
        }

        /// <summary>When C# does not need it any more.</summary>
        public void Release()
        {
            GC.KeepAlive(held);
        }
#else
        readonly Instance program;
        readonly long number;

        public Kept(Store store, Instance program, long reference)
        {
            Reference = reference;
            this.program = program;
            number = program.Call("lower.hold", reference);
        }

        /// <summary>When C# does not need it any more.</summary>
        public void Release()
        {
            program.Call("lower.release", number);
        }
#endif
    }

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
            var r = new Kept(helper.Store, program, list.Call(texts.Length));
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
#else
    /// <summary>The same for modules that tools/lower has translated: their arrays stand in their memory. For the other files here; one for each <see cref="Store"/>.</summary>
    public sealed class Bridge
    {
        // (table (export "table") 1 funcref) (func (export "hold") (param funcref) (table.set (i32.const 0) (local.get 0)))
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
            try
            {
                return table[0];
            }
            catch (IndexOutOfRangeException)
            {
                // The module has the import with another type, so this is any number.
                throw new WasmTrap(TrapKind.Trap, "no function");
            }
        }

        // A reference is 1 less than the place of an array. Its length stands 4 behind that place and its elements 8.
        static int Place(Memory memory, long array, int from, int count, int bytes)
        {
            int length = memory.ReadInt((int)array + 5);
            if (count < 0 || (uint)count > (uint)length || (uint)from > (uint)(length - count))
                throw new WasmTrap(TrapKind.Trap, "out of bounds array access");
            return (int)array + 9 + from * bytes;
        }

        /// <summary>A text from an array of characters of 16 bits, or of bytes that each are a character.</summary>
        public string Text(Call c, long array, int from, int count, bool bytes = false)
        {
            int at = Place(c.Memory, array, from, count, bytes ? 1 : 2);
            JsStrings.Room(c, count);
            if (!bytes)
                return new string(MemoryMarshal.Cast<byte, char>(c.Memory.Read(at, count * 2)));
            var said = new char[count];
            ReadOnlySpan<byte> all = c.Memory.Read(at, count);
            for (int i = 0; i < count; i++)
                said[i] = (char)all[i];
            return new string(said);
        }

        /// <summary>A list with a reference to each text, as Dart takes the arguments of a program.</summary>
        public Kept List(Instance program, string[] texts)
        {
            // 2: references, and 4 bytes for each.
            var r = new Kept(program.Store, program, program.Call("lower.array", 2, texts.Length, 2));
            for (int i = 0; i < texts.Length; i++)
            {
                int one = (int)program.Call("lower.in", program.Store.Reference(texts[i]));
                program.Memory.WriteInt((int)r.Reference + 9 + i * 4, one);
            }
            return r;
        }

        /// <summary>Writes a text into an array of characters of 16 bits.</summary>
        public void Write(Call c, long array, int to, string text)
        {
            c.Memory.Write(Place(c.Memory, array, to, text.Length, 2), MemoryMarshal.AsBytes(text.AsSpan()));
        }
    }
#endif
}
#elif WASM_LOWERED
#error Dart and Java need the define WASM_LOWERED_VALUES beside WASM_LOWERED
#endif
