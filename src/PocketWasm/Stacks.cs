#if !WASM_NO_STACKS
using System;
using System.Runtime.CompilerServices;

namespace PocketWasm
{
    /// <summary>
    /// Lets a module keep many calls of its own functions that stand still in the middle, and go on with them in any order: what a scheduler for tasks needs that comes as a plugin.
    /// <para>It gives six functions of the module "stacks-1". A converter can make the instructions of the stack switching proposal of them: docs/stacks.md.
    /// <c>new(f, argument) : stack</c> makes a call of the function at place f of the caller's first table, which takes one i32 and gives nothing. Nothing of it runs yet.
    /// <c>resume(stack) : ended</c> runs it until it suspends itself (0), comes to its end (1) or waits for a result of the game (2, see <see cref="Call.Later"/>). <c>suspend()</c> goes back to whoever resumed this one. <c>end(stack)</c> gives one up that is not running. <c>own(stack, owner)</c> lets it end when nobody can reach the object owner any more. <c>wait()</c> gives the turn back to the game until there is a result that a stack waits for, or another call went on with a stack.</para>
    /// <para>All stacks share the steps of the call that resumes them, and count against the same <see cref="Limits"/>. A trap or an exception that leaves the call ends those that were running. The others stay for later calls, until <see cref="Stop"/>.</para>
    /// </summary>
    public sealed class Stacks
    {
        internal sealed class One : Continuation
        {
            public Stacks Group;
            public int Number;

            // What begins. Null when it did.
            public Function First;
            public int Argument;

#if !WASM_NO_PAUSE

            // The result of the game that it waits for. Stacks.Set changes it.
            public Pending Waits;

            // Its neighbours among those that wait.
            public One Before,
                Behind;
#endif

            // Whether somebody resumed it. Then its registers and functions are those of the store.
            public bool IsOpen;

#if !WASM_NO_GC
            // The object that it lives as long as, or 0.
            public int Owner;
#endif
#if !WASM_NO_LOWERED && !WASM_NO_PIECES

            // Or an object of a module that tools/lower translated: the memory with its heap, or null, and the reference there.
            public Memory Heap;
            public int Held;
#endif

            // Its place in the list of the store.
            public int Place;
        }

        // Files of later years ask for these names, so another meaning gets another number.
        const string Name = "stacks-1";

        // What a stack counts beside its registers.
        const int Bytes = 300;

        // Two functions, "resume" and "suspend", whose code is made below.
        static readonly byte[] File =
        {
            0,
            0x61,
            0x73,
            0x6D,
            1,
            0,
            0,
            0,
            1,
            9,
            2,
            0x60,
            1,
            0x7F,
            1,
            0x7F,
            0x60,
            0,
            0,
            3,
            3,
            2,
            0,
            1,
            7,
            20,
            2,
            6,
            0x72,
            0x65,
            0x73,
            0x75,
            0x6D,
            0x65,
            0,
            0,
            7,
            0x73,
            0x75,
            0x73,
            0x70,
            0x65,
            0x6E,
            0x64,
            0,
            1,
            10,
            9,
            2,
            3,
            0,
            0,
            0x0B,
            3,
            0,
            0,
            0x0B,
        };

        readonly Store store;
        internal readonly Function Resume,
            Suspend;

        // By their number less 1. Null where none is; no place below next is free.
        One[] all = new One[4];
        int next;
#if !WASM_NO_PAUSE

        // How often one of them went on. A call that waits looks again after another call did that, which may have brought what it waits for.
        internal int Turns;

        // Those that wait for the game, the last one first, and how many. Whoever looks through them pays for each: a module can make as many as it wants, and many more that do not wait.
        One waiting;
        internal int Waiting;
#endif

        /// <summary>One object for each module that uses stacks, or for several that give them to each other.</summary>
        public Stacks(Store store)
        {
            Fail.IfNull(store, nameof(store));
            this.store = store;
            var module = new Module(File);
#if !WASM_NO_TRACES
            module.Name = Name;
#endif
            var home = new Instance(module, null, store) { Group = this };
            Resume = (Function)home.Export("resume");
            Suspend = (Function)home.Export("suspend");
            // The stack begins behind the variable with its number, and comes back to 1. Who suspends goes on with the cell 4, an exception with 6, who waits for the game with 9.
            Resume.Set(
                3,
                Op.StackResume,
                Op.Rare | Op.StackEnd << 8,
                0,
                Op.Return,
                Op.Const,
                Op.Return,
                Op.Rare | Op.StackEnd << 8,
                0,
                Op.ThrowRef | 1 << 20,
                Op.Const | 2L << 32,
                Op.Return
            );
            Suspend.Set(1, Op.StackSuspend, Op.Return);
#if !WASM_NO_EXCEPTIONS
            Resume.Regions = new[]
            {
                new Region
                {
                    To = 1,
                    Pc = 6,
                    At = 1,
                    Reference = true,
                },
            };
#endif
        }

        /// <summary>Gives a module the six functions.</summary>
        public Imports AddTo(Imports imports)
        {
            return imports
                .Add(Name, "new", "ii:i", New)
                .Add(Name, "resume", Resume)
                .Add(Name, "suspend", Suspend)
                .Add(Name, "end", "i:", End)
                .Add(Name, "own", "ie:", Own)
                .Add(Name, "wait", ":", Wait);
        }

        internal One Find(int number)
        {
            One one = Look(number);
            if (one == null)
                Fail.Trap("no such stack");
            return one;
        }

        internal One Look(int number)
        {
            uint i = (uint)number - 1;
            return i < (uint)all.Length ? all[i] : null;
        }

        long Own(Call c)
        {
            One one = Find(c.Int(0));
#if !WASM_NO_LOWERED && !WASM_NO_PIECES
            one.Held = c.PlaceOf(1);
            one.Heap = (one.Held & 7) == 7 ? c.Memory : null;
#endif
#if !WASM_NO_GC
            // Null and whole numbers live for ever.
            int owner = c.Int(1);
#if !WASM_NO_LOWERED && !WASM_NO_PIECES
            if (one.Heap != null)
                owner = 0;
#endif
            one.Owner = (owner & 1) == 0 ? owner : 0;
#endif
            return 0;
        }

        long End(Call c)
        {
            One one = Find(c.Int(0));
            if (one.IsOpen)
                Fail.Trap("the stack runs");
            c.Spend(20);
            Remove(one);
            return 0;
        }

        long Wait(Call c)
        {
#if !WASM_NO_PAUSE
            c.Spend(Waiting);
            int came = Came();
            if (came == 0)
                Fail.Trap("no stack waits for the game");
            if (came == 1)
            {
                Pending wait = c.Later();
                wait.Group = this;
                wait.Turns = Turns;
            }
#else
            Fail.Trap("no stack waits for the game");
#endif
            return 0;
        }
#if !WASM_NO_PAUSE

        // 0: no stack waits for the game, 1: some wait, 2: there is a result for one of them.
        internal int Came()
        {
            for (One one = waiting; one != null; one = one.Behind)
                if (one.Waits.IsHere(store))
                    return 2;
            return waiting == null ? 0 : 1;
        }

        // From now on it waits for this, or for nothing. One in "wait" waits for the others and not for the game.
        internal void Set(One one, Pending p)
        {
            if (one.Waits != null && one.Waits.Group == null)
            {
                Waiting--;
                if (one.Behind != null)
                    one.Behind.Before = one.Before;
                if (one.Before != null)
                    one.Before.Behind = one.Behind;
                else
                    waiting = one.Behind;
                one.Before = one.Behind = null;
            }
            one.Waits = p;
            if (p == null || p.Group != null)
                return;
            Waiting++;
            one.Behind = waiting;
            if (waiting != null)
                waiting.Before = one;
            waiting = one;
        }
#endif

        long New(Call c)
        {
            if (c.Caller == null || c.Caller.Items[1].Length == 0)
                Fail.Trap("only a module with a table can make a stack");
            var table = (Table)c.Caller.Items[1][0];
            if ((uint)c.Int(0) >= (uint)table.Items.Length)
                Fail.Trap("undefined element");
            // Null from a table of something else: there stand numbers that the module chose, and each could be that of a function that it never had.
            Function f = table[c.Int(0)];
            if (f == null)
                Fail.Trap("uninitialized element");
            return New(f, c.Int(1));
        }

        /// <summary>What <c>new</c> does, for C#: a stack of a function that takes an i32 and gives nothing. Gives its number.</summary>
        public int New(Function f, int argument)
        {
            Fail.IfNull(f, nameof(f));
            if (f.Store != store)
                Fail.Argument("the function belongs to another store");
            if (f.Type.Params.Length != 1 || f.Type.Params[0] != Type.I32 || f.Type.Results.Length != 0)
                Fail.Trap("indirect call type mismatch");
            if (f.Host != null)
                Fail.Trap("a function that is C# cannot be a stack");
            store.Spend(100);
#if !WASM_NO_GC
            store.CollectStacks(Bytes);
#endif
            int i = next;
            while (i < all.Length && all[i] != null)
                i++;
            store.Spend(i - next);
            store.Room(Bytes, "a stack");
            if (i == all.Length)
                Array.Resize(ref all, i * 2);
            var one = new One
            {
                First = f,
                Argument = argument,
                Group = this,
                Number = i + 1,
            };
            // Both lists have it, or none.
            store.Add(one);
            all[i] = one;
            store.Charge(Bytes);
            next = i + 1;
            return next;
        }

        internal void Remove(One one)
        {
            all[one.Number - 1] = null;
            next = Ints.Min(next, one.Number - 1);
            store.Remove(one);
#if !WASM_NO_PAUSE
            Set(one, null);
#endif
            store.Charge(-Bytes - one.Bytes);
            // It may stand in the middle of the stack of another object of this class.
            if (!one.IsOpen)
                store.Lost(one.Frames, 0, one.Calls, one.Registers, 0);
        }

        /// <summary>Gives up all stacks but those that a call runs.</summary>
        public void Stop()
        {
            foreach (One one in all)
                if (one != null && !one.IsOpen)
                    Remove(one);
        }
    }

    // What stands still: registers and waiting functions, as frames of the store with their first register from the start on. The arrays may be longer.
    class Continuation
    {
        public long[] Registers,
            High;
        public int[] Frames;
        public int Size,
            Calls;

        // What counts for them.
        public long Bytes;
#if WASM_SWITCHING

        public object Clone()
        {
            return MemberwiseClone();
        }
#endif
    }

    static partial class Op
    {
        // Of the register code only.
        public const int StackResume = 0xE5,
            StackSuspend = 0xE6,
            StackEnd = 0x13F;
    }

    partial class Instance
    {
        // Of the one that has the functions "resume" and "suspend".
        internal Stacks Group;
    }

    partial class Function
    {
        internal void Set(int frame, params long[] code)
        {
            Code = code;
            Frame = frame;
            Locals = Given = Type.Params.Length;
            Main = Home.Main;
            Cost = 1;
#if !WASM_NO_EXCEPTIONS
            Regions = new Region[0];
#endif
        }
    }

    partial class Store
    {
        // All of them: a saved state knows nothing of them, and a collection has to go through them.
        Stacks.One[] stacks = new Stacks.One[4];
        int stackCount;

        internal void Add(Stacks.One one)
        {
            if (stackCount == stacks.Length)
                Array.Resize(ref stacks, stackCount * 2);
            stacks[one.Place = stackCount++] = one;
        }

        internal void Remove(Stacks.One one)
        {
#if !WASM_NO_PAUSE
            one.Waits?.End();
#endif
            Stacks.One last = stacks[--stackCount];
            stacks[last.Place = one.Place] = last;
            stacks[stackCount] = null;
        }

        // The stacks end whose "resume" waits among these functions, which are gone. at: the register that is the first in registers.
        internal void Lost(int[] calls, int from, int to, long[] registers, int at)
        {
            for (int i = from; stackCount > 0 && i < to; i += 3)
            {
                Stacks group = Functions[calls[i]].Home.Group;
                if (group == null || Functions[calls[i]] != group.Resume)
                    continue;
                // An error that came through a C# function in the middle was here before.
                Stacks.One one = group.Look((int)registers[calls[i + 2] - at]);
                if (one != null)
                    group.Remove(one);
            }
        }

        // The code of "resume" and "suspend". The function at depth goes on. False when it is out of fuel.
        [MethodImpl(MethodImplOptions.NoInlining)]
        bool Turn(int op, Function f, int pc, int fp, int bottom)
        {
            Stacks group = f.Home.Group;
            Stacks.One one;
            int d = depth;
            long[] had = Stack;
            At(f, pc);
            frames[d * 3] = f.Address;
            frames[d * 3 + 1] = pc;
            frames[d * 3 + 2] = fp;
            Spend(20);
            if (op == Op.StackResume)
            {
                one = group.Find((int)Stack[fp]);
                if (one.IsOpen)
                    Fail.Trap("the stack runs already");
#if !WASM_NO_PAUSE
                Pending p = one.Waits;
                if (p != null && p.Group != null)
                    Spend(p.Group.Waiting);
                if (p != null && !p.IsHere(this))
                {
                    frames[d * 3 + 1] = 9;
                    return true;
                }
                group.Set(one, null);
                group.Turns++;
#endif
                Function first = one.First;
                if (first == null)
                    GoOn(one, fp + 1);
                else
                {
                    Reach(d + 1);
                    depth++;
                    Stack[fp + 1] = one.Argument;
                    // What stood there may not keep anything.
                    clean = Ints.Min(clean, fp + 1);
                    one.First = null;
                }
                one.IsOpen = true;
#if !WASM_NO_PAUSE
                if (p != null)
                    Give(p, fp + 1);
#endif
                if (first == null && had == Stack)
                    return true;
                // As at Enter: Fuel has the place of what runs too much.
                Fuel -= pc;
                if (first == null)
                {
                    again = true;
                    return false;
                }
                if (!Begin(first, fp + 1))
                    return false;
                Fuel += pc;
                return true;
            }
            for (d--; d >= bottom && Functions[frames[d * 3]] != group.Resume; d--) { }
            if (d < bottom)
                Fail.Trap("nobody resumed this one");
            Stands(d, fp + f.Frame, 4);
            return true;
        }

        // The stack that the "resume" of the frame d runs stands still, with registers up to end. That one goes on at pc.
        Stacks.One Stands(int d, int end, int pc)
        {
            Spend(depth - d);
            int at = frames[d * 3 + 2];
            Stacks.One one = Functions[frames[d * 3]].Home.Group.Find((int)Stack[at]);
            Cut(one, d, at + 1, end);
            one.IsOpen = false;
            frames[d * 3 + 1] = pc;
            depth = d;
            return one;
        }
#if !WASM_NO_PAUSE

        // A function of C# that f called at pc said that its result comes later. The stack where that was stands still, and the others can go on. Nothing when it was in none.
        void Parked(Function f, int pc, int fp, int bottom)
        {
            int d = depth - 1;
            // "suspend" waits for nothing, so it is "resume".
            for (; d >= bottom; d--)
            {
                Function g = Functions[frames[d * 3]];
                if (g.Home.Group != null)
                    break;
            }
            if (d < bottom)
            {
                // Fuel has the place of f too much here, and may not come out below 0 without it: whoever goes on with an answer that is there would stop behind the call.
                Fuel -= pc;
                Spend(depth - d);
                Fuel += pc;
                return;
            }
#if !WASM_NO_TAIL_CALLS
            // Behind a tail call the function is over, and its caller gets the result.
            if (pc == 0)
            {
                f = Functions[frames[--depth * 3]];
                fp = frames[depth * 3 + 2];
            }
            else
#endif
                Stay(f, pc, fp);
            Pending p = running.Waits;
            running.Waits = null;
            p.At += running.At - frames[d * 3 + 2] - 1;
            Stacks.One one = Stands(d, With.TailCalls && depth == d ? fp + 1 : fp + f.Frame, 9);
            one.Group.Set(one, p);
        }
#endif

        // Copies what runs above the frame d, from the register at up to end.
        void Cut(Continuation c, int d, int at, int end)
        {
            c.Size = end - at;
            c.Calls = (depth - d) * 3;
            Spend(c.Size >> 3);
            if (c.Registers == null || c.Registers.Length < c.Size || c.Frames.Length < c.Calls)
            {
                long bytes = c.Size * 8L + c.Calls * 4L;
#if !WASM_NO_SIMD
                if (high != null)
                    bytes += c.Size * 8L;
#endif
                Room(bytes - c.Bytes, "a stack");
                Drops(bytes);
                var registers = new long[c.Size];
                c.Frames = new int[c.Calls];
                c.Registers = registers;
                c.High = null;
                Charge(bytes - c.Bytes);
                c.Bytes = bytes;
            }
            Array.Copy(Stack, at, c.Registers, 0, c.Size);
#if !WASM_NO_SIMD
            if (high != null)
                Array.Copy(high, at, c.High = c.High ?? new long[c.Registers.Length], 0, c.Size);
#endif
            Array.Copy(frames, d * 3 + 3, c.Frames, 0, c.Calls);
            for (int i = 2; i < c.Calls; i += 3)
                c.Frames[i] -= at;
        }

        // Puts it back above the frame at depth, from the register at on. The last of its functions is the one at depth then.
        void GoOn(Continuation c, int at)
        {
            // One that waits may have more registers than those up to the last one, and they show what others left there.
            int end = at + c.Size,
                most = end;
            for (int i = 0; i < c.Calls; i += 3)
                most = Ints.Max(most, at + c.Frames[i + 2] + Functions[c.Frames[i]].Frame);
            Reach(depth + c.Calls / 3);
            Need(most);
            Spend(most - at >> 3);
            Array.Copy(c.Registers, 0, Stack, at, c.Size);
            Array.Clear(Stack, end, most - end);
#if !WASM_NO_SIMD
            if (c.High != null)
                Array.Copy(c.High, 0, high, at, c.Size);
#endif
            Array.Copy(c.Frames, 0, frames, depth * 3 + 3, c.Calls);
            depth += c.Calls / 3;
            for (int i = depth * 3 + 2; i > depth * 3 + 2 - c.Calls; i -= 3)
                frames[i] += at;
            clean = most;
        }
#if !WASM_NO_GC

        // How many there may be before a new one makes a collection.
        int stackChance = 64;

        internal void CollectStacks(long bytes)
        {
            if (stackCount >= stackChance || stackCount > 0 && !Has(bytes))
                Collect();
        }

        bool Marked(int r)
        {
            if (r < 0)
                return (r & int.MaxValue) >> 1 < spare.Length && spare[(r & int.MaxValue) >> 1] != null;
            return r < heap.Length && (marks[r >> 6] & 1 << (r >> 1)) != 0;
        }

        // Goes through everything that can be reached. A stack with an owner is only reached when that is, and its registers may reach the owner of another. Gives how many are, and those stand in front.
        int MarkStacks(ref int n, ref long all)
        {
            int kept = 0;
            Follow(ref n, ref all);
            for (int before = -1; before != kept; )
            {
                before = kept;
                Spend(stackCount - kept);
                for (int i = kept; i < stackCount; i++)
                {
                    Stacks.One one = stacks[i];
                    if (one.Owner != 0 && !one.IsOpen && !Marked(one.Owner))
                        continue;
                    // What runs has its registers on the stack.
                    for (int k = one.IsOpen ? 0 : one.Size; k > 0; k--)
                        Mark((int)one.Registers[k - 1], ref n);
                    all += one.Size;
                    Keep(i, kept++);
                    Follow(ref n, ref all);
                }
            }
            return kept;
        }

        void EndStacks(int kept)
        {
            CutStacks(kept);
            stackChance = Ints.Max(64, Ints.Max(kept * 2, live >> 7));
        }
#endif
#if !WASM_NO_GC || !WASM_NO_LOWERED && !WASM_NO_PIECES

        // Those that a collection reaches stand in front, and the rest ends.
        void Keep(int i, int kept)
        {
            Stacks.One one = stacks[i];
            stacks[i] = stacks[kept];
            stacks[i].Place = i;
            stacks[one.Place = kept] = one;
        }

        void CutStacks(int kept)
        {
            while (stackCount > kept)
                stacks[stackCount - 1].Group.Remove(stacks[stackCount - 1]);
        }
#endif
    }
}
#endif
