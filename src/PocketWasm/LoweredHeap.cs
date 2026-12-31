#if !WASM_NO_LOWERED && !WASM_NO_PIECES
using System;
using System.Runtime.CompilerServices;

namespace PocketWasm
{
    // It needs memory in pieces: a translated module has 32 MB between its own memory and its objects, which take no room there.
    // The collector for modules of tools/lower. It marks and sweeps a heap that stands in the memory of a module and does what the module's own code did at first: C# takes a tenth of the time, so a frame of a game does not stop for long.
    // tools/lower/src/runtime.wat says how the heap looks. Another module may call this with anything in its memory: a place that does not exist is a trap, and each step costs fuel.
    partial class Store
    {
        // From the place that a module names: lists of free cells, a word for each page, and what is in its types.
        const uint PagesAt = 1024,
            TypesAt = 0x144000;

        // The class of the cells for values of the game. The module frees them itself, for they have places in a table.
        const int ValueKind = 29;

        // Objects that are marked, and whose references are not yet.
        int[] toFollow = new int[64];
        int followed;

        // Whether one of them found no room, for the memory is full.
        bool missed;

        // The arrays with registers of all calls and with the results that they did not take yet, one after the other, and how many of them are in use. Null after the last. Of the stacks that belong to objects of a heap none are.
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
                if (heap != null && stacks[i].Heap == heap)
                    size = 0;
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

        // at: what the module names. heap: where its first page begins. used: how many registers are in use.
        internal void Clean(Instance home, uint at, uint heap, int used)
        {
            Memory memory = home.Main;
            int[][] m = memory.Words;
            try
            {
                int top = Word(m, at + 128);
                // So many pages has the largest memory. A number below 0 would give fuel back.
                if ((uint)top > 1 << 18)
                    throw new IndexOutOfRangeException();
                Extern[] globals = home.Items[3];
                Spend(top * 8L + globals.Length);
                for (int i = 0; i < top; i++)
                {
                    int kind = Word(m, at + PagesAt + 4 * (uint)i);
                    if (kind == 0 || kind == 65)
                        continue;
                    uint a = heap + ((uint)i << 14);
                    // A page that nobody wrote to has no marks. A heap of tools/lower has none of these.
                    if (m[a >> 16] is int[] q)
                        Array.Clear(q, (int)(a & 0xFFFF) >> 2, 64);
                }

                // What cannot go: what a register means, what the game holds, what went out, and what a variable of the module means.
                followed = 0;
                missed = false;
                long[] registers;
                for (int i = 0; (registers = RegistersOf(i, used, memory, out int size)) != null; i++)
                    MarkAll(m, at, heap, top, registers, size);
                MarkAt(m, Word(m, at + 164));
                MarkAt(m, Word(m, at + 176));
                // Its variables, tables and segments, and what the tool has on its way there: arguments of a tail call, what an exception carries. The module writes the first ones into a list too, for apps of before 2026-12-28.
                foreach (Extern one in globals)
                    if (IsPlace(m, at, heap, top, (int)Globals[one.Address]))
                        MarkAt(m, (int)Globals[one.Address]);
                FollowAll(m, at, heap, top);
#if !WASM_NO_STACKS
                // A stack with an owner is only reached when that is, and its registers may reach the owner of another.
                int kept = 0;
                for (int before = -1; before != kept; )
                {
                    before = kept;
                    Spend(stackCount - kept);
                    for (int i = kept; i < stackCount; i++)
                    {
                        Stacks.One one = stacks[i];
                        if (one.Heap == memory)
                        {
                            if (!one.IsOpen && !IsReached(m, at, heap, top, one.Held))
                                continue;
                            registers = RegistersOf(one, out int size);
                            MarkAll(m, at, heap, top, registers, size);
                            FollowAll(m, at, heap, top);
                        }
                        Keep(i, kept++);
                    }
                }
                CutStacks(kept);
#endif

                // The lists are whole behind Free, which no end of the fuel cuts off. So it pays for the cells after it.
                Spend(top * 32L);
                Spend(Free(m, at, heap, top));
            }
            catch (IndexOutOfRangeException)
            {
                Fail.Trap("no heap of tools/lower");
            }
        }

        static bool IsPlace(int[][] m, uint at, uint heap, int top, int x)
        {
            return (x & 7) == 7 && (uint)x - heap < (uint)top << 14 && IsObject(m, at, heap, (uint)x + 1);
        }

        void MarkAll(int[][] m, uint at, uint heap, int top, long[] registers, int size)
        {
            Spend(size >> 3);
            for (int k = 0; k < size; k++)
                if (IsPlace(m, at, heap, top, (int)registers[k]))
                    MarkAt(m, (int)registers[k]);
        }
#if !WASM_NO_STACKS

        // Whether an object has its mark. What is none in this heap may be one in the heap of another module, so it counts as reached.
        static bool IsReached(int[][] m, uint at, uint heap, int top, int x)
        {
            uint a = (uint)x + 1;
            return !IsPlace(m, at, heap, top, x)
                || (Word(m, (a & 0xFFFFC000) + ((a & 0x3FFF) >> 8 << 2)) >> (int)(a >> 3) & 1) != 0;
        }
#endif

        // Goes from everything that has a mark to what it refers to.
        void FollowAll(int[][] m, uint at, uint heap, int top)
        {
            Follow(m, at + TypesAt + 4);
            while (missed)
            {
                // Once more from all that have a mark, until every one had its turn.
                missed = false;
                Spend(top * 64L);
                for (int i = 0; i < top; i++)
                {
                    uint a = heap + ((uint)i << 14);
                    int kind = Word(m, at + PagesAt + 4 * (uint)i);
                    // The first page of a large object has marks, the others are full of it.
                    for (int k = kind == 0 || kind == 65 ? 2048 : 32; k < 2048; k++)
                        if ((Word(m, a + (uint)(k >> 5 << 2)) >> k & 1) != 0)
                        {
                            toFollow[followed++] = (int)a + 8 * k;
                            Follow(m, at + TypesAt + 4);
                        }
                }
            }
        }

        // One function for each word that is not in the inner loops: machine code of its own at each place would weigh a KB.
        [MethodImpl(MethodImplOptions.NoInlining)]
        static int Word(int[][] m, uint e)
        {
            return Memory.At(m, e);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Put(int[][] m, uint e, int x)
        {
            Memory.To(m, e) = x;
        }

        // The bytes of a cell.
        static int CellOf(int kind)
        {
            if (kind == ValueKind)
                return 16;
            return kind <= 8 ? kind * 8 : (kind - 1 & 3) + 5 << (kind - 1 >> 2) + 2;
        }

        // Whether an object may stand there. One without a type is one too: a paused call may be filling an array.
        static bool IsObject(int[][] m, uint at, uint heap, uint a)
        {
            int kind = Word(m, at + PagesAt + 4 * (a - heap >> 14)),
                inside = (int)(a & 0x3FFF) - 256;
            if (kind <= 0 || inside < 0)
                return false;
            if (kind >= 64)
                return inside == 0 && kind != 65;
            int size = CellOf(kind);
            return inside % size == 0 && inside + size <= 0x3F00;
        }

        // A reference, null, or a number of 31 bits.
        void MarkAt(int[][] m, int reference)
        {
            if ((reference & 1) == 0 || reference == -1)
                return;
            uint a = (uint)reference + 1;
            int k = (int)(a & 0xFFFF),
                bit = 1 << (k >> 3 & 31);
            int[] q = m[a >> 16];
            int byWord = k >> 14 << 12 | (k & 0x3FFF) >> 8;
            // Nobody wrote to a piece that is not there, so it has no object.
            if (q == null || (q[byWord] & bit) != 0)
                return;
            q[byWord] |= bit;
            if (followed == toFollow.Length)
            {
                missed |= !Has(followed * 4L);
                if (missed)
                    return;
                Array.Resize(ref toFollow, followed * 2);
                Charge(followed * 4L);
            }
            toFollow[followed++] = (int)a;
        }

        void Follow(int[][] m, uint types)
        {
            long steps = 0;
            while (followed > 0)
            {
                uint a = (uint)toFollow[--followed];
                uint list = (uint)Memory.At(m, types + 8 * (uint)Memory.At(m, a));
                steps++;
                if (list > 1)
                {
                    int n = Memory.At(m, list);
                    steps += n & int.MaxValue;
                    Spend(steps);
                    steps = 0;
                    for (; n > 0; n--)
                        MarkAt(m, Memory.At(m, a + (uint)Memory.At(m, list += 4)));
                }
                else if (list == 1)
                {
                    long n = (uint)Memory.At(m, a + 4),
                        from = a + 8L,
                        to = from + n * 4;
                    Spend(steps + n);
                    steps = 0;
                    while (from < to)
                    {
                        int[] q = m[from >> 16];
                        long end = Ints.Min(to, (from | 0xFFFF) + 1);
                        if (q != null)
                            for (int k = (int)(from & 0xFFFF) >> 2, last = k + (int)(end - from >> 2); k < last; k++)
                                MarkAt(m, q[k]);
                        from = end;
                    }
                }
            }
            Spend(steps);
        }

        // Makes the lists of free cells anew.
        // Gives how many cells it looked at.
        static long Free(int[][] m, uint at, uint heap, int top)
        {
            long cells = 0;
            for (uint k = 0; k < 29; k++)
                Put(m, at + 4 * k, 0);
            Put(m, at + 156, 0);
            int used = 0;
            for (int i = 0; i < top; i++)
            {
                uint place = at + PagesAt + 4 * (uint)i,
                    a = heap + ((uint)i << 14);
                int kind = Word(m, place),
                    pages = kind >= 64 ? Ints.Min(Ints.Max(kind >> 8, 1), top - i) : 1;
                if (kind == 0)
                    continue;
                bool live = kind == ValueKind;
                int[] q = m[a >> 16];
                if (kind != 65 && q != null)
                {
                    int first = (int)(a & 0xFFFF) >> 2;
                    for (int k = 0; k < 64 && !live; k++)
                        live = q[first + k] != 0;
                    uint list = at + 4 * (uint)(kind - 1);
                    // One page without an object stays for each size whose list is empty. A call in short slices took it a moment ago and has no cell yet: when the game collects after each slice, it would take one for ever.
                    if ((uint)kind < 64 && kind != ValueKind && (live || Word(m, list) == 0))
                    {
                        live = true;
                        int size = CellOf(kind) >> 2,
                            head = Word(m, list);
                        for (int k = 64; k + size <= 4096; k += size)
                            if ((q[first + (k >> 6)] >> (k >> 1 & 31) & 1) == 0)
                            {
                                q[first + k] = 0;
                                q[first + k + 1] = head;
                                head = (int)a + 4 * k;
                            }
                        Put(m, list, head);
                        cells += 4032 / size;
                    }
                }
                if (live)
                    used += pages;
                else
                    for (uint k = 0; k < (uint)pages; k++)
                        Put(m, place + 4 * k, 0);
                i += pages - 1;
            }
            Put(m, at + 132, 0);
            Put(m, at + 136, Ints.Max(used, 64));
            Put(m, at + 140, 0);
            return cells;
        }
    }
}
#endif
