#if WASM_GUESTS
using System;
using System.Collections.Generic;
using WasmCore.Generated;
// The Component Model has a class Task of its own in this namespace.
using AnyTask = System.Threading.Tasks.Task;

namespace WasmCore
{
    /// <summary>What C# keeps for one guest: the objects that it holds, and the tasks that it waits for. Each instance has one of its own. <see cref="ScriptHost"/> is the one for a script engine.</summary>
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

        // A class, because IL2CPP makes machine code for each list of a struct.
        sealed class Waiting
        {
            public AnyTask Task;
            public Action<AnyTask> End;
            public Store Store;
        }

        readonly List<Waiting> waiting = new List<Waiting>();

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
            get { return waiting.Count > 0; }
        }

        /// <summary>Gives the guest the answers of the tasks that have ended. Call it in each frame, on the thread of the instance. While a call that <see cref="Function.Begin"/> made stands in the middle of its work, answers stay for a later Update, see <see cref="Store.AnyOrder"/>.</summary>
        public void Update()
        {
            // What an answer sets going gets its turn in the next call.
            for (int i = 0, n = waiting.Count; i < n && i < waiting.Count; )
            {
                Waiting one = waiting[i];
                // An answer needs room, and a guest that stands in the middle of its work may stand in its malloc.
                if (!one.Task.IsCompleted || !one.Store.IsOpen)
                {
                    i++;
                    continue;
                }
                waiting.RemoveAt(i);
                n--;
                one.End(one.Task);
            }
        }

        internal void Wait(Store store, AnyTask task, Action<AnyTask> end)
        {
            waiting.Add(
                new Waiting
                {
                    Task = task,
                    End = end,
                    Store = store,
                }
            );
        }

        // The questions that wait, for a guest that goes back to this moment. Their answers can have come since.
        internal object Tasks
        {
            get { return waiting.ToArray(); }
            set { waiting.AddRange((Waiting[])value); }
        }

        internal void ForgetTasks()
        {
            waiting.Clear();
        }

        // A number for the object. The guest gives it back with Drop.
        internal int Keep(object o)
        {
            if (Objects >= MostObjects)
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
