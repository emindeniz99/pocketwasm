#if !WASM_NO_PAUSE
using System;
using System.Diagnostics;

namespace PocketWasm
{
    /// <summary>
    /// A call that can stop in the middle and go on later, such as in the next frame: <see cref="Function.Begin"/> makes it, <see cref="Run"/> goes on with it. It needs no thread.
    /// It stops when the steps of a <see cref="Run"/> are used up, or when a C# function says with <see cref="Call.Later"/> that its result comes later.
    /// Any number of them can be paused. Each counts against <see cref="Limits.Bytes"/> with its registers. One that began later has to end first, see <see cref="Store.AnyOrder"/>.
    /// </summary>
    public sealed class Execution
    {
        internal readonly Function Function;
        internal readonly long[] Arguments;

        // Its first register, and how many calls were open before it. It stays there while it is paused, until another one goes on in its place.
        internal int At = -1,
            Bottom;

        // The one that runs below it: a C# function that it called goes on with this one.
        internal Execution Below;

        // The one that stood in the store when this one began, and the one that began when this one stood.
        internal Execution Before,
            Behind;
        internal Pending Waits;
#if WASM_COMPONENTS
        // Components set nesting to 0 while a call runs, to go on with others: Store.EnterInside.
        internal bool Runs;
#endif

        // The steps of the slices that are over, and what this one may take. The bytes that count for it.
        internal long Used,
            Given,
            Held;

        // While another one has its place: its registers and the functions that wait, and where it stands in the list of the store, or -1.
        internal long[] Registers,
            High;
        internal int[] Frames;
        internal int Size,
            Calls,
            Apart = -1;

        internal Execution(Function function, long[] arguments)
        {
            Function = function;
            Arguments = arguments;
        }

        /// <summary>Whether it came to its end, by itself, with an exception, or by <see cref="Stop"/>.</summary>
        public bool IsDone
        {
            get { return isDone; }
        }
        internal bool isDone;

        /// <summary>Whether a C# function has not given its result yet, or another call has to go on first: see <see cref="Store.AnyOrder"/>. <see cref="Run"/> does nothing then.</summary>
        public bool IsWaiting
        {
            get { return Waits != null && !Waits.IsHere(Function.Store) || !IsDone && !Function.Store.IsTurnOf(this); }
        }

        /// <summary>All results, when the function came to its end. Null before, and after an exception.</summary>
        public long[] Results
        {
            get { return results; }
        }
        internal long[] results;

        /// <summary>The first result, or 0.</summary>
        public long Result
        {
            get { return Results != null && Results.Length > 0 ? Results[0] : 0; }
        }

        /// <summary>About how many steps it took until now.</summary>
        public long Steps
        {
            get { return Used; }
        }

        /// <summary>Goes on for about so many steps, and says whether it is done. It stops at the next loop or call after them. What cannot stop, such as a call back from a C# function, may take up to <see cref="Limits.Fuel"/> steps more.</summary>
        public bool Run(long steps)
        {
            return Function.Store.Go(this, steps);
        }

        /// <summary>Goes on for about so many milliseconds, and says whether it is done.</summary>
        public bool RunFor(double milliseconds)
        {
            // Some hundredths of a millisecond each, so that a look at the clock costs little.
            const int steps = 20000;
            var watch = Stopwatch.StartNew();
            while (!Run(steps))
                if (IsWaiting || watch.Elapsed.TotalMilliseconds >= milliseconds)
                    return false;
            return true;
        }

        /// <summary>Gives it up. The memory of the module stays as it is, in the middle of what it did: a saved state or a new instance is the way to go on.</summary>
        public void Stop()
        {
            Function.Store.Stop(this);
        }
    }

    /// <summary>The result of a C# function that comes later: see <see cref="Call.Later"/>.</summary>
    public sealed class Pending
    {
        internal FuncType Type;
        internal int At;

        // Of a function without a signature, see Function.
        internal bool Loose;

#if WASM_ATOMICS || !WASM_NO_LOWERED && !WASM_NO_PIECES
        // Of memory.atomic.wait: where it waits, and until when.
        internal Memory Memory;
        internal long Place,
            Until;

        // Who came to wait after this one.
        internal Pending Next;
#endif

        // The call that waited is over, so another one can take its place where only one waits.
        internal bool IsOver;

        internal void End()
        {
            IsOver = true;
#if WASM_ATOMICS || !WASM_NO_LOWERED && !WASM_NO_PIECES
            // Nobody can wake it.
            if (Memory != null)
                Results = new long[0];
#endif
        }

#if !WASM_NO_STACKS
        // Of the function "wait" of stacks: it waits for the result of any of them.
        internal Stacks Group;
        internal int Turns;
#endif

        // Of app.sleep: it is over by itself at this time. 0: it waits for the game.
        internal long Ends;

        // Another thread may give them.
        internal volatile long[] Results;

        internal Pending(FuncType type, int at)
        {
            Type = type;
            At = at;
        }

        internal bool IsHere(Store store)
        {
#if WASM_ATOMICS || !WASM_NO_LOWERED && !WASM_NO_PIECES
            store.Look(this);
#endif
            if (Ends != 0 && Stopwatch.GetTimestamp() >= Ends)
                Results = new long[0];
#if !WASM_NO_STACKS
            if (Group != null && Results == null && (Group.Turns != Turns || Group.Came() != 1))
                Results = new long[0];
#endif
            return Results != null;
        }

        /// <summary>Gives the results, one for each that the signature names. The module goes on in the next <see cref="Execution.Run"/>, not here. May come from another thread.</summary>
        /// <exception cref="WasmTrap">There are more or fewer than that, or one is too large. The call still waits.</exception>
        public void Done(params long[] results)
        {
            if (results.Length != Type.Results.Length)
                Fail.Trap("the function gives " + Type.Results.Length + " results and got " + results.Length);
            for (int i = 0; i < results.Length; i++)
                if (!Bits.Fits(results[i], Type.Results[i]))
                    Fail.Trap("result " + i + " is more than 32 bits: " + results[i]);
            // Two threads may come at once, and one of them has to hear that it was late.
            lock (this)
            {
                if (Results != null)
                    Fail.State("the results are there already");
                Results = results;
            }
        }
    }

    partial class Store
    {
        // The call that runs and may stop, and the last one that has its registers on the stack.
        Execution running,
            paused;

        // The paused ones whose place another one took.
        Execution[] apart = new Execution[4];
        int apartCount;

        // The last one that began and did not end.
        Execution standing;

        /// <summary>
        /// Whether paused calls of this store go on in any order, and others come in while one stands anywhere in its work.
        /// Off, because a module of C, C++ or Rust has one heap and one stack in its memory, and the steps of a <see cref="Execution.Run"/> can end in the middle of malloc. Then the calls of a store are a pile: while one stands in the middle, others wait, and a <see cref="Function.Call(long[])"/> is an error.
        /// While it waits for the result of a C# function, others may begin, and it goes on when they ended.
        /// <para>On: for modules that can take it, such as threads with a stack each, or a plugin that knows itself when others may come in.</para>
        /// </summary>
        public bool AnyOrder;

        // Whether x may go on now. Null: a call that cannot stop.
        internal bool IsTurnOf(Execution x)
        {
            return standing == null || standing == x || AnyOrder || standing.Waits != null && (x == null || x.At < 0);
        }

        // Steps for what cannot stop.
        long reserve;

        // Whether the code that runs now may stop: no C# function stands between it and Go.
#if WASM_COMPILED
        internal bool CanStop
        {
            get { return nesting == 1 && running != null && compiled == 0; }
        }
#else
        internal bool CanStop
        {
            get { return nesting == 1 && running != null; }
        }
#endif

        // After a call inside that had all the fuel of a call: what is left of the slice, and the rest for the next one.
        void Keep(long slice, long all)
        {
            long left = Ints.Min(Fuel, Ints.Max(0, slice - (all - Fuel)));
            reserve = Fuel - left;
            Fuel = left;
        }

        // Whether a C# function just said that its result comes later.
        bool Waits
        {
            get { return CanStop && running.Waits != null; }
        }

        internal Pending Wait(FuncType type, int at)
        {
            if (!CanStop)
                Fail.Trap(
                    "a C# function can only wait in a call that Begin made, and not inside of another C# function or one that was compiled to C#"
                );
            return running.Waits = running.Waits ?? new Pending(type, at - running.At);
        }

        void Pause(Function f, int pc, int fp)
        {
            int r = depth++ * 3;
            frames[r] = f.Address;
            frames[r + 1] = pc;
            frames[r + 2] = fp;
            top = fp + f.Frame;
            // While a function runs, Fuel has its place too much. Going on adds it again.
            Fuel -= pc;
        }

        // The arguments stand above what is used, where the call begins.
        internal void Check(Function f, long[] arguments)
        {
            Aside();
            Arguments(f, arguments, top);
        }

        // A paused call that takes much of the stack moves away, so that it does not end others.
        void Aside()
        {
            if (nesting == 0 && (depth > limits.Depth >> 1 || top > limits.Registers >> 1))
                MakeRoom(null);
        }

        // Makes room for x where the stack ends: at most one paused call lies there, so each one begins at the same place, or above a C# function that a running one called.
        // Null: only makes room. Gives how many registers it moved.
        int MakeRoom(Execution x)
        {
            int moved = 0;
            Execution y = paused;
            // None runs now, but for components: Go and Aside are only here outside of all calls.
#if WASM_COMPONENTS
            if (y != null && y != x && !y.Runs)
#else
            if (y != null && y != x)
#endif
            {
                moved = y.Size = top - y.At;
                y.Calls = (depth - y.Bottom) * 3;
                if (y.Frames == null || y.Registers.Length < y.Size || y.Frames.Length < y.Calls)
                {
                    y.Registers = new long[y.Size];
                    y.Frames = new int[y.Calls];
                    y.High = null;
                }
                Array.Copy(Stack, y.At, y.Registers, 0, y.Size);
#if !WASM_NO_SIMD
                if (high != null)
                    Array.Copy(high, y.At, y.High = y.High ?? new long[y.Registers.Length], 0, y.Size);
#endif
                Array.Copy(frames, y.Bottom * 3, y.Frames, 0, y.Calls);
                if (apartCount == apart.Length)
                    Array.Resize(ref apart, apartCount * 2);
                y.Apart = apartCount;
                apart[apartCount++] = y;
                Free(y);
            }
            if (x == null || x.Apart < 0)
                return moved;
            Reach(depth + x.Calls / 3 - 1);
            Need(top + x.Size);
            Together(x);
            Array.Copy(x.Registers, 0, Stack, top, x.Size);
#if !WASM_NO_SIMD
            if (x.High != null)
                Array.Copy(x.High, 0, High(), top, x.Size);
#endif
            for (int i = 0; i < x.Calls; i += 3)
            {
                frames[depth * 3 + i] = x.Frames[i];
                frames[depth * 3 + i + 1] = x.Frames[i + 1];
                frames[depth * 3 + i + 2] = x.Frames[i + 2] - x.At + top;
            }
            x.At = top;
            x.Bottom = depth;
            x.Below = paused;
            paused = x;
            top += x.Size;
            depth += x.Calls / 3;
            clean = top;
            return moved + x.Size;
        }

        void Together(Execution x)
        {
            Execution last = apart[--apartCount];
            apart[last.Apart = x.Apart] = last;
            apart[apartCount] = null;
            x.Apart = -1;
        }

        // The end of the stack is again where x began.
        void Free(Execution x)
        {
            paused = x.Below;
            top = x.At;
            depth = x.Bottom;
        }

        // It is paused: what it needs beside the stack counts from now on, whether another one takes its place or not.
        void Hold(Execution x)
        {
            long bytes = 200 + (top - x.At) * 8L + (depth - x.Bottom) * 12L;
#if !WASM_NO_SIMD
            if (high != null)
                bytes += (top - x.At) * 8L;
#endif
            if (bytes <= x.Held)
                return;
            Charge(bytes - x.Held, "a paused call");
            x.Held = bytes;
        }

        internal bool Go(Execution x, long steps)
        {
            if (x.IsDone)
            {
                if (x.Results == null)
                    Fail.State("the call ended with an exception, or was stopped");
                return true;
            }
            if (nesting > 0)
                Fail.State("a C# function that a module called cannot go on with another call");
            if (x.IsWaiting)
                return false;
#if WASM_COMPONENTS
            if (x.Runs)
                Fail.State("the call runs already");
#endif
            OnThread thread = Here();
            Function f = x.Function;
            bool stays = false,
                begins = x.At < 0;
            int moved = MakeRoom(x);
            if (begins)
            {
                Refuel();
                Check(f, x.Arguments);
                x.At = top;
                x.Bottom = depth;
                x.Below = paused;
                paused = x;
                x.Before = standing;
                if (standing != null)
                    standing.Behind = x;
                standing = x;
            }
            Fuel = Ints.Max(0, Ints.Min(steps, MostFuel));
            reserve = Ints.Min(limits.Fuel, MostFuel);
            nesting = 1;
            running = x;
#if WASM_COMPONENTS
            x.Runs = true;
#endif
#if !WASM_NO_TRACES
            where = 0;
#endif
#if WASM_COMPILED
            room = Room();
#endif
            var visit = new Visit();
            Store from = Come(thread, ref visit, true);
            // Moving takes about as long as a step for some registers.
            x.Given = Fuel + reserve + (moved >> 3);
            try
            {
                bool isDone = GoesOn(x, begins);
                stays = !isDone;
                return isDone;
            }
#if !WASM_NO_TRACES
            catch (WasmTrap e) when (Note(e, x.Bottom, true))
            {
                throw;
            }
#endif
            catch (Exception e) when ((!inHost || e is OutOfMemoryException) && !(e is WasmTrap))
            {
                WasmTrap trap = Converted(e, true);
#if !WASM_NO_TRACES
                Note(trap, x.Bottom, true);
#endif
                throw trap;
            }
            finally
            {
                x.Used += x.Given - reserve - Fuel;
#if WASM_COMPONENTS
                x.Runs = false;
#endif
                nesting = 0;
                running = null;
                inHost = false;
                GoBack(thread, from, ref visit);
                if (!stays)
                    Leave(x);
            }
        }

        // What Go does between its preparations and the end, and whether x is done. In a method of its own, because in a try clang gives each check of C# a jump and an entry of its own.
        bool GoesOn(Execution x, bool begins)
        {
            Function f = x.Function;
            for (; ; )
            {
                if (x.Waits != null)
                {
                    if (x.IsWaiting)
                    {
                        Hold(x);
                        return false;
                    }
                    Pending p = x.Waits;
                    x.Waits = null;
                    Give(p, x.At);
                }
                if (begins)
                {
                    begins = false;
                    if (f.Host != null)
                        CallHost(f, x.At, null);
                    else
                        Turns(f, x.At);
                }
                else if (depth > x.Bottom)
                {
                    depth--;
                    Fuel++;
                    GoOn(f, x.At, x.Bottom);
                    Further(x.At, x.Bottom);
                }
                if (x.Waits != null)
                    continue;
                if (depth > x.Bottom)
                {
                    Hold(x);
                    return false;
                }
                int count = f.Type.Results.Length;
#if !WASM_NO_SIMD
                foreach (var one in f.Type.Results)
                    if (one == Type.V128)
                        count++;
#endif
                var results = new long[count];
                Results(f, x.At, results);
                x.results = results;
                return true;
            }
        }

        // The results of C# that a call or a stack did not take yet, for the collectors: other calls may come before it goes on. An empty list where there are none, and null after the last.
        long[] ResultsOf(int i)
        {
            Pending p;
#if !WASM_NO_STACKS
            if (i < stackCount)
                p = stacks[i].Waits;
            else
#endif
            {
#if !WASM_NO_STACKS
                i -= stackCount;
#endif
                Execution x = i < apartCount ? apart[i] : paused;
                for (i -= apartCount; i > 0; i--)
                    x = x.Below;
                if (x == null)
                    return null;
                p = x.Waits;
            }
            return p?.Results ?? NoResults;
        }

        static readonly long[] NoResults = new long[0];

        // Puts the results where the function that waits wants them. at: the first register of what waited.
        void Give(Pending p, int at)
        {
            at += p.At;
            Array.Copy(p.Results, 0, Stack, at, p.Results.Length);
            if (p.Loose)
                Strict(p.Type, at);
#if !WASM_NO_FUNCTION_REFERENCES
            Admit(p.Type, at);
#endif
        }

        void Leave(Execution x)
        {
#if !WASM_NO_STACKS
            Lost(frames, x.Bottom * 3, depth * 3, Stack, 0);
#endif
            Free(x);
            Forget(x);
        }

        void Forget(Execution x)
        {
            taken -= x.Held;
            x.Held = 0;
            x.Registers = x.High = null;
            x.Frames = null;
            x.Waits?.End();
            x.Waits = null;
            x.isDone = true;
            if (standing == x)
                standing = x.Before;
            if (x.Behind != null)
                x.Behind.Before = x.Before;
            if (x.Before != null)
                x.Before.Behind = x.Behind;
            x.Before = x.Behind = null;
            AtRest();
        }

        internal void Stop(Execution x)
        {
            if (x.IsDone)
                return;
            // One that does not lie on the stack can go at any time.
            if (x.At >= 0 && x.Apart < 0)
            {
#if WASM_COMPONENTS
                if (nesting > 0 || x.Runs)
#else
                if (nesting > 0)
#endif
                    Fail.State("a module of the store is running");
                Leave(x);
                return;
            }
            if (x.Apart >= 0)
            {
#if !WASM_NO_STACKS
                Lost(x.Frames, 0, x.Calls, x.Registers, x.At);
#endif
                Together(x);
            }
            Forget(x);
        }
    }
}
#endif
