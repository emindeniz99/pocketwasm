#if !WASM_NO_SNAPSHOTS
using System;
#if !WASM_NO_FUNCTION_REFERENCES
using ValType = System.Int32;
#else
using ValType = System.Byte;
#endif

namespace PocketWasm
{
    // The state of an instance as bytes: its memory, globals and tables, and which segments it dropped. Beside its own things also those that the game made for it alone. What belongs to another module is in no state.
    public sealed partial class Instance
    {
        /// <summary>An instance that goes on where <see cref="Save"/> was called on another one of the same module. Its start function does not run. Where a module has much to do at its start, as QuickJS has, this is faster.</summary>
        public static Instance FromState(byte[] state, Module module, Imports imports = null, Store store = null)
        {
            var instance = new Instance(module, imports, store, false);
            instance.Restore(state);
            return instance;
        }

        // For what the instance has when its start is over: see Extern.Holder.
        void Holds()
        {
            for (int kind = 1; kind < 4; kind++)
            for (int i = 0; i < Items[kind].Length; i++)
            {
                Extern one = Items[kind][i];
                if (i >= Module.Imported[kind])
                    one.Holder = this;
                else if (one.Holder == null)
                {
                    one.Holder = this;
                    one.IsLent = true;
                }
                else if (one.IsLent && one.Holder != this)
                    one.Holder = one;
            }
        }

        // A state brings back what others would lose or get by it, so it is not possible then.
        void Alone(Extern one)
        {
            if (one.Holder != this && !(one is Global g && !g.Mutable))
                Fail.State(
                    "the module imports a "
                        + (
                            one is Memory ? "memory"
                            : one is Table ? "table"
                            : "global"
                        )
                        + " that another module has too, and a state would bring it back for both"
                );
        }

        // "WCS4"
        const int Magic = 0x34534357;

        // Says of which module a state is, 8 bytes in it behind the 8 of the key: the file as a polynomial modulo 2^61 - 1 at the place key, and each 7 bytes are a number of it.
        // Two files of 1 MB have the same one for less than one key in 10^12, whatever is in them. Who writes a module would have to know the key that a later run of a game draws, so nobody can make one that is taken for another.
        // It takes less time than Reader.Sum, 0.8 ms for 1 MB with il2cpp. With a key that everybody knows it would have to be a SHA-512, which takes four times as long at each start and 2.5 KB more.
        static long Tie(byte[] file, ulong key)
        {
            const ulong prime = (1UL << 61) - 1,
                low = (1UL << 31) - 1;
            ulong high = key >> 33 & low >> 1,
                r = (ulong)file.Length;
            key &= low;
            for (int i = 0; i < file.Length; )
            {
                ulong next = 0;
                for (int to = Ints.Min(i + 7, file.Length); i < to; i++)
                    next = next << 8 | file[i];
                // r * key in halves of 31 bits: 2^61 is 1 here, so 2^62 is 2.
                ulong above = r >> 31;
                r &= low;
                ulong middle = r * high + above * key;
                r = above * high * 2 + (middle >> 30) + ((middle & low >> 1) << 31) + r * key + next;
                r = (r & prime) + (r >> 61);
            }
            return (long)r;
        }

        /// <summary>Saves the state, for <see cref="Restore"/> or <see cref="FromState"/>. Not while the module runs. Equal states are equal bytes from the 21st on; the 16 before them, which know the module, are others in each run of the program. They hold its key, one for the whole run: whoever gives a state to strangers gives the key away, and with it they can make another module that <see cref="Restore"/> takes for this one.</summary>
        /// <exception cref="InvalidOperationException">A table or global refers to a function of another module, to an object of C#, to an exception or, with garbage collection, to an object. Or the module imports a memory, a table or a global that changes, and another module has it too. Or it joined others to itself that are still there.</exception>
        public byte[] Save()
        {
            Store.Idle();
            Here("saved");
#if !WASM_NO_JOIN
            Whole();
#endif
            // Twice: how long the state is, and then into an array of that length. One that grows took up to five times the room.
            var w = new Writer();
            long tie = Tie(Module.Bytes, NameHash.Key);
            Write(w, tie);
            w.Begin();
            Write(w, tie);
            return w.Bytes;
        }

        void Write(Writer w, long tie)
        {
            w.Int(Magic);
            w.Long((long)NameHash.Key);
            w.Long(tie);
            w.Int(Given);
            foreach (Extern one in Items[3])
            {
                var g = (Global)one;
                long x = Store.Globals[g.Address];
                Alone(one);
                w.Int(Type.IsReference(g.Type) ? Number(g.Type, (int)x) : (int)x);
                w.Int((int)(x >> 32));
#if !WASM_NO_SIMD
                if (g.Type == Type.V128)
                    w.Long(Store.GlobalsHigh[g.Address]);
#endif
            }
            foreach (Extern one in Items[1])
            {
                var t = (Table)one;
                Alone(t);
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
                Alone(memory);
                w.Long(memory.Size);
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
        }

        /// <summary>Brings back a state that <see cref="Save"/> gave, of an instance of the same module. Not while the module runs. When it ends in an exception, nothing changed.</summary>
        /// <exception cref="WasmTrap">The state is damaged or of another module, or there is too little room for it.</exception>
        /// <exception cref="InvalidOperationException">The module imports a memory, a table or a global that changes, and another module has it too.</exception>
        public void Restore(byte[] state)
        {
            Swap(Read(state));
        }

        // What a state says, or what the instance had before it. The two change places in Swap, which cannot fail.
        internal sealed class State
        {
            public int Given;
            public long[] Globals,
                High;
            public int[][] Tables,
                Elements;
            public Memory[] Memories;
            public int[] DataLengths;
        }

        State Read(byte[] state)
        {
            Store.Idle();
            Here("restored");
#if !WASM_NO_JOIN
            Whole();
#endif
            // The last call may have left no fuel, such as an endless one, after which a game brings back a state.
            Store.Refuel();
            int[][] had = Elements;
            try
            {
#if !WASM_NO_GC
                Store.Tidy();
#endif
                var r = new Reader(state, 0, state.Length);
                if ((int)r.Fixed(4) != Magic || Tie(Module.Bytes, (ulong)r.Fixed(8)) != r.Fixed(8))
                    Fail.Malformed("the state is not one of this module");
                Extern[] tables = Items[1],
                    globals = Items[3],
                    memories = Items[2];
                var to = new State
                {
                    Given = (int)r.Fixed(4),
                    Globals = new long[globals.Length],
                    High = new long[globals.Length],
                    Tables = new int[tables.Length][],
                    Memories = new Memory[memories.Length],
                    DataLengths = new int[DataLengths.Length],
                };
                for (int i = 0; i < globals.Length; i++)
                {
                    var g = (Global)globals[i];
                    long x = r.Fixed(8),
                        now = Store.Globals[g.Address];
#if !WASM_NO_SIMD
                    long high = Store.GlobalsHigh[g.Address],
                        wide = g.Type == Type.V128 ? r.Fixed(8) : high;
                    to.High[i] = wide;
#else
                    const long high = 0,
                        wide = 0;
#endif
                    Alone(g);
                    if (Type.IsReference(g.Type))
                        x = g.Mutable ? Reference(g.Type, (int)x) : now;
                    // It never changes: code has it as a number. What the state knows about another one is wrong now, such as the place in the memory where the module has its data.
                    else if (!g.Mutable && (x != now || high != wide))
                        Fail.Malformed("a global that never changes has another value than when the state was saved");
                    to.Globals[i] = x;
                }
                // What it takes more than now.
                long more = 0;
                for (int i = 0; i < tables.Length; i++)
                {
                    var t = (Table)tables[i];
                    Alone(t);
                    long length = r.Fixed(4);
                    if (length > (state.Length - r.P) / 4 || length < t.Least)
                        Fail.Malformed("the state is damaged");
                    more += (length - t.Items.Length) * 4;
                    if (length > t.Max || !Store.Has(more))
                        Fail.Limit("table too large");
                    more = Counts(more, more - (length - t.Items.Length) * 4, i < Module.Imported[1]);
                    var items = new int[length];
                    for (int k = 0; k < items.Length; k++)
                        items[k] = Reference(t.Type, (int)r.Fixed(4));
                    to.Tables[i] = items;
                }
                for (int i = 0; i < DataLengths.Length; i++)
                    to.DataLengths[i] = r.Fixed(4) == 0 ? 0 : Module.Data[i].Length;
                // They can have objects, and a collection finds those of the instance only.
                Elements = (int[][])had.Clone();
                for (int i = 0; i < had.Length; i++)
                    if (r.Fixed(4) == 0)
                        Elements[i] = new int[0];
                    else if (had[i].Length == 0)
                        Elements[i] = Segment(Module.Elements[i]);
                to.Elements = Elements;
                for (int i = 0; i < memories.Length; i++)
                {
                    Alone(memories[i]);
                    long size = r.Fixed(8);
                    long before = more;
                    Memory memory = to.Memories[i] = ((Memory)memories[i]).Another(size, ref more);
                    more = Counts(more, before, i < Module.Imported[2]);
                    // A size that is no whole number of words has another word at its end.
                    size = size + 3 & ~3;
                    for (long at = 0; at < size; )
                    {
                        at += r.Fixed(4) << 2;
                        int others = (int)r.Fixed(4);
                        if (at > size || (uint)others > (ulong)(size - at) >> 2)
                            Fail.Malformed("the state is damaged");
                        memory.Copy(new ReadOnlySpan<byte>(state, r.Skip(others * 4), others * 4), at);
                        at += others * 4L;
                    }
                }
                return to;
            }
            catch (Exception e) when (!(e is WasmTrap || e is InvalidOperationException))
            {
                throw Store.Converted(e);
            }
            finally
            {
                Elements = had;
            }
        }

        // One that is imported can be there under two names, and gets smaller only once.
        static long Counts(long more, long before, bool isImported)
        {
            return isImported ? Ints.Max(more, before) : more;
        }

#if !WASM_NO_SAVED_START
        // As Continue, for a start that can also begin from the front. had: what Leave needs.
        internal static Instance FromState(byte[] state, Module module, Imports imports, Store store, out State had)
        {
            var one = new Instance(module, imports, store, false);
            try
            {
                // What Leave would bring back, a collection could take in between.
                for (int i = 0; i < module.Imported[3]; i++)
                    if (one.Items[3][i] is Global g && g.Mutable)
                        IsFree(g.Type, (int)store.Globals[g.Address]);
                for (int i = 0; i < module.Imported[1]; i++)
                    foreach (int item in one.Table(i).Items)
                        IsFree(one.Table(i).Type, item);
                one.Swap(had = one.Read(state));
                return one;
            }
            catch
            {
                one.Leave(null);
                throw;
            }
        }

        static void IsFree(ValType type, int reference)
        {
            if (reference != 0 && Type.IsReference(type) && type != Type.Func)
                Fail.State("the game gave the module an object before its state");
        }

        // For who holds it, such as a ScriptHost: another one took its place.
        internal bool IsGone;

        // The instance is of no use, and another one takes its place: that one gets what the game made, as it was, and the room. had: null before any function of it ran. Then nobody has a reference to one, and they go too.
        internal void Leave(State had)
        {
            IsGone = true;
            if (had != null)
                Swap(had, true);
            Extern[] functions = Items[0];
            for (int i = functions.Length - 1; i >= 0; i--)
                if (i >= Module.Imported[0] || mine[i] != 0)
                {
                    var f = (Function)functions[i];
                    Store.Count(-Store.Drop(f));
                    if (had == null)
                        Store.Forget(f);
                }
            for (int kind = 1; kind < 5; kind++)
            for (int i = Items[kind].Length - 1; i >= 0; i--)
            {
                Extern one = Items[kind][i];
                if (i < Module.Imported[kind])
                {
                    if (one.IsLent && one.Holder == this)
                    {
                        one.IsLent = false;
                        one.Holder = null;
                    }
                    continue;
                }
                if (one is Memory m)
                    m.Swap(new Memory(Store, 0L, 0L));
                else if (one is Table t)
                {
                    Store.Count(-t.Items.Length * 4L);
                    t.Items = new int[0];
                }
#if !WASM_NO_EXCEPTIONS
                else if (one is Tag)
                    Store.Count(-64);
#endif
                if (had == null)
                    Store.Forget(one);
            }
            // Its functions may still be called, and the store does not look after its segments any more.
            for (int i = 0; i < Elements.Length; i++)
            {
                Elements[i] = new int[0];
                Store.Count(-Module.Elements[i].Length * 4L);
            }
#if !WASM_NO_GC
            Store.Remove(this);
#endif
            Store.Count(-Lists(Module));
        }
#endif

        // One after the other from the first on, and back from the last one: a thing can be imported under two names.
        void Swap(State with, bool back = false)
        {
            Given = Ints.Max(Given, with.Given);
            for (int k = 0; k < Items[3].Length; k++)
            {
                int i = back ? Items[3].Length - 1 - k : k;
                ref long now = ref Store.Globals[Items[3][i].Address];
                long had = now;
                now = with.Globals[i];
                with.Globals[i] = had;
#if !WASM_NO_SIMD
                now = ref Store.GlobalsHigh[Items[3][i].Address];
                had = now;
                now = with.High[i];
                with.High[i] = had;
#endif
            }
            for (int k = 0; k < Items[1].Length; k++)
            {
                int i = back ? Items[1].Length - 1 - k : k;
                var t = (Table)Items[1][i];
                int[] now = t.Items;
                Store.Count((with.Tables[i].Length - now.Length) * 4L);
                t.Items = with.Tables[i];
                with.Tables[i] = now;
            }
            for (int k = 0; k < Items[2].Length; k++)
            {
                int i = back ? Items[2].Length - 1 - k : k;
                ((Memory)Items[2][i]).Swap(with.Memories[i]);
            }
            DataLengths = with.DataLengths;
            Elements = with.Elements;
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
            // The game gives the others out, and what one means tomorrow only the game knows.
            if (reference == 0)
                return 0;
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
            if (number == 0)
                return 0;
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

        // Without an array it only counts.
        sealed class Writer
        {
            public byte[] Bytes;
            long n;

            public void Begin()
            {
                // The longest array of C#.
                if (n > 0x7FFFFFC7)
                    Fail.State("the state is larger than an array of C# can be");
                Bytes = new byte[n];
                n = 0;
            }

            public void Int(int x)
            {
                byte[] b = Bytes;
                if (b != null)
                {
                    int at = (int)n;
                    b[at] = (byte)x;
                    b[at + 1] = (byte)(x >> 8);
                    b[at + 2] = (byte)(x >> 16);
                    b[at + 3] = (byte)(x >> 24);
                }
                n += 4;
            }

            public void Long(long x)
            {
                Int((int)x);
                Int((int)(x >> 32));
            }
        }
    }
}
#endif
