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

        // Unity's own == says that a destroyed object is null.
        internal sealed class Same : IEqualityComparer<object>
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

            // 1: Update took its answer. A guest that goes back to a moment before never gets it again, and an error in its place. 2: it had that too.
            public int Given;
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
        public virtual int Objects
        {
#if WASM_NO_GUEST_PLUGINS
            get { return 0; }
#else
            get { return memory == null ? 0 : memory.Objects; }
#endif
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
            long until = orders;
            Answers(until);
            Further(until);
        }

        internal void Answers(long until)
        {
            long spent = 0;
            // One that goes out keeps its Next, so the way on is there whatever an answer does.
            bool isError = false;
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
                // First the errors alone: what they did is remembered before a script can be stopped again.
                if (isError && one.Given == 0)
                    return;
                Remove(one);
                isError = one.Given++ > 0;
                // Within a call its fuel is that of all.
                bool isFirst = !store.IsBusy;
                if (isFirst)
                    store.Fuel = store.MostSteps;
                one.End(isError ? null : one.Task);
                // It goes on over many frames, and Further begins it at once.
                if (Holds)
                    return;
                if (isFirst && (spent += Ints.Max(0, store.MostSteps - store.Fuel)) >= store.MostSteps)
                    return;
            }
        }

        // An engine that was stopped goes back to what it remembered, when it could not do so at once.
        internal virtual void Back() { }

        // Whether an answer that takes many frames has its turn.
        internal virtual bool Holds
        {
            get { return false; }
        }

        internal virtual void Further(long until) { }

        void Add(Waiting one)
        {
            one.Order = ++orders;
            one.Before = last;
            // One that comes back after a stop has the one that stood behind it then.
            one.Next = null;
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

        // The questions that wait, for a guest that goes back to this moment. Who got the answer since may have a reward already, and the game does not go back: it comes first, for an error.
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
                for (int given = 2; --given >= 0; )
                    foreach (Waiting one in (Waiting[])value)
                        if (one.Given == given)
                        {
                            one.IsOut = false;
                            Add(one);
                        }
            }
        }

        internal void ForgetTasks()
        {
            while (last != null)
                Remove(last);
        }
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
