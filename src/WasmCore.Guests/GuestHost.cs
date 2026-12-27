#if WASM_GUESTS
using System;
using WasmCore.Generated;
// The Component Model has a class Task of its own in this namespace.
using AnyTask = System.Threading.Tasks.Task;

namespace WasmCore
{
    /// <summary>What C# keeps for one guest: the objects that it holds, and the tasks that it waits for. Each instance has one of its own, and the next version of a plugin gets a new one. <see cref="ScriptHost"/> is the one for a script engine.</summary>
    public class GuestHost
    {
        /// <summary>The most bytes that the arguments of one call may take in C#.</summary>
        public int MostBytes = 16 << 20;

        /// <summary>The most objects of C# that the guest may hold at a time.</summary>
        public int MostObjects = 10000;

        // The guest's number of an object is its place here. 0 is nobody. The free places stand in a row of their own.
        object[] objects = new object[16];
        int[] free = new int[16];
        int used = 1,
            freeCount;

        // A question. They stand in a row, so that one goes out without a move of the others.
        sealed class Waiting
        {
            public Waiting Before,
                Next;

            // Who came later has a higher one.
            public long Order;
            public bool IsOut;
            public AnyTask Task;
            public Action<AnyTask> End;
            public Store Store;

            // The number that a script engine has for it.
            public int Number;
#if !WASM_NO_PAUSE
            // The call of a plugin that waits. The game can stop it.
            public Execution Run;
#endif

            public bool IsGone
            {
#if WASM_NO_PAUSE
                get { return false; }
#else
                get { return Run != null && Run.IsDone; }
#endif
            }
        }

        Waiting first,
            last;
        long orders;
        int questions;

#if !WASM_NO_GUEST_PLUGINS
        GuestMemory memory;

        /// <summary>For generated code: values in the memory of a compiled guest.</summary>
        [System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
        public GuestMemory Memory
        {
            get { return memory = memory ?? new GuestMemory(this); }
        }
#endif

        /// <summary>How many objects of C# the guest holds.</summary>
        public int Objects
        {
            get { return used - 1 - freeCount; }
        }

        // The highest number that an object had so far.
        internal int Highest
        {
            get { return used - 1; }
        }

        /// <summary>Whether an answer has not come yet.</summary>
        public bool IsWaiting
        {
            get
            {
                while (last != null && last.IsGone)
                    Remove(last);
                return last != null;
            }
        }

        /// <summary>Gives the guest the answers of the tasks that have ended. Call it in each frame, on the thread of the instance. While a call that <see cref="Function.Begin"/> made stands in the middle of its work, answers stay for a later Update, see <see cref="Store.AnyOrder"/>. So they do when those before them have used as many steps as one call may have, <see cref="Limits.Fuel"/>.</summary>
        public void Update()
        {
            Back();
            // What an answer sets going gets its turn in the next call.
            long until = orders,
                spent = 0;
            // One that goes out keeps its Next, so the way on is there whatever an answer does.
            for (Waiting one = first; one != null && one.Order <= until; one = one.Next)
            {
                if (one.IsOut)
                    continue;
                // The game stopped it, and the place of the answer can belong to somebody else.
                if (one.IsGone)
                {
                    Remove(one);
                    continue;
                }
                // An answer needs room, and a guest that stands in the middle of its work may stand in its malloc.
                Store store = one.Store;
                if (!one.Task.IsCompleted || !store.IsOpen)
                    continue;
                Remove(one);
                // Within a call its fuel is that of all.
                bool isFirst = !store.IsBusy;
                if (isFirst)
                    store.Fuel = store.MostSteps;
                one.End(one.Task);
                if (isFirst && (spent += Math.Max(0, store.MostSteps - store.Fuel)) >= store.MostSteps)
                    return;
            }
        }

        // An engine that was stopped goes back to what it remembered, when it could not do so at once.
        internal virtual void Back() { }

        void Add(Waiting one)
        {
            one.Order = ++orders;
            one.Before = last;
            if (last == null)
                first = one;
            else
                last.Next = one;
            last = one;
            questions++;
        }

        void Remove(Waiting one)
        {
            if (one.Before == null)
                first = one.Next;
            else
                one.Before.Next = one.Next;
            if (one.Next == null)
                last = one.Before;
            else
                one.Next.Before = one.Before;
            one.IsOut = true;
            questions--;
        }

#if !WASM_NO_PAUSE
        internal void Wait(Execution run, AnyTask task, Action<AnyTask> end)
        {
            Add(
                new Waiting
                {
                    Task = task,
                    End = end,
                    Store = run.Function.Store,
                    Run = run,
                }
            );
        }
#endif

        internal void Wait(Store store, int number, AnyTask task, Action<AnyTask> end)
        {
            Add(
                new Waiting
                {
                    Task = task,
                    End = end,
                    Store = store,
                    Number = number,
                }
            );
        }

        internal int Questions
        {
            get { return questions; }
        }

        // Nobody waits for this one any more. Gives how many it looked at.
        internal int Leave(int number)
        {
            int looked = 1;
            Waiting one = last;
            for (; one != null && one.Number != number; one = one.Before)
                looked++;
            if (one != null)
                Remove(one);
            return looked;
        }

        // The questions that wait, for a guest that goes back to this moment. Their answers can have come since.
        internal object Tasks
        {
            get
            {
                var r = new Waiting[questions];
                int i = 0;
                for (Waiting one = first; one != null; one = one.Next)
                    r[i++] = one;
                return r;
            }
            set
            {
                foreach (Waiting one in (Waiting[])value)
                    Wait(one.Store, one.Number, one.Task, one.End);
            }
        }

        internal void ForgetTasks()
        {
            while (last != null)
                Remove(last);
        }

        // A number for the object. The guest gives it back with Drop.
        internal int Keep(object o)
        {
            if (Objects >= Places)
                Full();
            int at;
            if (freeCount > 0)
                at = free[--freeCount];
            else
            {
                if (used == objects.Length)
                    Array.Resize(ref objects, used * 2);
                at = used++;
            }
            objects[at] = o;
            return at;
        }

        // The object, or null when the guest does not hold one of this number.
        internal object Find(int number)
        {
            return (uint)number < (uint)used ? objects[number] : null;
        }

        // Whether there was one.
        internal bool Drop(int number)
        {
            if (Find(number) == null)
                return false;
            objects[number] = null;
            if (freeCount == free.Length)
                Array.Resize(ref free, freeCount * 2);
            free[freeCount++] = number;
            return true;
        }

        // How many objects there may be before Full looks for some that nobody holds.
        internal virtual int Places
        {
            get { return MostObjects; }
        }

        internal virtual void Full()
        {
            throw new WasmTrap(TrapKind.Limit, "the guest holds " + MostObjects + " objects and lets none go");
        }

#if !WASM_NO_SNAPSHOTS
        // The objects as they are now, for a guest that goes back to this moment.
        internal Action Copied()
        {
            var o = (object[])objects.Clone();
            var f = (int[])free.Clone();
            int u = used,
                c = freeCount;
            return () =>
            {
                objects = (object[])o.Clone();
                free = (int[])f.Clone();
                used = u;
                freeCount = c;
            };
        }
#endif
    }
}

namespace WasmCore
{
    partial class Store
    {
        // Whether C# may call a function now.
        internal bool IsOpen
        {
#if WASM_NO_PAUSE
            get { return true; }
#else
            get { return nesting > 0 || IsTurnOf(null); }
#endif
        }
    }
}
#endif
