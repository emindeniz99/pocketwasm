#if WASM_GUESTS
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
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

        /// <summary>Hears once when a compiled plugin holds a tenth of <see cref="MostObjects"/>, and which member gave most of them: such a plugin forgets to close them and would end some minutes later. Only in Unity's editor and in development builds, where it is the Console, and outside of Unity, where it is the error output.</summary>
        public Action<string> Warned;

        // The guest's number of an object is its place here. 0 is nobody. The free places stand in a row of their own.
        object[] objects = new object[16];
        int[] free = new int[16];
        int used = 1,
            freeCount;

        // Which number an object has, so that the guest gets the same one again. A boss that a plugin reads in each frame is one object then, whoever forgets to let go of it.
        readonly Dictionary<object, int> places = new Dictionary<object, int>(new Same());

        // How often the guest got the object of each number and has not let go of it.
        int[] times = new int[16];

        // Unity's own == says that a destroyed object is null.
        sealed class Same : IEqualityComparer<object>
        {
            bool IEqualityComparer<object>.Equals(object a, object b)
            {
                return ReferenceEquals(a, b);
            }

            int IEqualityComparer<object>.GetHashCode(object o)
            {
                return RuntimeHelpers.GetHashCode(o);
            }
        }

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

        // The number of an object that goes to the guest now, which gives it back with Drop.
        internal int Keep(object o)
        {
            if (!places.TryGetValue(o, out int at))
            {
                // A function of the collector can run then, and get this very object.
                if (Objects >= Places)
                    Full();
                if (!places.TryGetValue(o, out at))
                {
                    if (freeCount > 0)
                        at = free[--freeCount];
                    else
                    {
                        if (used == objects.Length)
                        {
                            Array.Resize(ref objects, used * 2);
                            Array.Resize(ref times, used * 2);
                        }
                        at = used++;
                    }
                    objects[at] = o;
                    places.Add(o, at);
                }
            }
            // So many that it stays for ever.
            if (times[at] != int.MaxValue)
                times[at]++;
            return at;
        }

        // The object, or null when the guest does not hold one of this number.
        internal object Find(int number)
        {
            return (uint)number < (uint)used ? objects[number] : null;
        }

        // The guest lets go of an object that it got so many times. One that is on its way to it stays. Whether there was one.
        internal bool Drop(int number, int count = 1)
        {
            object o = Find(number);
            if (o == null)
                return false;
            if (times[number] == int.MaxValue || (times[number] -= count) > 0)
                return true;
            times[number] = 0;
            places.Remove(o);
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

#if UNITY_EDITOR || DEVELOPMENT_BUILD || !UNITY_5_3_OR_NEWER
        // Which member gave the object of each number.
        string[] from = new string[16];
        bool isWarned;

        internal void Note(int number, string member)
        {
            if (isWarned)
                return;
            if (from.Length < objects.Length)
                Array.Resize(ref from, objects.Length);
            from[number] = member;
            if (Objects < Math.Max(100, MostObjects / 10))
                return;
            isWarned = true;
            var counts = new Dictionary<string, int>();
            string most = member,
                kind = "";
            for (int i = 1; i < used; i++)
                if (objects[i] != null && from[i] != null)
                {
                    counts.TryGetValue(from[i], out int n);
                    counts[from[i]] = n + 1;
                    if (n >= (counts.TryGetValue(most, out int best) ? best : 0))
                        most = from[i];
                }
            for (int i = 1; i < used; i++)
                if (objects[i] != null && from[i] == most)
                    kind = objects[i].GetType().Name;
            string text =
                "WasmCore: a plugin holds "
                + Objects
                + " objects of the game, and "
                + counts[most]
                + " of them are "
                + kind
                + " out of "
                + most
                + ". Close each one that it does not need any more, or the plugin ends at "
                + MostObjects;
            if (Warned != null)
                Warned(text);
#if !UNITY_5_3_OR_NEWER
            else
                Console.Error.WriteLine(text);
#endif
        }
#endif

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
            var t = (int[])times.Clone();
            int u = used,
                c = freeCount;
            return () =>
            {
                objects = (object[])o.Clone();
                free = (int[])f.Clone();
                times = (int[])t.Clone();
                used = u;
                freeCount = c;
                places.Clear();
                for (int i = 1; i < used; i++)
                    if (objects[i] != null)
                        places.Add(objects[i], i);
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
