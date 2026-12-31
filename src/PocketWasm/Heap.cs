#if !WASM_NO_GC
using System;
using System.Runtime.CompilerServices;

namespace PocketWasm
{
    /// <summary>Keeps an object of a module alive for C#, as long as this one lives. <see cref="Store.Hold"/> makes it.</summary>
    public sealed class Held
    {
        /// <summary>The reference, for calls, globals and tables.</summary>
        public readonly long Reference;

        internal Held(long reference)
        {
            Reference = reference;
        }
    }

    // The memory of all objects of a store. An object starts at an even place: the number of its type, then its fields, or the length of an array and its elements.
    // A reference: 0 is null, odd is a whole number of 31 bits, below 0 and even is an object of C#, any other is the place of an object.
    // A collection marks what can be reached. New objects then go into the gaps between the marked ones, one behind the other, so there is no list of free places.
    public sealed partial class Store
    {
        int[] heap = new int[0];

        // A bit for each two places. starts: whether an object starts there; marks: the same while a collection finds out.
        int[] starts = new int[0],
            marks = new int[0];

        // The gap that is in use.
        int cursor = 2,
            end = 2;

        // What the objects took at the last collection. The ones that a collection still has to go through.
        int live;
        int[] open = new int[64];

        // Objects of C# that modules have references to, and exceptions. crowded: there were many of them, so the next chance for a collection counts.
        object[] outside = new object[0],
            spare = new object[0];
        int nextOutside;
        bool crowded;

        // The place from which on it counts as crowded, so that a collection comes before the list is full.
        int chance;

        WeakReference[] held = new WeakReference[0];
        int heldCount;

        // How many words the objects in constants took since the last collection. While they are made nothing may be collected, so they only let the heap grow. See Tidy.
        long quiet;

        // For the segments of elements in them.
        Instance[] instances = new Instance[4];
        int instanceCount;

        internal void Add(Instance one)
        {
            if (instanceCount == instances.Length)
                Array.Resize(ref instances, instanceCount * 2);
            instances[instanceCount++] = one;
        }

#if !WASM_NO_JOIN || !WASM_NO_SNAPSHOTS && !WASM_NO_SAVED_START
        // A collection does not go through its segments any more.
        internal void Remove(Instance one)
        {
            for (int i = 0; i < instanceCount; i++)
                if (instances[i] == one)
                {
                    instances[i] = instances[--instanceCount];
                    instances[instanceCount] = null;
                    break;
                }
        }
#endif

        // ---- making objects

        // The place of a new object of so many words. used: registers above it hold nothing that counts; -1 when references stand anywhere else, so that nothing may be collected.
        int Allocate(int words, int used)
        {
            words = words + 1 & ~1;
            if (cursor + words > end)
                FindGap(words, used);
            int p = cursor;
            cursor += words;
            starts[p >> 6] |= 1 << (p >> 1);
            return p;
        }

        void FindGap(int words, int used)
        {
            for (int round = 0; ; round++)
            {
                while (end < heap.Length)
                {
                    int k = end >> 6;
                    if ((starts[k] & 1 << (end >> 1)) != 0)
                    {
                        cursor = end += Size(end);
                        continue;
                    }
                    int bits = starts[k] & -1 << (end >> 1);
                    while (bits == 0 && ++k < starts.Length)
                        bits = starts[k];
                    end = bits == 0 ? heap.Length : k * 64 + Numerics.TrailingZeros((uint)bits) * 2;
                    if (end - cursor >= words)
                        return;
                }
                if (round == 0 && used >= 0 && heap.Length > 0)
                {
                    Collect(used);
                    // Half is free after a collection, so that the next one is far away; an eighth when the limit allows no more.
                    long more = (live + (long)words) * 2 - heap.Length;
                    if (more > 0)
                        Enlarge(Ints.Max(more, heap.Length >> 1), 0);
                    if (live + (long)words > heap.Length - (heap.Length >> 3))
                        Fail.Memory("objects");
                    cursor = end = 2;
                }
                else
                {
                    int before = Ints.Max(heap.Length, 2);
                    if (!Enlarge(Ints.Max(heap.Length, words + 2), words + 2))
                        Fail.Memory("objects");
                    cursor = end = before;
                }
            }
        }

        // Makes room for so many words more, or less when the limit does not allow it, but at least least.
        bool Enlarge(long more, int least)
        {
            // 4 bytes for each word, and an eighth of a byte for the two bits.
            more = Ints.Min(
                Ints.Max(more + 63 & ~63, (1 << 14) - heap.Length),
                Ints.Min((limits.Bytes - taken) * 8 / 33 & ~63, (1 << 28) - heap.Length)
            );
            if (more <= 0 || more < least)
                return false;
            long size = heap.Length + more;
            Spend(size >> 4);
            int[] all = heap,
                first = starts;
            Array.Resize(ref all, (int)size);
            Array.Resize(ref first, (int)size >> 6);
            marks = new int[(int)size >> 6];
            heap = all;
            starts = first;
            Charge(more * 33 / 8);
            return true;
        }

        // What the object at p takes, in words.
        int Size(int p)
        {
            FuncType t = List.All[heap[p]];
            int words = (t.Form == Type.Struct ? t.Words : ArrayWords(heap[p + 1], t.Log)) + 1 & ~1;
            // Only a module that nobody checked can write over the start of an object. The search for a gap has to come to an end then too.
            if (words <= 0 || words > heap.Length - p)
                Fail.Trap("a damaged object");
            return words;
        }

        static int ArrayWords(int length, int log)
        {
            return 2 + (int)(((long)(uint)length << log) + 3 >> 2);
        }

        // A structure whose fields stand in the registers from at on; at: -1 for zeros.
        int NewStructure(FuncType t, int at, int used)
        {
            int p = Allocate(t.Words, used);
            int[] h = heap;
            h[p] = t.Id;
            if (at < 0)
            {
                Spend(t.Words >> 3);
                Array.Clear(h, p + 1, t.Words - 1);
                return p;
            }
            for (int i = 0; i < t.Places.Length; i++)
            {
                int place = p + t.Places[i],
                    size = Type.Size(t.Params[i]);
                long x = Stack[at + i];
                h[place] = (int)x;
                if (size > 2)
                    h[place + 1] = (int)(x >> 32);
#if !WASM_NO_SIMD
                if (size == 4)
                {
                    x = High()[at + i];
                    h[place + 2] = (int)x;
                    h[place + 3] = (int)(x >> 32);
                }
#endif
            }
            return p;
        }

        // An array whose elements hold anything.
        int NewArray(FuncType t, int length, int used)
        {
            long bytes = (long)(uint)length << t.Log;
            if (bytes > 1 << 30)
                Fail.Limit("too much memory: an array");
            Spend(bytes >> 4);
            int p = Allocate(ArrayWords(length, t.Log), used);
            heap[p] = t.Id;
            heap[p + 1] = length;
            return p;
        }

        // ---- elements

        static long Element(int[] h, int p, int i, int log)
        {
            p += 2;
            switch (log)
            {
                case 0:
                    return (byte)(h[p + (i >> 2)] >> (i << 3));
                case 1:
                    return (ushort)(h[p + (i >> 1)] >> (i << 4));
                case 2:
                    return h[p + i];
                default:
                    p += i << log - 2;
                    return (uint)h[p] | (long)h[p + 1] << 32;
            }
        }

        static void SetElement(int[] h, int p, int i, int log, long x)
        {
            p += 2;
            switch (log)
            {
                case 0:
                    {
                        int k = i << 3 & 31;
                        p += i >> 2;
                        h[p] = h[p] & ~(0xFF << k) | ((int)x & 0xFF) << k;
                    }
                    break;
                case 1:
                    {
                        int k = i << 4 & 31;
                        p += i >> 1;
                        h[p] = h[p] & ~(0xFFFF << k) | ((int)x & 0xFFFF) << k;
                    }
                    break;
                case 2:
                    h[p + i] = (int)x;
                    break;
                default:
                    p += i << log - 2;
                    h[p] = (int)x;
                    h[p + 1] = (int)(x >> 32);
                    break;
            }
        }

        void Fill(int p, int from, int count, int log, int register)
        {
            long x = Stack[register];
            int[] h = heap;
            if (log < 2)
            {
                // Whole words in the middle.
                int each = 4 >> log;
                for (; count > 0 && (from & each - 1) != 0; count--)
                    SetElement(h, p, from++, log, x);
                int word = log == 0 ? ((int)x & 0xFF) * 0x01010101 : ((int)x & 0xFFFF) * 0x00010001;
                for (; count >= each; count -= each, from += each)
                    h[p + 2 + (from >> 2 - log)] = word;
            }
            for (int i = 0; i < count; i++)
                SetElement(h, p, from + i, log, x);
#if !WASM_NO_SIMD
            if (log == 4)
                for (int i = 0; i < count; i++)
                    SetElement(h, p, (from + i) * 2 + 1, 3, High()[register]);
#endif
        }

        static void Inside(long from, long count, int[] h, int p)
        {
            if (p == 0)
                Fail.Trap("null array reference");
            if (from + count > (uint)h[p + 1])
                Fail.Trap("out of bounds array access");
        }

        // Copies elements from a segment of the instance.
        void FromSegment(int op, int p, int log, uint to, uint from, uint count, int segment, Instance home)
        {
            if (op == Op.ArrayNewData || op == Op.ArrayInitData)
                Buffer.BlockCopy(
                    home.Module.Bytes,
                    home.Module.Data[segment].Start + (int)from,
                    heap,
                    (p + 2) * 4 + ((int)to << log),
                    (int)count << log
                );
            else
                Array.Copy(home.Elements[segment], (int)from, heap, p + 2 + (int)to, (int)count);
        }

        void InSegment(int op, int log, uint from, uint count, int segment, Instance home)
        {
            if (op == Op.ArrayNewData || op == Op.ArrayInitData)
                Within(from, (long)count << log, home.DataLengths[segment], "out of bounds memory access");
            else
                Within(from, count, home.Elements[segment].Length, "out of bounds table access");
        }

        // ---- types

        [MethodImpl(MethodImplOptions.NoInlining)]
        bool Is(int r, int want)
        {
            if (r == 0)
                return (want & Type.NotNull) == 0;
            int form = want & 0xFF;
            if (want > 0x1FF)
            {
                if (form != Type.Func && (r < 0 || (r & 1) != 0))
                    return false;
                int id = form == Type.Func ? Functions[r].TypeId : heap[r];
                return id == (want >> 9) - 1 || TypeList.Is(List.All[id], List.All[(want >> 9) - 1]);
            }
            if (form == Type.Struct || form == Type.Array)
                return r > 0 && (r & 1) == 0 && List.All[heap[r]].Form == form;
            if (form == Type.I31)
                return (r & 1) != 0;
            return form == Type.Eq ? r > 0 || (r & 1) != 0 : form <= Type.Func;
        }

        // ---- operations; the most common ones stand in Interpreter.cs. Few arguments and no inlining here: whatever takes one more register in the main loop costs each instruction of each module.

        // Runs an operation and says whether more belongs to it.
        [MethodImpl(MethodImplOptions.NoInlining)]
        bool Objects(ref Ins i, ref Ins more, int fp, Function f)
        {
            int used = fp + f.Frame;
            Instance home = f.Home;
            long[] s = Stack;
            int[] h = heap;
            switch (i.Op)
            {
                case Op.FieldGet + 5:
                    {
                        int p = NotNull(s[fp + i.A]) + i.B;
                        s[fp + i.D] = (uint)h[p] | (long)h[p + 1] << 32;
                    }
                    break;
                case Op.FieldGet:
                    s[fp + i.D] = (sbyte)h[NotNull(s[fp + i.A]) + i.B];
                    break;
                case Op.FieldGet + 1:
                    s[fp + i.D] = (byte)h[NotNull(s[fp + i.A]) + i.B];
                    break;
                case Op.FieldGet + 2:
                    s[fp + i.D] = (short)h[NotNull(s[fp + i.A]) + i.B];
                    break;
                case Op.FieldGet + 3:
                    s[fp + i.D] = (ushort)h[NotNull(s[fp + i.A]) + i.B];
                    break;
                case Op.FieldSet + 1:
                    {
                        int p = NotNull(s[fp + i.A]) + i.D;
                        long x = s[fp + i.B];
                        h[p] = (int)x;
                        h[p + 1] = (int)(x >> 32);
                    }
                    break;
#if !WASM_NO_SIMD
                case Op.FieldGet + 6:
                    {
                        int p = NotNull(s[fp + i.A]) + i.B;
                        s[fp + i.D] = (uint)h[p] | (long)h[p + 1] << 32;
                        High()[fp + i.D] = (uint)h[p + 2] | (long)h[p + 3] << 32;
                    }
                    break;
                case Op.FieldSet + 2:
                    {
                        int p = NotNull(s[fp + i.A]) + i.D;
                        long x = s[fp + i.B],
                            y = High()[fp + i.B];
                        h[p] = (int)x;
                        h[p + 1] = (int)(x >> 32);
                        h[p + 2] = (int)y;
                        h[p + 3] = (int)(y >> 32);
                    }
                    break;
                case Op.ElementGet + 6:
                    {
                        int p = Array_(s[fp + i.A], s[fp + i.B], h),
                            k = (int)s[fp + i.B] * 2;
                        s[fp + i.D] = Element(h, p, k, 3);
                        High()[fp + i.D] = Element(h, p, k + 1, 3);
                    }
                    break;
                case Op.ElementSet + 4:
                    {
                        int p = Array_(s[fp + i.D], s[fp + i.A], h),
                            k = (int)s[fp + i.A] * 2;
                        SetElement(h, p, k, 3, s[fp + i.B]);
                        SetElement(h, p, k + 1, 3, High()[fp + i.B]);
                    }
                    break;
#endif
                case Op.ElementGet:
                    s[fp + i.D] = (sbyte)Element(h, Array_(s[fp + i.A], s[fp + i.B], h), (int)s[fp + i.B], 0);
                    break;
                case Op.ElementGet + 1:
                    s[fp + i.D] = Element(h, Array_(s[fp + i.A], s[fp + i.B], h), (int)s[fp + i.B], 0);
                    break;
                case Op.ElementGet + 2:
                    s[fp + i.D] = (short)Element(h, Array_(s[fp + i.A], s[fp + i.B], h), (int)s[fp + i.B], 1);
                    break;
                case Op.ElementGet + 5:
                    s[fp + i.D] = Element(h, Array_(s[fp + i.A], s[fp + i.B], h), (int)s[fp + i.B], 3);
                    break;
                case Op.ElementSet:
                case Op.ElementSet + 1:
                case Op.ElementSet + 2:
                case Op.ElementSet + 3:
                    SetElement(
                        h,
                        Array_(s[fp + i.D], s[fp + i.A], h),
                        (int)s[fp + i.A],
                        i.Op - Op.ElementSet,
                        s[fp + i.B]
                    );
                    break;
                case Op.ArrayLen:
                    {
                        int p = (int)s[fp + i.A];
                        if (p == 0)
                            Fail.Trap("null array reference");
                        s[fp + i.D] = h[p + 1];
                    }
                    break;
#if WASM_PROPOSALS
                case Op.FuncNew:
                    s[fp + i.D] = f.Home.NewFunction(i.B, s[fp + i.A], s[fp + i.A + 1]);
                    break;
#endif
                case Op.RefI31:
                    s[fp + i.D] = (int)s[fp + i.A] << 1 | 1;
                    break;
                case Op.I31GetS:
                case Op.I31GetU:
                    {
                        int x = (int)s[fp + i.A];
                        if (x == 0)
                            Fail.Trap("null i31 reference");
                        s[fp + i.D] = i.Op == Op.I31GetS ? x >> 1 : (int)((uint)x >> 1);
                    }
                    break;
                case Op.StructNew:
                    s[fp + i.D] = NewStructure(List.All[i.B], fp + i.A, used);
                    break;
                case Op.StructNewDefault:
                    s[fp + i.D] = NewStructure(List.All[i.B], -1, used);
                    break;
                case Op.ArrayNew:
                case Op.ArrayNewDefault:
                case Op.ArrayNewFixed:
                    s[fp + i.D] = NewArray(i.Op, List.All[i.B], fp + i.A, more.A, used);
                    break;
                case Op.ArrayNewData:
                case Op.ArrayNewElem:
                    {
                        FuncType t = List.All[i.B];
                        uint from = (uint)s[fp + i.A],
                            count = (uint)s[fp + i.A + 1];
                        InSegment(i.Op, t.Log, from, count, more.A, home);
                        int p = NewArray(t, (int)count, used);
                        FromSegment(i.Op, p, t.Log, 0, from, count, more.A, home);
                        s[fp + i.D] = p;
                    }
                    break;
                case Op.ArrayInitData:
                case Op.ArrayInitElem:
                    {
                        int at = fp + i.A,
                            p = (int)s[at],
                            log = List.All[i.D].Log;
                        uint to = (uint)s[at + 1],
                            from = (uint)s[at + 2],
                            count = (uint)s[at + 3];
                        Inside(to, count, h, p);
                        InSegment(i.Op, log, from, count, i.B, home);
                        Spend((long)count << log >> 4);
                        FromSegment(i.Op, p, log, to, from, count, i.B, home);
                    }
                    break;
                case Op.ArrayFill:
                    {
                        int at = fp + i.A,
                            p = (int)s[at];
                        uint from = (uint)s[at + 1],
                            count = (uint)s[at + 3];
                        Inside(from, count, h, p);
                        Spend(count >> 1);
                        Fill(p, (int)from, (int)count, List.All[i.D].Log, at + 2);
                    }
                    break;
                case Op.ArrayCopy:
                    {
                        int at = fp + i.A,
                            p = (int)s[at],
                            q = (int)s[at + 2],
                            log = List.All[i.D].Log;
                        uint to = (uint)s[at + 1],
                            from = (uint)s[at + 3],
                            count = (uint)s[at + 4];
                        Inside(to, count, h, p);
                        Inside(from, count, h, q);
                        Spend((long)count << log >> 4);
                        Buffer.BlockCopy(
                            h,
                            (q + 2) * 4 + ((int)from << log),
                            h,
                            (p + 2) * 4 + ((int)to << log),
                            (int)count << log
                        );
                    }
                    break;
#if WASM_SWITCHING
                case Op.ContNew:
                case Op.ContBind:
                    s[fp + i.D] = Make(ref i, fp, f);
                    break;
#endif
                default:
                    Fail.Invalid("an operation that is not known");
                    break;
            }
            return i.Op >= Op.ArrayNewFixed && i.Op <= Op.ArrayNewElem;
        }

        static int NotNull(long r)
        {
            if ((int)r == 0)
                Fail.Trap("null structure reference");
            return (int)r;
        }

        // An array that has an element i.
        static int Array_(long r, long i, int[] h)
        {
            int p = (int)r;
            if (p == 0)
                Fail.Trap("null array reference");
            if ((uint)i >= (uint)h[p + 1])
                Fail.Trap("out of bounds array access");
            return p;
        }

        // Its values stand in the registers from at on: one for all and the length, or the length alone, or count values.
        int NewArray(int op, FuncType t, int at, int count, int used)
        {
            int length = op == Op.ArrayNewFixed ? count : (int)Stack[op == Op.ArrayNew ? at + 1 : at],
                p = NewArray(t, length, used);
            if (op == Op.ArrayNew)
            {
                Spend((uint)length >> 1);
                Fill(p, 0, length, t.Log, at);
            }
            else if (op == Op.ArrayNewDefault)
                Array.Clear(heap, p + 2, ArrayWords(length, t.Log) - 2);
            else
                for (int k = 0; k < length; k++)
                    Fill(p, k, 1, t.Log, at + k);
            return p;
        }

        // An object in a constant. The values that it takes are k from n on. Nothing is collected meanwhile, because others may stand in v.
        internal long Constant(int op, FuncType t, long[] v, long[] high, int n, int k)
        {
            int at = top;
            Need(at + k);
            Array.Copy(v, n, Stack, at, k);
#if !WASM_NO_SIMD
            if (t.Wide)
                Array.Copy(high, n, High(), at, k);
#endif
            int p =
                op == Op.StructNew || op == Op.StructNewDefault
                    ? NewStructure(t, op == Op.StructNew ? at : -1, -1)
                    : NewArray(op, t, at, k, -1);
            quiet += Size(p);
            return p;
        }

        // ---- collecting

        void Mark(int r, ref int n)
        {
            if (r < 0)
            {
                int i = (r & int.MaxValue) >> 1;
                if ((r & 1) != 0 || i >= outside.Length || spare[i] != null)
                    return;
                spare[i] = outside[i];
#if !WASM_NO_EXCEPTIONS
                if (outside[i] is Thrown)
                    Open(r, ref n);
#endif
#if WASM_SWITCHING
                if (outside[i] is Suspended)
                    Open(r, ref n);
#endif
                return;
            }
            if ((r & 1) != 0 || r >= heap.Length)
                return;
            int bit = 1 << (r >> 1);
            if ((starts[r >> 6] & bit) == 0 || (marks[r >> 6] & bit) != 0)
                return;
            marks[r >> 6] |= bit;
            Open(r, ref n);
        }

        void Open(int r, ref int n)
        {
            if (n == open.Length)
            {
                Room(n * 4L, "objects");
                Array.Resize(ref open, n * 2);
                Charge(n * 4L);
            }
            open[n++] = r;
        }

        void Collect(int used)
        {
            int n = 0;
            long all = 0;
            Array.Clear(marks, 0, marks.Length);
            Array.Clear(spare, 0, spare.Length);
            for (int i = 0; i < used; i++)
                Mark((int)Stack[i], ref n);
#if !WASM_NO_PAUSE
            for (int i = 0; i < apartCount; i++)
            {
                Execution x = apart[i];
                all += x.Size;
                for (int k = 0; k < x.Size; k++)
                    Mark((int)x.Registers[k], ref n);
            }
            long[] results;
            for (int i = 0; (results = ResultsOf(i)) != null; i++)
                foreach (long one in results)
                    Mark((int)one, ref n);
#endif
            for (int i = 0; i < globalCount; i++)
                Mark((int)Globals[i], ref n);
            for (int i = 0; i < tableCount; i++)
                if (Type.Followed(tables[i].Type))
                {
                    all += tables[i].Length;
                    foreach (int one in tables[i].Items)
                        Mark(one, ref n);
                }
            for (int i = 0; i < instanceCount; i++)
            for (int k = 0; k < instances[i].Elements.Length; k++)
                if (Type.Followed(instances[i].Module.Elements[k].Type))
                {
                    all += instances[i].Elements[k].Length;
                    foreach (int one in instances[i].Elements[k])
                        Mark(one, ref n);
                }
            for (int i = heldCount - 1; i >= 0; i--)
            {
                if (held[i].Target is Held one)
                    Mark((int)one.Reference, ref n);
                else
                    held[i] = held[--heldCount];
            }
            live = 0;
#if !WASM_NO_STACKS
            int kept = MarkStacks(ref n, ref all);
#else
            Follow(ref n, ref all);
#endif
            // Until here nothing changed, so a module that ends at a limit in the middle does no harm.
            int[] old = starts;
            starts = marks;
            marks = old;
#if !WASM_NO_EXCEPTIONS
            for (int i = 0; i < outside.Length; i++)
                if (outside[i] is Thrown one && spare[i] == null)
                    Charge(-Size(one));
#if WASM_SWITCHING
                else if (outside[i] is Suspended c && spare[i] == null)
                    Charge(-c.Bytes);
#endif
#endif
            object[] before = outside;
            outside = spare;
            spare = before;
            // C#'s collector may have what is only there.
            Array.Clear(spare, 0, spare.Length);
            int full = 0;
            foreach (object x in outside)
                if (x != null)
                    full++;
            // When more than half stays, the list grows instead.
            chance = full * 2 > outside.Length ? int.MaxValue : outside.Length / 4 * 3;
            nextOutside = 0;
            quiet = 0;
            crowded = false;
            cursor = end = 2;
#if !WASM_NO_STACKS
            EndStacks(kept);
#endif
            Spend(used + globalCount + live + all);
        }

        // Marks what the open ones reach, until none is left.
        void Follow(ref int n, ref long all)
        {
            while (n > 0)
            {
                int p = open[--n];
#if !WASM_NO_EXCEPTIONS
                if (p < 0)
                {
#if WASM_SWITCHING
                    if (outside[(p & int.MaxValue) >> 1] is Suspended c)
                    {
                        for (int k = c.Size; k > 0; k--)
                            Mark((int)c.Registers[k - 1], ref n);
                        foreach (long one in c.Values)
                            Mark((int)one, ref n);
                        all += c.Bytes >> 3;
                        continue;
                    }
#endif
                    long[] values = ((Thrown)outside[(p & int.MaxValue) >> 1]).Values;
                    all += values.Length;
                    foreach (long one in values)
                        Mark((int)one, ref n);
                    continue;
                }
#endif
                FuncType t = List.All[heap[p]];
                live += Size(p);
                if (t.Form == Type.Struct)
                    foreach (int place in t.Followed)
                        Mark(heap[p + place], ref n);
                else if (Type.Followed(t.Params[0]))
                    for (int i = heap[p + 1]; i > 0; i--)
                        Mark(heap[p + 1 + i], ref n);
            }
        }

        int Outside(object x)
        {
            while (nextOutside < outside.Length && outside[nextOutside] != null)
                nextOutside++;
            if (nextOutside == outside.Length)
            {
                // The more objects a collection goes through, the more room.
                int size = Ints.Max(Ints.Max(1024, nextOutside * 2), heap.Length >> 8);
                long bytes = (size - nextOutside) * 32L;
                Room(bytes, "objects of C#");
                // Both or none: a collection goes through the two side by side.
                var other = new object[size];
                Array.Resize(ref outside, size);
                spare = other;
                Charge(bytes);
                crowded = nextOutside > 0;
                chance = size / 4 * 3;
            }
            if (nextOutside >= chance)
            {
                crowded = true;
                chance = int.MaxValue;
            }
            outside[nextOutside] = x;
            return int.MinValue | nextOutside++ << 1;
        }

        // ---- for C#

        /// <summary>A reference for modules to an object of C#: an externref for calls, globals and results. It is good until the next call into a module, and as long as a module has it. <see cref="Hold"/> keeps it longer.</summary>
        public long Reference(object x)
        {
            return x == null ? 0 : Outside(x);
        }

        /// <summary>The object of C# that a reference means, or null when it means something of a module.</summary>
        public object Object(long reference)
        {
            object x = Outsider(reference);
#if !WASM_NO_EXCEPTIONS
            if (x is Thrown)
                return null;
#endif
#if WASM_SWITCHING
            if (x is Suspended)
                return null;
#endif
#if !WASM_NO_LOWERED && !WASM_NO_PIECES
            if (x is Boxed)
                return null;
#endif
            return x;
        }

        object Outsider(long reference)
        {
            int r = (int)reference,
                i = (r & int.MaxValue) >> 1;
            return r < 0 && (r & 1) == 0 && i < outside.Length ? outside[i] : null;
        }

        /// <summary>Keeps what a reference means for as long as C# has the result.</summary>
        public Held Hold(long reference)
        {
            var x = new Held(reference);
            if (heldCount == held.Length)
            {
                // Those that C# forgot make room.
                int n = 0;
                for (int i = 0; i < heldCount; i++)
                    if (held[i].IsAlive)
                        held[n++] = held[i];
                heldCount = n;
                if (n * 2 >= held.Length)
                    Array.Resize(ref held, Ints.Max(16, held.Length * 2));
            }
            held[heldCount++] = new WeakReference(x);
            return x;
        }

        void Forget(Held x)
        {
            for (int i = heldCount - 1; i >= 0; i--)
                if (held[i].Target == x)
                {
                    held[i] = held[--heldCount];
                    return;
                }
        }

        /// <summary>Frees the objects that nobody can reach. It happens by itself when room is needed; a game can choose a better time, such as while it loads.</summary>
        public void Collect()
        {
            // Only a module that asks for it through C# pays. Between calls there may be no fuel left.
            long was = Fuel;
            if (nesting == 0)
                Fuel = MostFuel;
            try
            {
                Collect(top);
            }
            finally
            {
                if (nesting == 0)
                    Fuel = was;
            }
        }

        // Before constants make objects, again and again: a state that comes back, a module that is joined. A collection goes through the heap, so it has to be worth it.
        internal void Tidy()
        {
            if (quiet > heap.Length >> 2)
                Collect();
        }

        // Whether something stands behind this number.
        bool Known(int r)
        {
            return r == 0
                || r > 0 && ((r & 1) != 0 || r < heap.Length && (starts[r >> 6] & 1 << (r >> 1)) != 0)
                || r < 0
                    && (
                        (r & 1) != 0
                        || (r & int.MaxValue) >> 1 < outside.Length && outside[(r & int.MaxValue) >> 1] != null
                    );
        }
    }
}
#endif
