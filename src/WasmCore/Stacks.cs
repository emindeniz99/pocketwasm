#if !WASM_NO_PAUSE && !WASM_NO_STACKS
using System;

namespace WasmCore
{
    /// <summary>
    /// Lets a module keep many calls of its own functions that stand still in the middle, and go on with them in any order: what a scheduler for tasks needs that comes as a plugin.
    /// <para>It gives four functions of the module "stacks-1", and they do what cont.new, resume and suspend of the stack switching proposal do without values.
    /// <c>new(f, argument) : stack</c> makes a call of the function at place f of the caller's first table, which takes one i32 and gives nothing. Nothing of it runs yet.
    /// <c>resume(stack) : ended</c> runs it until it suspends itself (0) or comes to its end (1). <c>suspend()</c> goes back to whoever resumed this one. <c>end(stack)</c> gives one up that is not running.</para>
    /// <para>One object for one call: make it with <see cref="Function.Begin"/> and go on with <see cref="Run"/> of this class. All stacks share the steps of that, and count against the same <see cref="Limits"/>. A trap in one of them ends them all.</para>
    /// </summary>
    public sealed class Stacks
    {
        sealed class One
        {
            public Execution Run;

            // What its call of resume or suspend waits for, always the same object, and the result.
            public Pending Stands;
            public readonly long[] Ended = new long[1];
            public bool IsOpen;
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

        /// <summary>Gives a module the four functions.</summary>
        public Imports AddTo(Imports imports)
        {
            return imports
                .Add(Name, "new", "ii:i", New)
                .Add(Name, "resume", "i:i", c => Ask(c, 0))
                .Add(Name, "suspend", ":", c => Ask(c, 1))
                .Add(Name, "end", "i:", c => Ask(c, 2));
        }

        // Any other call has nobody who ends its stacks.
        void Check()
        {
            if (count == 0 || !open[count - 1].Run.Runs)
                Fail.Trap("a module can only use stacks in a call that Stacks.Run goes on with");
        }

        // 0: resume, 1: suspend, 2: end.
        long Ask(Call c, int what)
        {
            Check();
            One one = null;
            if (what != 1)
            {
                uint i = (uint)c.Int(0) - 1;
                one = i < (uint)all.Length ? all[i] : null;
                if (one == null || one.IsOpen)
                    Fail.Trap("no such stack, or it runs already");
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
            int i = next;
            while (i < all.Length && all[i] != null)
                i++;
            c.Spend(i - next);
            store.Take(Bytes, "a stack");
            if (i == all.Length)
                Array.Resize(ref all, i * 2);
            all[i] = new One { Run = f.Begin(c.Int(1)) };
            next = i + 1;
            return next;
        }

        void Remove(One one)
        {
            int i = Array.IndexOf(all, one);
            all[i] = null;
            next = Math.Min(next, i);
            one.Run.Stop();
            one.Run.Function.Store.Take(-Bytes);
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

        /// <summary>Goes on with a call and with the stacks that it made, for about so many steps in all, and says whether the call is done. Its stacks end with it.</summary>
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
                        return true;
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

        /// <summary>Gives the call up, and all its stacks.</summary>
        public void Stop()
        {
            End();
        }

        void End()
        {
            if (count > 0)
                open[0].Run.Stop();
            foreach (One one in all)
                if (one != null)
                    Remove(one);
            Array.Clear(open, 0, open.Length);
            count = next = 0;
            wanted = null;
            suspends = false;
        }
    }
}
#endif
