using System;
using System.Runtime.CompilerServices;

namespace WasmCore
{
    // One for each thread, so that a call asks for the thread once: IL2CPP looks it up each time, and that takes 10 ns.
    sealed class OnThread
    {
        // The store whose call runs, or null.
        public Store Runs;
    }

    // What a call from C# changes for the thread, and how it was before.
    struct Visit
    {
        public int Level,
            Most;
        public bool Stood;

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

        // Where the newest call of this store stands: how many calls from C# there are on the thread up to it, and the smallest Limits.Nesting of their stores.
        int level,
            most;

        // Whether one of its calls is on this thread.
        bool stands;

        const string TooDeep = "C# and the module call each other too deep: Limits.Nesting";

#if !WASM_NO_SERVICES
        // The store whose call runs on this thread, or null.
        internal static Store Running
        {
            get { return here?.Runs; }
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
        OnThread Here()
        {
            OnThread thread = here ?? NewThread();
            Store from = thread.Runs;
            if (from != null && from.level > Math.Min(from.most, limits.Nesting))
                Fail.Limit(TooDeep);
            return thread;
        }

        // Nothing in here throws: the try that puts it back begins behind it. slices: whether the call can stop, so that it has the steps of a slice and those of the next ones in reserve.
        void Come(OnThread thread, Store from, ref Visit was, bool slices)
        {
            was.Level = level;
            was.Most = most;
            was.Stood = stands;
            was.Gave = -1;
            level = from == null ? 1 : from.level + 1;
            most = from == null ? limits.Nesting : Math.Min(from.most, limits.Nesting);
            stands = true;
            if (from == this)
                return;
            thread.Runs = this;
            if (from == null)
                return;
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
        }

        // After nesting is what it was.
        void GoBack(OnThread thread, Store from, ref Visit was)
        {
            if (from != this)
                thread.Runs = from;
            level = was.Level;
            most = was.Most;
            stands = was.Stood;
            if (was.Gave < 0)
                return;
#if !WASM_NO_SERVICES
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
                Fuel = was.Stood ? was.Fuel : was.Fuel - used;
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
