#if !WASM_NO_PAUSE && !WASM_NO_STACKS
using System;

namespace WasmCore
{
    /// <summary>
    /// Lets a module keep many calls of its own functions that stand still in the middle, and go on with them in any order: what a scheduler for tasks needs that comes as a plugin.
    /// <para>It gives five functions of the module "stacks-1". A converter can make the instructions of the stack switching proposal of them: docs/stacks.md.
    /// <c>new(f, argument) : stack</c> makes a call of the function at place f of the caller's first table, which takes one i32 and gives nothing. Nothing of it runs yet.
    /// <c>resume(stack) : ended</c> runs it until it suspends itself (0) or comes to its end (1). <c>suspend()</c> goes back to whoever resumed this one. <c>end(stack)</c> gives one up that is not running. <c>own(stack, owner)</c> lets it end when nobody can reach the object owner any more.</para>
    /// <para>One object for one call at a time: make it with <see cref="Function.Begin"/> and go on with <see cref="Run"/> of this class. All stacks share the steps of that, and count against the same <see cref="Limits"/>. A trap ends those that were running. The others stay for later calls, until <see cref="Stop"/>.</para>
    /// </summary>
    public sealed class Stacks
    {
        internal sealed class One
        {
            public Execution Run;
            public Stacks Group;

            // What its call of resume or suspend waits for, always the same object, and the result.
            public Pending Stands;
            public readonly long[] Ended = new long[1];
            public bool IsOpen;
#if !WASM_NO_GC

            // The object that it lives as long as, or 0, and its place among those of the store that have one.
            public int Owner,
                Place;
#endif
        }

        // Files of later years ask for these names, so another meaning gets another number.
        const string Name = "stacks-1";

        // What a stack counts beside its registers.
        const int Bytes = 300;

        static readonly long[] Nothing = new long[0];

        // By their number less 1. Null where none is; no place below next is free.
        One[] all = new One[4];
        int next;

        // The first call, then who resumed whom.
        One[] open = new One[4];
        int count;

        // What the last one asked for before it stood still.
        One wanted;
        bool suspends;

        /// <summary>Gives a module the five functions.</summary>
        public Imports AddTo(Imports imports)
        {
            return imports
                .Add(Name, "new", "ii:i", New)
                .Add(Name, "resume", "i:i", c => Ask(c, 0))
                .Add(Name, "suspend", ":", c => Ask(c, 1))
                .Add(Name, "end", "i:", c => Ask(c, 2))
                .Add(Name, "own", "ie:", Own);
        }

        // Any other call has nobody who ends its stacks.
        void Check()
        {
            if (count == 0 || !open[count - 1].Run.Runs)
                Fail.Trap("a module can only use stacks in a call that Stacks.Run goes on with");
        }

        One Find(int number)
        {
            Check();
            uint i = (uint)number - 1;
            One one = i < (uint)all.Length ? all[i] : null;
            if (one == null)
                Fail.Trap("no such stack");
            return one;
        }

        long Own(Call c)
        {
            One one = Find(c.Int(0));
#if !WASM_NO_GC
            one.Run.Function.Store.Own(one, c.Int(1));
#endif
            return 0;
        }

        // 0: resume, 1: suspend, 2: end.
        long Ask(Call c, int what)
        {
            Check();
            One one = null;
            if (what != 1)
            {
                one = Find(c.Int(0));
                if (one.IsOpen)
                    Fail.Trap("the stack runs already");
            }
            if (what == 2)
            {
                Remove(one);
                return 0;
            }
            if (what == 1 && count == 1)
                Fail.Trap("nobody resumed this one");
            wanted = one;
            one = open[count - 1];
            one.Stands = c.Wait(one.Stands);
            suspends = what == 1;
            return 0;
        }

        long New(Call c)
        {
            Check();
            if (c.Caller == null || c.Caller.Items[1].Length == 0)
                Fail.Trap("only a module with a table can make a stack");
            Store store = c.Caller.Store;
            int[] table = ((Table)c.Caller.Items[1][0]).Items;
            if ((uint)c.Int(0) >= (uint)table.Length)
                Fail.Trap("undefined element");
            Function f = store.Functions[table[c.Int(0)]];
            if (f == null)
                Fail.Trap("uninitialized element");
            if (f.Type.Params.Length != 1 || f.Type.Params[0] != Type.I32 || f.Type.Results.Length != 0)
                Fail.Trap("indirect call type mismatch");
            c.Spend(100);
#if !WASM_NO_GC
            store.CollectStacks(Bytes);
#endif
            int i = next;
            while (i < all.Length && all[i] != null)
                i++;
            c.Spend(i - next);
            store.Take(Bytes, "a stack");
            if (i == all.Length)
                Array.Resize(ref all, i * 2);
            One one = all[i] = new One { Run = f.Begin(c.Int(1)), Group = this };
            one.Run.Stack = one;
            store.Stacks++;
            next = i + 1;
            return next;
        }

        internal void Remove(One one)
        {
            Store store = one.Run.Function.Store;
#if !WASM_NO_GC
            store.Own(one, 0);
#endif
            store.Stacks--;
            int i = Array.IndexOf(all, one);
            all[i] = null;
            next = Math.Min(next, i);
            one.Run.Stop();
            store.Take(-Bytes);
        }

        void Open(One one)
        {
            if (count == open.Length)
                Array.Resize(ref open, count * 2);
            open[count++] = one;
            one.IsOpen = true;
        }

        void Answer(int ended)
        {
            One one = open[count - 1];
            if (one.Stands == null)
                return;
            one.Ended[0] = ended;
            one.Stands.Results = one.Stands.Type.Results.Length > 0 ? one.Ended : Nothing;
        }

        /// <summary>Goes on with a call and with the stacks that it resumes, for about so many steps in all, and says whether the call is done. When it throws, the stacks that ran are gone. The others stay for later calls, until the module or <see cref="Stop"/> ends them.</summary>
        public bool Run(Execution call, long steps)
        {
            if (count == 0)
                Open(new One { Run = call });
            if (open[0].Run != call)
                throw new InvalidOperationException("these stacks belong to another call");
            bool stays = false;
            try
            {
                while (steps > 0)
                {
                    One one = open[count - 1];
                    long before = one.Run.Steps;
                    bool done = one.Run.Run(steps);
                    // To turn costs time too.
                    steps -= one.Run.Steps - before + 50;
                    if (done && count == 1)
                    {
                        open[count = 0] = null;
                        return stays = true;
                    }
                    if (done || suspends)
                    {
                        suspends = false;
                        one.IsOpen = false;
                        open[--count] = null;
                        if (done)
                            Remove(one);
                        Answer(done ? 1 : 0);
                    }
                    else if (wanted != null)
                    {
                        Open(wanted);
                        wanted = null;
                        Answer(0);
                    }
                    else
                        break;
                }
                stays = true;
                return false;
            }
            finally
            {
                if (!stays)
                    End();
            }
        }

        /// <summary>Gives the call up that is not done, and all stacks.</summary>
        public void Stop()
        {
            End();
            foreach (One one in all)
                if (one != null)
                    Remove(one);
        }

        // The call, and the stacks that it runs.
        void End()
        {
            while (count > 1)
            {
                Remove(open[--count]);
                open[count] = null;
            }
            if (count > 0)
                open[count = 0].Run.Stop();
            open[0] = null;
            wanted = null;
            suspends = false;
        }
    }

    partial class Store
    {
        // The stacks of modules, also those that did not run yet: a saved state knows nothing of them.
        internal int Stacks;
#if !WASM_NO_GC

        // Those that live as long as an object, and how many there may be before a new one makes a collection.
        Stacks.One[] owned = new Stacks.One[4];
        int ownedCount,
            ownedChance = 64;

        // owner: null or a small whole number for none.
        internal void Own(Stacks.One one, int owner)
        {
            bool had = one.Owner != 0;
            one.Owner = (owner & 1) == 0 ? owner : 0;
            if (had == (one.Owner != 0))
                return;
            if (had)
            {
                Stacks.One last = owned[--ownedCount];
                owned[last.Place = one.Place] = last;
                owned[ownedCount] = null;
                return;
            }
            if (ownedCount == owned.Length)
                Array.Resize(ref owned, ownedCount * 2);
            owned[one.Place = ownedCount++] = one;
        }

        internal void CollectStacks(long bytes)
        {
            if (ownedCount >= ownedChance || ownedCount > 0 && !Has(bytes))
                Collect();
        }

        // One that stands on the stack counts as used, and so does one that waits for a stack that it resumed.
        static bool Stays(Execution x)
        {
            return x.Stack == null || x.Stack.Owner == 0 || x.Stack.IsOpen || x.At >= 0 && x.Apart < 0;
        }

        bool Marked(int r)
        {
            if (r < 0)
                return (r & int.MaxValue) >> 1 < spare.Length && spare[(r & int.MaxValue) >> 1] != null;
            return r < heap.Length && (marks[r >> 6] & 1 << (r >> 1)) != 0;
        }

        void MarkRegisters(Execution x, ref int n, ref long all)
        {
            all += x.Size;
            for (int k = 0; k < x.Size; k++)
                Mark((int)x.Registers[k], ref n);
        }

        // Goes through everything that can be reached. A stack with an owner is only reached when that is, and its registers may reach the owner of another. Gives how many are, and those stand in front.
        int MarkStacks(ref int n, ref long all)
        {
            int kept = 0;
            for (int i = 0; i < ownedCount; i++)
                if (Stays(owned[i].Run))
                    Swap(i, kept++);
            Follow(ref n, ref all);
            for (int before = -1; before != kept; )
            {
                before = kept;
                Spend(ownedCount - kept);
                for (int i = kept; i < ownedCount; i++)
                    if (Marked(owned[i].Owner))
                    {
                        if (owned[i].Run.Apart >= 0)
                            MarkRegisters(owned[i].Run, ref n, ref all);
                        Swap(i, kept++);
                        Follow(ref n, ref all);
                    }
            }
            return kept;
        }

        void Swap(int i, int k)
        {
            Stacks.One one = owned[i];
            owned[i] = owned[k];
            owned[k] = one;
            owned[i].Place = i;
            one.Place = k;
        }

        void EndStacks(int kept)
        {
            while (ownedCount > kept)
                owned[ownedCount - 1].Group.Remove(owned[ownedCount - 1]);
            ownedChance = Math.Max(64, Math.Max(kept * 2, live >> 7));
        }
#endif
    }
}
#endif
