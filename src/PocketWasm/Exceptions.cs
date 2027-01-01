#if !WASM_NO_EXCEPTIONS
using System;

namespace PocketWasm
{
    // A catch clause: instructions From to To jump to Pc when they throw this kind, and its values go to the registers from At on.
    sealed class Region
    {
        // What one takes, with its place in a list.
        public const int Bytes = 80;
        public int From,
            To,
            Pc,
            At;

        // Null for all.
        public Tag Tag;

        // Whether a reference to the exception comes after the values.
        public bool Reference;
#if WASM_SWITCHING

        // Of a resume that stands at From: 1 for a suspend, 2 for a switch.
        public int Handler;
#endif
    }

    sealed class Thrown
    {
        public Tag Tag;
        public long[] Values;
#if !WASM_NO_SIMD
        public long[] High;
#endif

        // What a reference to it is, or 0 when there is none.
        public int Number;
#if !WASM_NO_TRACES
        // Its way so far, when it crosses C#.
        public Trace Way;
#endif
    }

    partial class Compiler
    {
        // The clauses of all blocks that are closed, so the inner ones come first.
        Region[] regions = new Region[4];
        int regionCount;

        // Those of the open blocks too, for the limit.
        int clauseCount;

        // Each clause becomes a few instructions before the block, which bring the values to its label.
        void Try()
        {
            int count = Y,
                after = P,
                over;
            store.Room((clauseCount += count) * (long)Region.Bytes);
            FuncType type = Block;
            Flush(n);
            over = Leap(Op.Br, 0, 0);
            var clauses = new Region[count];
            P = X;
            for (int i = 0; i < count; i++)
            {
                int kind = Byte();
                Tag tag = kind < 2 ? (Tag)home.Items[4][U()] : null;
                Label l = labels[ln - 1 - U()];
                clauses[i] = new Region
                {
                    Tag = tag,
                    Reference = (kind & 1) != 0,
                    Pc = cn,
                    At = L + n,
                };
                int k = (tag == null ? 0 : tag.Type.Params.Length) + (kind & 1),
                    was = n;
#if !WASM_NO_SIMD
                wide |= tag != null && tag.Type.Wide;
#endif
                Spend(k);
                for (; k > 0; k--)
                    Push(L + n, 0);
                Go(l);
                n = was;
            }
            P = after;
            Patch(ref over);
            Label block = Open(Op.TryTable, type);
            block.Start = cn;
            block.Regions = clauses;
            last = -1;
        }

        void Close(Label l)
        {
            foreach (Region one in l.Regions)
            {
                one.From = l.Start;
                one.To = cn;
                if (regionCount == regions.Length)
                    Array.Resize(ref regions, regionCount * 2);
                regions[regionCount++] = one;
            }
            last = -1;
            // A call behind the block would join the copy that is the last of it, and what it throws would be caught here.
            copyAt = -3;
        }
    }

    partial class Store
    {
#if WASM_NO_GC
        // Exceptions that a module has references to. The number of a reference starts high, so that few other numbers look like one.
        Thrown[] caught = new Thrown[64];
        int nextCaught;
        const int FirstReference = 0x5E000000;
#endif

        // A new exception whose values stand from register at on.
        Thrown Throw(Tag tag, int at)
        {
            int k = tag.Type.Params.Length;
            Drops(k * 8L);
#if !WASM_NO_GC
            if (crowded)
                Collect(at + k);
#endif
            var x = new Thrown { Tag = tag };
            x.Values = new long[k];
            Array.Copy(Stack, at, x.Values, 0, k);
#if !WASM_NO_SIMD
            if (high != null)
            {
                x.High = new long[k];
                Array.Copy(high, at, x.High, 0, k);
            }
#endif
            return x;
        }

        Thrown Again(int reference)
        {
            if (reference == 0)
                Fail.Trap("null exception reference");
#if !WASM_NO_GC
            return (Thrown)outside[(reference & int.MaxValue) >> 1];
#else
            return caught[reference - FirstReference];
#endif
        }

        // Looks for a clause that catches, from the frame at depth down to bottom, and makes its frame go on there.
        void Unwind(Thrown x, int bottom)
        {
#if !WASM_NO_TRACES
            int first = depth;
            where = 0;
#endif
            for (; ; depth--)
            {
                int frame = depth * 3;
                Region[] regions = Functions[frames[frame]].Regions;
                int at = frames[frame + 1] - 1;
                Spend(regions.Length + 1);
                foreach (Region one in regions)
                {
                    if (at < one.From || at >= one.To || one.Tag != null && one.Tag != x.Tag)
                        continue;
                    int to = frames[frame + 2] + one.At,
                        k = one.Tag == null ? 0 : x.Values.Length;
                    Array.Copy(x.Values, 0, Stack, to, k);
#if !WASM_NO_SIMD
                    if (x.High != null)
                        Array.Copy(x.High, 0, high, to, k);
#endif
                    frames[frame + 1] = one.Pc;
                    if (one.Reference)
                        Stack[to + k] = Reference(x, to + k);
#if !WASM_NO_TRACES
                    x.Way = null;
#endif
                    return;
                }
                if (depth == bottom)
                {
                    string message = "uncaught exception";
#if !WASM_NO_TRACES
                    Trace way = x.Way ?? new Trace();
                    x.Way = null;
                    way.Border();
                    for (int d = first; d >= bottom; d--)
                        way.Add(Functions[frames[d * 3]], frames[d * 3 + 1]);
#endif
                    at = frames[frame + 2];
#if !WASM_NO_GC
                    Held held = null;
                    foreach (int one in x.Tag.Type.Params)
                        if (Type.Followed(one))
                        {
                            held = Hold(Reference(x, at));
                            break;
                        }
#endif
                    // The frames are over from here on, so a function can run in their place.
                    Words(x, Functions[frames[frame]].Home, at, ref message);
                    var e = new WasmTrap(TrapKind.Exception, message);
#if !WASM_NO_TRACES
                    e.Way = way;
#endif
#if !WASM_NO_GC
                    e.Held = held;
                    e.Thrown = x;
#else
                    // A reference to another exception would have to be kept alive while C# has this one. Such an exception ends at the C# function.
                    if (Array.IndexOf(x.Tag.Type.Params, Type.Exn) < 0)
                        e.Thrown = x;
#endif
                    throw e;
                }
            }
        }

        // What the language says about its exception. src/PocketWasm.Guests has a body for it; without that no call of it is compiled. at: the first register that is free.
        partial void Words(Thrown x, Instance home, int at, ref string message);

        static long Size(Thrown x)
        {
            return 64 + x.Values.Length * 16L;
        }

#if !WASM_NO_GC
        // Among the objects of C#, see Heap.cs. The number may be of one that the last collection forgot.
        int Reference(Thrown x, int used)
        {
            int i = (x.Number & int.MaxValue) >> 1;
            if (x.Number != 0 && i < outside.Length && outside[i] == x)
                return x.Number;
            x.Number = Outside(x);
            if (Charge(Size(x)))
                return x.Number;
            // What was not counted may not stay there, also when the collection ends without fuel: the next one takes it off the count.
            bool counted = false;
            try
            {
                // Its own place is above used, and what it holds is kept with it there.
                Stack[used] = x.Number;
                Collect(used + 1);
                Charge(Size(x), "exceptions");
                counted = true;
            }
            finally
            {
                if (!counted)
                {
                    outside[(x.Number & int.MaxValue) >> 1] = null;
                    x.Number = 0;
                }
            }
            return x.Number;
        }
#else
        // used: registers above it hold nothing that counts.
        int Reference(Thrown x, int used)
        {
            if (x.Number != 0)
                return x.Number;
            while (nextCaught < caught.Length && caught[nextCaught] != null)
                nextCaught++;
            if (nextCaught == caught.Length || !Charge(Size(x)))
            {
                // Counted behind the collection, which can end the call: only what stands in the list is taken off the count again.
                Collect(x, used);
                nextCaught = 0;
                while (nextCaught < caught.Length && caught[nextCaught] != null)
                    nextCaught++;
                Charge(Size(x), "exceptions");
            }
            caught[nextCaught] = x;
            return x.Number = FirstReference + nextCaught++;
        }

        // Forgets the exceptions that no register, global, table or other exception refers to. A number that looks like a reference keeps one too long, which does no harm.
        void Collect(Thrown thrown, int used)
        {
            Thrown[] old = caught;
            var order = new int[old.Length];
            int found = 0;
            long all = globalCount + old.Length + thrown.Values.Length;
            caught = new Thrown[old.Length];
            // Also those of calls and stacks that stand still.
            long[] from;
            for (int i = 0; (from = RegistersOf(i, used, null, out int size)) != null; i++)
            {
                all += size + 1;
                Keep(old, order, ref found, from, size);
            }
            Keep(old, order, ref found, Globals, globalCount);
            Keep(old, order, ref found, thrown.Values, thrown.Values.Length);
            for (int i = 0; i < tableCount; i++)
            {
                if (tables[i].Type != Type.Exn)
                    continue;
                all += tables[i].Length;
                foreach (int one in tables[i].Items)
                    Keep(old, order, ref found, one);
            }
            for (int i = 0; i < found; i++)
            {
                long[] values = old[order[i]].Values;
                all += values.Length;
                Keep(old, order, ref found, values, values.Length);
            }
            foreach (Thrown one in old)
                if (one != null && one.Number >= 0 && caught[one.Number - FirstReference] == null)
                {
                    one.Number = 0;
                    Charge(-Size(one));
                }
            // Only here, where the list and the count are right again: without fuel the call ends.
            Spend(all);
            if (found * 2 > old.Length)
            {
                Room(old.Length * 64L, "exceptions");
                Array.Resize(ref caught, old.Length * 2);
                Charge(old.Length * 64L);
            }
        }

        void Keep(Thrown[] old, int[] order, ref int found, long[] from, int count)
        {
            for (int i = 0; i < count; i++)
                Keep(old, order, ref found, (int)from[i]);
        }

        void Keep(Thrown[] old, int[] order, ref int found, int reference)
        {
            int i = reference - FirstReference;
            if ((uint)i >= (uint)old.Length || old[i] == null || caught[i] != null)
                return;
            caught[i] = old[i];
            order[found++] = i;
        }
#endif
    }
}
#endif
#if !WASM_NO_LOWERED && !WASM_NO_PIECES || WASM_NO_GC && !WASM_NO_EXCEPTIONS

namespace PocketWasm
{
    partial class Store
    {
        // For the collectors: the arrays with registers of all calls and with the results that they did not take yet, one after the other, and how many of them are in use. Null after the last. Of the stacks that belong to objects of a heap none are.
        long[] RegistersOf(int i, int used, Memory heap, out int size)
        {
            size = used;
            if (i-- == 0)
                return Stack;
#if !WASM_NO_PAUSE
            if (i < apartCount)
            {
                size = apart[i].Size;
                return apart[i].Registers;
            }
            i -= apartCount;
#endif
#if !WASM_NO_STACKS
            if (i < stackCount)
            {
                long[] registers = RegistersOf(stacks[i], out size);
#if !WASM_NO_LOWERED && !WASM_NO_PIECES
                if (heap != null && stacks[i].Heap == heap)
                    size = 0;
#endif
                return registers;
            }
            i -= stackCount;
#endif
#if !WASM_NO_PAUSE
            long[] results = ResultsOf(i);
            size = results?.Length ?? 0;
            return results;
#else
            return null;
#endif
        }
#if !WASM_NO_STACKS

        long[] RegistersOf(Stacks.One one, out int size)
        {
            // The registers of an open one are among those of the store. One that did not begin has its argument.
            size =
                one.First != null ? 1
                : one.IsOpen ? 0
                : one.Size;
            return one.First != null ? new long[] { one.Argument } : one.Registers ?? new long[0];
        }
#endif
    }
}
#endif
