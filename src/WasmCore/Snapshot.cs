#if !WASM_NO_SNAPSHOTS
using System;
#if !WASM_NO_FUNCTION_REFERENCES
using ValType = System.Int32;
#else
using ValType = System.Byte;
#endif

namespace WasmCore
{
    // The state of an instance as bytes: its memory, the globals and tables that are its own or that it imported, and which segments it dropped.
    public sealed partial class Instance
    {
        /// <summary>An instance that goes on where <see cref="Save"/> was called on another one of the same module. Its start function does not run. Where a module has much to do at its start, as QuickJS has, this is faster.</summary>
        public static Instance Continue(byte[] state, Module module, Imports imports = null, Store store = null)
        {
            var instance = new Instance(module, imports, store, false);
            instance.Restore(state);
            return instance;
        }

        // "WCS3"
        const int Magic = 0x33534357;

        /// <summary>Saves the state, for <see cref="Restore"/> or <see cref="Continue"/>. Not while the module runs.</summary>
        /// <exception cref="InvalidOperationException">A table or global refers to a function of another module or of C#, to an exception or, with garbage collection, to an object.</exception>
        public byte[] Save()
        {
            Store.Idle();
            Here("saved");
            var w = new Writer();
            w.Int(Magic);
            w.Int(Reader.Sum(Module.Bytes, Module.Bytes.Length));
            w.Int(Given);
            foreach (Extern one in Items[3])
            {
                var g = (Global)one;
                long x = Store.Globals[g.Address];
                w.Int(Type.IsReference(g.Type) ? Number(g.Type, (int)x) : (int)x);
                w.Int((int)(x >> 32));
#if !WASM_NO_SIMD
                if (g.Type == Type.V128)
                {
                    w.Int((int)Store.GlobalsHigh[g.Address]);
                    w.Int((int)(Store.GlobalsHigh[g.Address] >> 32));
                }
#endif
            }
            foreach (Extern one in Items[1])
            {
                var t = (Table)one;
                w.Int(t.Items.Length);
                foreach (int item in t.Items)
                    w.Int(Number(t.Type, item));
            }
            foreach (int length in DataLengths)
                w.Int(length);
            foreach (int[] items in Elements)
                w.Int(items.Length);
            // Memory: its bytes, then how many words are 0, how many are not, these words, and so on.
            foreach (Extern item in Items[2])
            {
                var memory = (Memory)item;
                w.Int((int)memory.Size);
                w.Int((int)(memory.Size >> 32));
                var m = memory.Words;
                long words = memory.Size + 3 >> 2;
                for (long i = 0; i < words; )
                {
                    long from = i;
                    while (i < words && Memory.At(m, i << 2) == 0)
                        i++;
                    w.Int((int)(i - from));
                    from = i;
                    // A single 0 between others is no reason to stop.
                    while (i < words && (Memory.At(m, i << 2) != 0 || i + 1 < words && Memory.At(m, i + 1 << 2) != 0))
                        i++;
                    w.Int((int)(i - from));
                    for (; from < i; from++)
                        w.Int(Memory.At(m, from << 2));
                }
            }
            return w.Done();
        }

        /// <summary>Brings back a state that <see cref="Save"/> gave, of an instance of the same module. Not while the module runs.</summary>
        /// <exception cref="WasmTrap">The state is damaged or of another module. Part of it may be there already, so make a new instance then.</exception>
        public void Restore(byte[] state)
        {
            Store.Idle();
            Here("restored");
            // The last call may have left no fuel, such as an endless one, after which a game brings back a state.
            Store.Refuel();
            try
            {
#if !WASM_NO_GC
                Store.Tidy();
#endif
                var r = new Reader(state, 0, state.Length);
                if ((int)r.Fixed(4) != Magic || (int)r.Fixed(4) != Reader.Sum(Module.Bytes, Module.Bytes.Length))
                    Fail.Malformed("the state is not one of this module");
                bool again = false;
                Given = Ints.Max(Given, (int)r.Fixed(4));
                foreach (Extern one in Items[3])
                {
                    var g = (Global)one;
                    long x = r.Fixed(8);
                    if (Type.IsReference(g.Type))
                        x = Reference(g.Type, (int)x);
                    // Code has a global that never changes as a number, also the code of another module that imports it. Without the code nothing has it, so once is enough.
                    if (!again && !g.Mutable && x != Store.Globals[g.Address])
                    {
                        again = true;
                        Store.Remake();
                    }
                    Store.Globals[g.Address] = x;
#if !WASM_NO_SIMD
                    if (g.Type == Type.V128)
                        Store.GlobalsHigh[g.Address] = r.Fixed(8);
#endif
                }
                foreach (Extern one in Items[1])
                {
                    var t = (Table)one;
                    int length = (int)r.Fixed(4);
                    if ((uint)length > (uint)(state.Length - r.P) / 4)
                        Fail.Malformed("the state is damaged");
                    if (length < t.Least)
                        Fail.Malformed("the state is damaged");
                    if (length < t.Items.Length)
                    {
                        int had = t.Items.Length;
                        t.Items = new int[length];
                        Store.Take((length - had) * 4L);
                    }
                    else if (t.Grow(length - t.Items.Length, 0) < 0)
                        Fail.Limit("table too large");
                    for (int i = 0; i < length; i++)
                        t.Items[i] = Reference(t.Type, (int)r.Fixed(4));
                }
                for (int i = 0; i < DataLengths.Length; i++)
                    DataLengths[i] = r.Fixed(4) == 0 ? 0 : Module.Data[i].Length;
                for (int i = 0; i < Elements.Length; i++)
                    if (r.Fixed(4) == 0)
                        Elements[i] = new int[0];
                    else if (Elements[i].Length == 0)
                        Elements[i] = Segment(Module.Elements[i]);
                foreach (Extern item in Items[2])
                {
                    var memory = (Memory)item;
                    long size = r.Fixed(8);
                    if (size < memory.Least)
                        Fail.Malformed("the state is damaged");
                    memory.Clear(size);
                    // A size that is no whole number of words has another word at its end.
                    size = size + 3 & ~3;
                    for (long i = 0; i < size; )
                    {
                        i += r.Fixed(4) << 2;
                        int others = (int)r.Fixed(4);
                        if (i > size || (uint)others > (ulong)(size - i) >> 2)
                            Fail.Malformed("the state is damaged");
                        memory.Copy(new ReadOnlySpan<byte>(state, r.Skip(others * 4), others * 4), i);
                        i += others * 4L;
                    }
                }
            }
            catch (Exception e) when (!(e is WasmTrap))
            {
                throw Store.Converted(e);
            }
        }

        // A reference to a function as the number that the module has for it, plus 1.
        int Number(ValType type, int reference)
        {
#if !WASM_NO_FUNCTION_REFERENCES
            type = Type.Family(type);
#endif
#if !WASM_NO_GC
            // Objects are not saved. A small whole number is its own reference.
            if (reference == 0 || type != Type.Func && (reference & 1) != 0)
                return reference;
#else
#if !WASM_NO_LOWERED && !WASM_NO_PIECES
            // An object of the module is the number that it has there.
            if (type == Type.Extern && Store.Placed(this, reference) != 0)
                return Store.Placed(this, reference);
            if (reference == 0 || type == Type.Extern && (uint)reference < Store.First)
                return reference;
#else
            if (reference == 0 || type == Type.Extern)
                return reference;
#endif
#endif
            if (type == Type.Func)
            {
                // The functions of the module itself have numbers in a row.
                Extern[] all = Items[0];
                int last = all.Length - 1,
                    i = last < 0 ? -1 : last - (all[last].Address - reference);
                if (i >= Module.Imported[0] && i <= last)
                    return i + 1;
                for (i = 0; i < Module.Imported[0]; i++)
                    if (all[i].Address == reference || mine[i] == reference)
                        return i + 1;
            }
#if !WASM_NO_GC
            if (type != Type.Func && type != Type.Extern && type != Type.Exn)
                throw new InvalidOperationException(
                    "the module has objects with garbage collection, and they are in no saved state. So a plugin in Kotlin, for example, cannot be saved"
                );
#endif
            throw new InvalidOperationException("a table or global refers to something outside of the module");
        }

        int Reference(ValType type, int number)
        {
#if !WASM_NO_FUNCTION_REFERENCES
            ValType wanted = type;
            type = Type.Family(type);
            if (number == 0)
                Store.Admit(0, wanted);
#endif
#if !WASM_NO_GC
            // A whole number is a reference too, but not where only a structure, an array or an exception can stand.
            if (type != Type.Func && (number & 1) != 0)
            {
                Store.Admit(number, wanted);
                return number;
            }
            if (number == 0)
                return number;
#else
#if !WASM_NO_LOWERED && !WASM_NO_PIECES
            // Those from First on are objects of C#, which are in no state.
            if (type == Type.Extern && number < 0)
                return (int)Store.Box(this, number);
            if (number == 0 || type == Type.Extern && number < Store.First)
                return number;
#else
            if (number == 0 || type == Type.Extern)
                return number;
#endif
#endif
            if (type != Type.Func || (uint)(number - 1) >= (uint)Items[0].Length)
                Fail.Malformed("the state is damaged");
            // An imported function that was missing keeps its own number, so that a later link reaches it here too.
            int address =
                number <= mine.Length && mine[number - 1] != 0 ? mine[number - 1] : Items[0][number - 1].Address;
#if !WASM_NO_FUNCTION_REFERENCES
            Store.Admit(address, wanted);
#endif
            return address;
        }

        sealed class Writer
        {
            byte[] b = new byte[1024];
            int n;

            void Room(int more)
            {
                if (n + (long)more <= b.Length)
                    return;
                // The longest array of C#.
                const int most = 0x7FFFFFC7;
                if (n + (long)more > most)
                    Fail.State("the state is larger than an array of C# can be");
                Array.Resize(ref b, (int)Ints.Min(Ints.Max(b.Length * 2L, n + more), most));
            }

            public void Int(int x)
            {
                Room(4);
                b[n++] = (byte)x;
                b[n++] = (byte)(x >> 8);
                b[n++] = (byte)(x >> 16);
                b[n++] = (byte)(x >> 24);
            }

            public byte[] Done()
            {
                Array.Resize(ref b, n);
                return b;
            }
        }
    }
}
#endif
