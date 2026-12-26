#if !WASM_NO_PAUSE
using System;
using System.Diagnostics;

namespace WasmCore
{
    /// <summary>
    /// A call that can stop in the middle and go on later, such as in the next frame: <see cref="Function.Begin"/> makes it, <see cref="Run"/> goes on with it. It needs no thread.
    /// It stops when the steps of a <see cref="Run"/> are used up, or when a C# function says with <see cref="Call.Wait"/> that its result comes later.
    /// While it is paused, other calls into the store run as always. One that began later and is paused too has to end before this one goes on: until then <see cref="Run"/> does nothing.
    /// </summary>
    public sealed class Execution
    {
        internal readonly Function Function;
        internal readonly long[] Arguments;

        // Its first register, and how many calls were open before it. What belongs to it stays where it is while it is paused.
        internal int At = -1,
            Bottom;

        // The paused one that began before it.
        internal Execution Below;
        internal Pending Waits;
#if !WASM_NO_TRACES
        // The steps of the slices that are over, and what this one may take.
        internal long Used,
            Given;
#endif

        // Lets its paused functions go on.
        internal Function On;

        internal Execution(Function function, long[] arguments)
        {
            Function = function;
            Arguments = arguments;
        }

        /// <summary>Whether it came to its end, by itself, with an exception, or by <see cref="Stop"/>.</summary>
        public bool IsDone { get; internal set; }

        /// <summary>Whether a C# function has not given its result yet. <see cref="Run"/> does nothing then.</summary>
        public bool IsWaiting
        {
            get {
#if WASM_ATOMICS
                Function.Store.Look(Waits);
#endif
                return Waits != null && Waits.Results == null; }
        }

        /// <summary>All results, when the function came to its end. Null before, and after an exception.</summary>
        public long[] Results { get; internal set; }

        /// <summary>The first result, or 0.</summary>
        public long Result
        {
            get { return Results != null && Results.Length > 0 ? Results[0] : 0; }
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
                if (IsWaiting || Function.Store.IsBelow(this) || watch.Elapsed.TotalMilliseconds >= milliseconds)
                    return false;
            return true;
        }

        /// <summary>Gives it up, and those that began after it and are paused. The memory of the module stays as it is, in the middle of what it did: a saved state or a new instance is the way to go on.</summary>
        public void Stop()
        {
            Function.Store.Stop(this);
        }
    }

    /// <summary>The result of a C# function that comes later: see <see cref="Call.Wait"/>.</summary>
    public sealed class Pending
    {
        internal readonly FuncType Type;
        internal readonly int At;

        // Of a function without a signature, see Function.
        internal bool Loose;

#if WASM_ATOMICS
        // Of memory.atomic.wait: where it waits, and until when.
        internal Memory Memory;
        internal long Place,
            Until;
#endif

        // Another thread may give them.
        internal volatile long[] Results;

        internal Pending(FuncType type, int at)
        {
            Type = type;
            At = at;
        }

        /// <summary>Gives the results, one for each that the signature names. The module goes on in the next <see cref="Execution.Run"/>, not here. May come from another thread.</summary>
        public void Done(params long[] results)
        {
            if (results.Length != Type.Results.Length)
                throw new ArgumentException(
                    "the function gives " + Type.Results.Length + " results and got " + results.Length
                );
            if (Results != null)
                throw new InvalidOperationException("the results are there already");
            Results = results;
        }
    }

    partial class Store
    {
        // The call that runs and may stop, and the last one that is paused.
        Execution running,
            paused;

        // Steps for what cannot stop.
        long reserve;

        // Whether the code that runs now may stop: no C# function stands between it and Go.
#if WASM_COMPILED
        bool CanStop
        {
            get { return nesting == 1 && running != null && compiled == 0; }
        }
#else
        bool CanStop
        {
            get { return nesting == 1 && running != null; }
        }
#endif

        // After a call inside that had all the fuel of a call: what is left of the slice, and the rest for the next one.
        void Keep(long slice, long all)
        {
            long left = Math.Min(Fuel, Math.Max(0, slice - (all - Fuel)));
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
            return running.Waits = running.Waits ?? new Pending(type, at);
        }

        void Pause(Function f, int pc, int fp)
        {
            int r = depth++ * 3;
            frames[r] = f.Address;
            frames[r + 1] = pc;
            frames[r + 2] = fp;
            top = fp + f.Frame;
            // As whoever leaves the main loop.
            Fuel -= pc;
        }

        // The arguments stand above what is used, where the call begins.
        internal void Check(Function f, long[] arguments)
        {
            if (depth > limits.Depth)
                Fail.Limit("call stack exhausted");
            Arguments(f, arguments, top);
        }

        // Whether a call that began later is paused too, and has to end first.
        internal bool IsBelow(Execution x)
        {
            return x.At >= 0 && x != paused;
        }

        internal bool Go(Execution x, long steps)
        {
            if (x.IsDone)
            {
                if (x.Results == null)
                    throw new InvalidOperationException("the call ended with an exception, or was stopped");
                return true;
            }
            if (nesting > 0)
                throw new InvalidOperationException(
                    "a C# function that a module called cannot go on with another call"
                );
            if (x.IsWaiting || IsBelow(x))
                return false;
            Function f = x.Function;
            bool stays = false,
                begins = x.At < 0;
            if (begins)
            {
                Refuel();
                Check(f, x.Arguments);
                x.At = top;
                x.Bottom = depth;
                x.Below = paused;
                paused = x;
            }
            Fuel = Math.Max(0, Math.Min(steps, MostFuel));
            reserve = Math.Min(limits.Fuel, MostFuel);
            nesting = 1;
            running = x;
#if !WASM_NO_TRACES
            x.Given = Fuel + reserve;
            where = 0;
#endif
#if WASM_COMPILED
            room = Room();
#endif
            try
            {
                for (; ; )
                {
                    if (x.Waits != null)
                    {
                        if (x.IsWaiting)
                        {
                            stays = true;
                            return false;
                        }
                        Pending p = x.Waits;
                        Array.Copy(p.Results, 0, Stack, p.At, p.Results.Length);
                        x.Waits = null;
                        if (p.Loose)
                            Strict(p.Type, p.At);
#if !WASM_NO_FUNCTION_REFERENCES
                        Admit(p.Type, p.At);
#endif
                    }
                    if (begins)
                    {
                        begins = false;
                        if (f.Host != null)
                            CallHost(f, x.At, null);
                        else
                            Run(f, x.At);
                    }
                    else if (depth > x.Bottom)
                    {
                        depth--;
                        Fuel++;
                        Run(x.On = x.On ?? new Function(this, f.Home, f.Type), x.At);
                    }
                    if (x.Waits != null)
                        continue;
                    if (depth > x.Bottom)
                    {
                        stays = true;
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
                    x.Results = results;
                    return true;
                }
            }
            catch (WasmTrap e) when (Note(e, x.Bottom, true))
            {
                throw;
            }
            catch (Exception e) when (!inHost && !(e is WasmTrap))
            {
                WasmTrap trap = Converted(e, true);
                Note(trap, x.Bottom, true);
                throw trap;
            }
            finally
            {
#if !WASM_NO_TRACES
                x.Used += x.Given - reserve - Fuel;
#endif
                nesting = 0;
                running = null;
                inHost = false;
                if (!stays)
                    Leave(x);
            }
        }

        void Leave(Execution x)
        {
            paused = x.Below;
            top = x.At;
            depth = x.Bottom;
            x.Waits = null;
            x.IsDone = true;
        }

        internal void Stop(Execution x)
        {
            if (x.IsDone)
                return;
            if (nesting > 0)
                throw new InvalidOperationException("a module of the store is running");
            if (x.At >= 0)
                while (paused != x)
                    Leave(paused);
            if (x.At >= 0)
                Leave(x);
            x.IsDone = true;
        }
    }
}
#endif
