using System;
using System.Runtime.CompilerServices;

namespace WasmCore
{
    // One for each thread, so that a call asks for the thread once, which takes 5 ns as IL2CPP code. Each reference that is written costs as much, because the collector has to hear of it. So a call that begins alone writes numbers, and a reference only when another store ran before.
    sealed class OnThread
    {
        // How many calls from C# stand on it, and the smallest Limits.Nesting of their stores.
        public int Level,
            Most;

        // The store whose call was the newest. It says nothing when Level is 0: nobody puts it back then. Weak, so that a thread keeps no store alive.
        public WeakReference Last;
    }

    // What a call from C# changes for the thread, and how it was before.
    struct Visit
    {
        public int Level,
            Most;

        // When another store calls: the steps that this one got, and what it had itself.
        public long Gave,
            Fuel;
#if !WASM_NO_PAUSE
        public long Reserve;
#endif
    }

    // A C# function of one module can call a module of another store. The stack of the thread and the time of a frame are the same ones for both, so the depth and the steps go on from the one that calls.
    partial class Store
    {
        // Nothing else that is static changes in the core. Each call puts back what runs in its finally.
        [ThreadStatic]
        static OnThread here;

        // OnThread.Level where the newest call of this store stands, for the main loop. 0 when none does.
        int level;
        readonly WeakReference me;

        const string TooDeep = "C# and the module call each other too deep: Limits.Nesting";

#if !WASM_NO_SERVICES && !WASM_NO_FILES
        // The store whose call runs on this thread, or null.
        internal static Store Caller
        {
            get { return here != null && here.Level > 0 ? (Store)here.Last.Target : null; }
        }

        // The steps that the newest call from another store had left at its end.
        internal long Unused;
#endif

        [MethodImpl(MethodImplOptions.NoInlining)]
        static OnThread NewThread()
        {
            return here = new OnThread();
        }

        // Asks before anything changes, for then nothing has to go back.
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        OnThread Here()
        {
            OnThread thread = here ?? NewThread();
            if (thread.Level > 0 && thread.Level > Math.Min(thread.Most, limits.Nesting))
                Fail.Limit(TooDeep);
            return thread;
        }

        // Gives the other store that calls, or null. Nothing in here throws: the try that puts it back begins behind it. slices: whether the call can stop, so that it has the steps of a slice and those of the next ones in reserve.
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        Store Come(OnThread thread, ref Visit was, bool slices)
        {
            int above = thread.Level;
            was.Level = level;
            was.Most = thread.Most;
            if (above == 0 || limits.Nesting < thread.Most)
                thread.Most = limits.Nesting;
            thread.Level = level = above + 1;
            WeakReference last = thread.Last;
            if (last == me)
                return null;
            thread.Last = me;
            return above == 0 ? null : Share((Store)last.Target, ref was, slices);
        }

        // The steps for a call from another store.
        [MethodImpl(MethodImplOptions.NoInlining)]
        Store Share(Store from, ref Visit was, bool slices)
        {
            was.Fuel = Fuel;
            long left = from.Fuel;
#if !WASM_NO_PAUSE
            was.Reserve = reserve;
            if (!slices)
            {
                if (CanStop)
                    Fuel += reserve;
                reserve = 0;
            }
            if (from.CanStop)
                left += from.reserve;
#endif
            // Who calls keeps a 64th, so it can still say what went wrong when the other one takes all.
            left = Math.Max(0, left - (left >> 6));
            Fuel = Math.Min(Fuel, left);
#if !WASM_NO_PAUSE
            reserve = Math.Min(reserve, left - Fuel);
            was.Gave = Fuel + reserve;
#else
            was.Gave = Fuel;
#endif
#if WASM_COMPILED
            room = Math.Min(room, from.room);
#endif
            return from;
        }

        // After nesting is what it was.
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        void GoBack(OnThread thread, Store from, ref Visit was)
        {
            thread.Level--;
            thread.Most = was.Most;
            level = was.Level;
            if (from != null)
                Pays(thread, from, ref was);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        void Pays(OnThread thread, Store from, ref Visit was)
        {
            thread.Last = from.me;
#if !WASM_NO_SERVICES && !WASM_NO_FILES
            Unused = Fuel;
#endif
            long used = was.Gave - Fuel;
#if !WASM_NO_PAUSE
            used -= reserve;
            if (nesting > 0)
                reserve = was.Reserve;
#endif
            // C# may have given it more.
            used = Math.Max(0, used);
            // One that stands further down on the thread pays when the one that it called does.
            if (nesting > 0)
                Fuel = was.Level > 0 ? was.Fuel : was.Fuel - used;
            from.Pay(used);
        }

        // Takes steps, and says whether there were enough. At the end of a slice it takes from the next one: the code may be in the middle of something, and stops at the next loop or call.
        bool Pay(long steps)
        {
            if ((Fuel -= steps) >= 0)
                return true;
#if !WASM_NO_PAUSE
            if (CanStop)
            {
                long left = reserve + Fuel;
                reserve = Math.Max(left, 0);
                if (left >= 0)
                {
                    Fuel = 0;
                    return true;
                }
            }
#endif
            // How much is missing says nothing. C# may catch this and go on, and a module that asks for 2^63 again and again must not come out above 0.
            Fuel = -1;
            return false;
        }
    }
}
