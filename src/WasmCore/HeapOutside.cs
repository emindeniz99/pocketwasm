#if !WASM_NO_GC || WASM_LOWERED_VALUES
using System;

namespace WasmCore
{
    // Objects of C# that modules have references to. Without garbage collection in the core they are there for modules of tools/lower, and only with a define, because Kotlin and most others do without.
    public sealed partial class Store
    {
        // Objects of C# that modules have references to, and exceptions. crowded: there were many of them, so the next chance for a collection counts.
        object[] outside = new object[0],
            spare = new object[0];
        int nextOutside;
        bool crowded;

        // The place from which on it counts as crowded, so that a collection comes before the list is full.
        int chance;

        // In spare stands what a collection found.
        void Swap()
        {
            object[] before = outside;
            outside = spare;
            spare = before;
            // C#'s collector may have what is only there.
            Array.Clear(spare, 0, spare.Length);
            int kept = 0;
            foreach (object x in outside)
                if (x != null)
                    kept++;
            // When more than half stays, the list grows instead.
            chance = kept * 2 > outside.Length ? int.MaxValue : outside.Length / 4 * 3;
#if WASM_NO_GC
            if (outside.Length < room)
                chance = int.MaxValue;
#endif
            nextOutside = 0;
            crowded = false;
        }

        int Outside(object x)
        {
            while (nextOutside < outside.Length && outside[nextOutside] != null)
                nextOutside++;
            if (nextOutside == outside.Length)
            {
                // The more objects a collection goes through, the more room.
                int size = Math.Max(1024, nextOutside * 2);
#if !WASM_NO_GC
                size = Math.Max(size, heap.Length >> 8);
#else
                size = Math.Max(size, room);
#endif
                Take((size - nextOutside) * 32L, "objects of C#");
                crowded = nextOutside > 0;
                chance = size / 4 * 3;
                Array.Resize(ref outside, size);
                spare = new object[size];
            }
            if (nextOutside >= chance)
            {
                crowded = true;
                chance = int.MaxValue;
            }
            outside[nextOutside] = x;
            return int.MinValue | nextOutside++ << 1;
        }

        /// <summary>A reference for modules to an object of C#: an externref for calls, globals and results. It is good until the next call into a module, and as long as a module has it. <see cref="Hold"/> keeps it longer.</summary>
        public long Reference(object x)
        {
            return x == null ? 0 : Outside(x);
        }

        /// <summary>The object of C# that a reference means, or null when it means something of a module.</summary>
        public object Object(long reference)
        {
            int r = (int)reference,
                i = (r & int.MaxValue) >> 1;
            object x = r < 0 && (r & 1) == 0 && i < outside.Length ? outside[i] : null;
#if !WASM_NO_GC && !WASM_NO_EXCEPTIONS
            if (x is Thrown)
                return null;
#endif
#if WASM_SWITCHING
            if (x is Suspended)
                return null;
#endif
            return x;
        }

#if WASM_NO_GC
        // Whether most of them stayed, and the collector of a module may help.
        bool stuck;

        // How many places the list should have, so that a collection of the module costs some 200 steps for each object that came since the last one.
        int room;

        // A number in a register, a variable or a table may be a reference. It keeps some too long, which does no harm. caller: the module that calls C#. What its own collector would find to be gone still stands in a table, so that one comes first.
        void Collect(int used, Instance caller = null)
        {
            crowded = stuck = false;
            if (caller?.Export("lower.collect") is Function f && f.Type.Params.Length == 0)
            {
                long before = Fuel;
                f.Call();
                room = (int)Math.Min((before - Fuel) / 200, 1 << 20);
            }
            long all = Numbers(Stack, used) + Numbers(Globals, globalCount);
#if !WASM_NO_PAUSE
            for (int i = 0; i < apartCount; i++)
                all += Numbers(apart[i].Registers, apart[i].Size);
#endif
#if !WASM_NO_STACKS
            // The registers of an open one are among those above.
            for (int i = 0; i < stackCount; i++)
                if (!stacks[i].IsOpen)
                    all += Numbers(stacks[i].Registers, stacks[i].Size);
#endif
            for (int i = 0; i < tableCount; i++)
            {
                all += tables[i].Length;
                foreach (int one in tables[i].Items)
                    Mark(one);
            }
            Swap();
            stuck = caller == null && chance == int.MaxValue;
            Spend(all);
        }

        int Numbers(long[] from, int n)
        {
            for (int i = 0; i < n; i++)
                Mark((int)from[i]);
            return n;
        }

        void Mark(int r)
        {
            int i = (r & int.MaxValue) >> 1;
            if (r < 0 && (r & 1) == 0 && i < outside.Length)
                spare[i] = outside[i];
        }
#endif
    }
}
#endif
