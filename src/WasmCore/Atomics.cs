#if WASM_ATOMICS
using System;
using System.Diagnostics;
using System.Runtime.CompilerServices;
#if !WASM_NO_FUNCTION_REFERENCES
using ValType = System.Int32;
#else
using ValType = System.Byte;
#endif

namespace WasmCore
{
    // The proposal "threads" for one agent: a store runs one thing at a time, so each operation is whole by itself and needs no lock. A shared memory is one that says so; the instances of a store share it as they share any.
    // What waits is a paused call (Pause.cs), and another call of the same store wakes it. Nothing here starts a thread: docs/atomics.md.

    static partial class Op
    {
        // Those after 0xFE from here on. Seven forms of each from the first load on: 32 and 64 bits whole, 32 with 8 and 16, 64 with 8, 16 and 32.
        public const int Atomic = 0x180,
            AtomicWait = Atomic + 1,
            AtomicFence = Atomic + 3,
            AtomicLoad = Atomic + 0x10,
            AtomicStore = AtomicLoad + 7,
            AtomicCompare = AtomicLoad + 56,
            AtomicEnd = AtomicLoad + 63;

        // The logarithm of the bytes that an operation takes in memory: a digit for each form.
        public static int AtomicAccess(int op)
        {
            return op < AtomicLoad
                ? op == AtomicWait + 1
                    ? 3
                    : 2
                : 0x2101032 >> (op - AtomicLoad) % 7 * 4 & 3;
        }
    }

    partial class Reader
    {
        int Atomic(Module m)
        {
            int op = U();
            if ((uint)op > 3 && (uint)(op - 0x10) >= Op.AtomicEnd - Op.AtomicLoad)
                Fail.Malformed("illegal opcode");
            op += Op.Atomic;
            if (op != Op.AtomicFence)
                Address(m);
            else if (Byte() != 0)
                Fail.Malformed("malformed atomic.fence: zero byte expected");
            return op;
        }
    }

#if !WASM_NO_VALIDATOR
    partial class Validator
    {
        void Atomic(int op)
        {
            if (op == Op.AtomicFence)
                return;
            // A bit for each form that has 64.
            bool wide = op < Op.AtomicLoad ? op == Op.AtomicWait + 1 : (0x72 >> (op - Op.AtomicLoad) % 7 & 1) != 0;
            ValType at = Address(),
                t = wide ? Type.I64 : Type.I32;
            if (Y != Op.AtomicAccess(op))
                Fail.Invalid("atomic alignment must be natural");
            if (op == Op.AtomicWait || op == Op.AtomicWait + 1)
                Pop(Type.I64);
            if (op >= Op.AtomicCompare)
                Pop(t);
            if (op < Op.AtomicLoad || op >= Op.AtomicStore)
                Pop(t);
            Pop(at);
            if (op < Op.AtomicStore || op >= Op.AtomicStore + 7)
                Push(op < Op.AtomicLoad ? Type.I32 : t);
        }
    }
#endif

    partial class Compiler
    {
        void Atomic(int op)
        {
            if (op == Op.AtomicFence)
                return;
#if WASM_NO_MEMORIES
            const int M = 0;
#endif
            if (op == Op.AtomicWait || op == Op.AtomicWait + 1)
            {
                // A call of a C# function, which can stop: the main loop has nothing more to do for it.
                Want(3);
                Flush(3);
#if !WASM_NO_MEMORIES
                NarrowAt(L + n - 3);
#endif
                Fixed(X, true);
                Fixed((long)M << 4 | (uint)(1 << Op.AtomicAccess(op)), true);
                Function wait = store.Waiter();
                CallTo(Op.Call, wait.Address, wait.Type, 0);
                return;
            }
            // The operands stand in a row, the result comes where the address was.
            Take(
                op < Op.AtomicLoad || op >= Op.AtomicStore
                    ? op >= Op.AtomicCompare
                        ? 3
                        : 2
                    : 1
            );
#if !WASM_NO_MEMORIES
            if (op >= Op.AtomicLoad)
                Reach(L + n, 1 << Op.AtomicAccess(op));
            else
                NarrowAt(L + n);
#endif
            Emit(op, L + n, X, M);
#if !WASM_NO_MEMORIES
            if (op >= Op.AtomicLoad)
                Reached();
#endif
            if (op < Op.AtomicStore || op >= Op.AtomicStore + 7)
                Push(L + n, 0);
        }

#if !WASM_NO_MEMORIES
        // An address of 64 bits becomes one of 32, in the same register.
        void NarrowAt(int register)
        {
            if (!Wide(2, M))
                return;
            Emit(Op.Narrow, register, register, X);
            X = 0;
        }
#endif
    }

    partial class Store
    {
        /// <summary>The time for <c>memory.atomic.wait</c>, in nanoseconds since any moment. Null: the clock of the device. A game that plays something again gives its own.</summary>
        public Func<long> Now;

        long Time()
        {
            return Now != null ? Now() : (long)(Stopwatch.GetTimestamp() * (1e9 / Stopwatch.Frequency));
        }

        /// <summary>A new memory as large as the first one that a module imports, or null when it imports none. A program for threads never brings its own: give it this one, under the names that <see cref="Module.ImportNames"/> has.</summary>
        public Memory MemoryFor(Module module)
        {
            foreach (Item one in module.Imports)
                if (one.Kind == ExternKind.Memory)
#if !WASM_NO_MEMORIES
                    return new Memory(this, one.Min, one.Max, one.Wide, one.PageLog) { Shared = one.Shared };
#else
                    return new Memory(this, one.Min, one.Max) { Shared = one.Shared };
#endif
            return null;
        }

        static void Whole(long at, int bytes)
        {
            if ((at & bytes - 1) != 0)
                Fail.Trap("unaligned atomic");
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
#if !WASM_NO_PIECES
        void Atomic(ref Ins i, int fp, Instance home, int[][] m)
#else
        void Atomic(ref Ins i, int fp, Instance home, int[] m)
#endif
        {
            long[] s = Stack;
            int r = fp + i.D,
                op = i.Op,
                bytes = 1 << Op.AtomicAccess(op);
            long e = (uint)s[r] + (long)(uint)i.A;
            if (op == Op.Atomic)
            {
                s[r] = Notify((Memory)home.Items[2][i.B], e, (uint)s[r + 1]);
                return;
            }
            Whole(e, bytes);
            // Without sign, as wide as the operation is in memory.
            long mask = bytes == 8 ? -1 : (1L << bytes * 8) - 1,
                was = Memory.Get(m, e, bytes) & mask,
                x = s[r + 1];
            switch ((op - Op.AtomicLoad) / 7)
            {
                case 0:
                    s[r] = was;
                    return;
                case 2:
                    x = was + x;
                    break;
                case 3:
                    x = was - x;
                    break;
                case 4:
                    x &= was;
                    break;
                case 5:
                    x |= was;
                    break;
                case 6:
                    x ^= was;
                    break;
                case 8:
                    if ((x & mask) != was)
                    {
                        s[r] = was;
                        return;
                    }
                    x = s[r + 2];
                    break;
            }
            Memory.Set(m, e, bytes, x);
            s[r] = was;
        }

        /// <summary>What <c>memory.atomic.notify</c> does, for C#: calls that wait at this place go on in their next <see cref="Execution.Run"/>, those that came first before the others. Says how many.</summary>
        public int Notify(Memory memory, int at, int count = -1)
        {
            return Notify(memory, (uint)at, (uint)count);
        }

        int Notify(Memory memory, long at, uint count)
        {
            Within(at, 4, memory.Size, "out of bounds memory access");
            Whole(at, 4);
            int woken = 0;
#if !WASM_NO_PAUSE
            for (; (uint)woken < count; woken++)
            {
                Pending first = null;
                for (Execution x = paused; x != null; x = x.Below)
                    first = Sooner(first, x.Waits, memory, at);
                if (nesting > 0)
                    Spend(apartCount);
                for (int i = 0; i < apartCount; i++)
                    first = Sooner(first, apart[i].Waits, memory, at);
#if !WASM_NO_STACKS
                if (nesting > 0)
                    Spend(stackCount);
                for (int i = 0; i < stackCount; i++)
                    first = Sooner(first, stacks[i].Waits, memory, at);
#endif
                if (first == null)
                    break;
                first.Results = new long[] { 0 };
            }
#endif
            return woken;
        }

#if !WASM_NO_PAUSE
        // Which of two began to wait first. first: null for none. p: only when it waits there.
        Pending Sooner(Pending first, Pending p, Memory memory, long at)
        {
            Look(p);
            bool sleeps = p != null && p.Memory == memory && p.Place == at && p.Results == null;
            return sleeps && (first == null || p.Turn < first.Turn) ? p : first;
        }

        long turns;

        // Gives a wait whose time is over its result.
        internal void Look(Pending p)
        {
            if (p != null && p.Memory != null && p.Results == null && p.Until < long.MaxValue && Time() >= p.Until)
                p.Results = new long[] { 2 };
        }
#endif

        Function waiter;

        // It belongs to the store: a joined module that goes away does not take it along.
        internal Function Waiter()
        {
            return waiter ?? (waiter = new Function(this, Intern(Letters.Parse("illii:i")), null, Wait));
        }

        // memory.atomic.wait32 and wait64. The address, what should stand there, how long, the offset, and in one number the memory and how many bytes.
        long Wait(Call c)
        {
            int kind = c.Int(4),
                bytes = kind & 15;
            var memory = (Memory)c.Caller.Items[2][kind >> 4];
            long e = (uint)c.Int(0) + (long)(uint)c.Int(3),
                expected = c.Long(1),
                time = c.Long(2);
            Within(e, bytes, memory.Size, "out of bounds memory access");
            Whole(e, bytes);
            if (!memory.Shared)
                Fail.Trap("expected shared memory");
            long there = Memory.Get(memory.Words, e, bytes);
            if (bytes == 4 ? (int)there != (int)expected : there != expected)
                return 1;
            if (time == 0)
                return 2;
#if !WASM_NO_PAUSE
            // Nothing else runs while this call does. So it can wait only when it can stop.
            if (CanStop)
            {
                Pending p = c.Wait();
                p.Memory = memory;
                p.Place = e;
                p.Turn = ++turns;
                long now = time < 0 ? 0 : Time();
                p.Until = time < 0 || time > long.MaxValue - now ? long.MaxValue : now + time;
                return 0;
            }
#endif
            Fail.Trap(
                "memory.atomic.wait in a call that cannot wait: begin it with Begin, and not inside of a C# function"
            );
            return 0;
        }
    }
}
#endif
