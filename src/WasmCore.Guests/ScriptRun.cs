#if WASM_GUESTS && !WASM_NO_GUEST_SCRIPTS && !WASM_NO_PAUSE
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.ExceptionServices;
using WasmCore.Generated;
using AnyTask = System.Threading.Tasks.Task;

namespace WasmCore
{
    /// <summary>The start of an engine, a script or a call that takes some milliseconds of each frame until it is done: <see cref="ScriptHost.Begin(string, string)"/>.</summary>
    public sealed class ScriptRun
    {
        internal readonly ScriptHost Host;

        // guest_start, guest_run, guest_call, or guest_done for an answer.
        internal readonly Function Function;

        // Writes for the engine what it needs, when it is its turn.
        internal readonly Func<long[]> Arguments;

        // Null until then.
        internal Execution Call;
        internal object Gives;

        internal ScriptRun(ScriptHost host, Function function, Func<long[]> arguments)
        {
            Host = host;
            Function = function;
            Arguments = arguments;
        }

        /// <summary>Whether it came to its end, by itself, with an error, or by <see cref="Stop"/>.</summary>
        public bool IsDone { get; internal set; }

        /// <summary>What went wrong, or null. <see cref="ScriptHost.Failed"/> hears it too, as of a script behind an await.</summary>
        public ScriptError Error { get; internal set; }

        /// <summary>What <see cref="ScriptHost.Run"/> or <see cref="ScriptHost.Call"/> would have given, and null for the start of an engine.</summary>
        /// <exception cref="ScriptError">It ended with this <see cref="Error"/>.</exception>
        public object Result
        {
            get
            {
                if (Error != null)
                    throw Error;
                if (!IsDone)
                    Fail.State("the script is not done yet: look at IsDone, or use Ended");
                return Gives;
            }
        }

        /// <summary>Comes once, when it is done, also with an error. What you <see cref="ScriptHost.Run"/>, <see cref="ScriptHost.Call"/> or <see cref="ScriptHost.Remember"/> in it comes right behind this one, before the next of the row.</summary>
        public event Action<ScriptRun> Ended;

        internal void End()
        {
            Ended?.Invoke(this);
        }

        /// <summary>Goes on for about so many milliseconds now, with those in front of it first, and says whether it is done. <see cref="GuestHost.Update"/> does it by itself in each frame, see <see cref="ScriptHost.MillisecondsPerFrame"/>.</summary>
        public bool RunFor(double milliseconds)
        {
            Host.GoOn(milliseconds, 20000, this);
            return IsDone;
        }

        /// <summary>As <see cref="RunFor"/>, for about so many steps, which are the same on each device.</summary>
        public bool Run(long steps)
        {
            Host.GoOn(0, steps, this);
            return IsDone;
        }

        /// <summary>Gives it up. One that has begun was in the middle of its work, so the engine goes back to <see cref="ScriptHost.Remember"/>, as after a limit.</summary>
        public void Stop()
        {
            Host.Stop(this);
        }
    }

    public sealed partial class ScriptHost
    {
        // Who has begun is the first. Nothing else enters the engine until it is done: it has one heap and one stack, and stands anywhere in its work.
        readonly List<ScriptRun> row = new List<ScriptRun>();

        /// <summary>How long <see cref="GuestHost.Update"/> goes on with what <see cref="Begin(string, string)"/> and the others began. One step can take longer, when the engine calls a large function for the first time: some milliseconds on a cheap phone.</summary>
        public double MillisecondsPerFrame = 2;

        /// <summary>As <see cref="First"/>, over many frames. What you begin or run after it comes after it.</summary>
        public ScriptRun Begin(Instance instance)
        {
            Take(instance);
            // Until it has started, as in First.
            isStopped = true;
            return Add(start = Of(instance, "guest_start", "iii:i"), Beginnings);
        }

        /// <summary>As <see cref="Run"/>, over many frames: some milliseconds in each <see cref="GuestHost.Update"/>. What is begun stands in a row, and <see cref="Run"/>, <see cref="Call"/> and <see cref="Remember"/> end all of it first. So the order is the same on each device. Answers wait until the script that has begun is done.
        /// All its frames together have the steps of one call, <see cref="Limits.Fuel"/>. What it does behind an await is done over many frames too.</summary>
        public ScriptRun Begin(string code, string name = "script")
        {
            code = Plain(code);
            return Add(run, () => Questioned(name, code, null));
        }

        /// <summary>As <see cref="Call"/>, over many frames: see <see cref="Begin(string, string)"/>.</summary>
        public ScriptRun BeginCall(string function, params object[] arguments)
        {
            Fail.IfNull(function, nameof(function));
            arguments = List(arguments);
            return Add(call, () => Questioned(function, null, arguments));
        }

        // guest_start of the engine that Begin got.
        Function start;

        ScriptRun Add(Function function, Func<long[]> arguments)
        {
            Started();
            var one = new ScriptRun(this, function, arguments);
            row.Add(one);
            return one;
        }

        // Whether one stands in the middle of its work.
        bool Stands
        {
            get { return row.Count > 0 && row[0].Call != null; }
        }

        internal override bool Holds
        {
            get { return row.Count > 0 && row[0].Function == done; }
        }

        internal override void Further(long until)
        {
            // Without garbage in most frames.
            if (row.Count == 0)
                return;
            var watch = Stopwatch.StartNew();
            while (Holds && depth == 0)
            {
                GoOn(MillisecondsPerFrame - watch.Elapsed.TotalMilliseconds, 20000, row[0]);
                if (Stands || watch.Elapsed.TotalMilliseconds >= MillisecondsPerFrame)
                    return;
                // The next answer comes in front of what waits for its turn, and what an error did is remembered before.
                Back();
                Answers(until);
            }
            GoOn(MillisecondsPerFrame - watch.Elapsed.TotalMilliseconds, 20000, null);
        }

        // An answer for a script that Begin has begun. Nothing comes between here and its turn, or a stop could lose it.
        void Comes(int number, AnyTask task, Action<Packed, AnyTask> end)
        {
            row.Insert(0, new ScriptRun(this, done, () => Given(number, task, end)));
        }

        // Above 0 while somebody hears of an end.
        int ends;

        // Before a script that runs at once. In Ended it comes right behind that one, for the next of the row has not begun.
        void EndRow()
        {
            if (ends > 0 && !Stands)
                return;
            while (row.Count > 0)
            {
                ScriptRun first = row[0];
                GoOn(double.MaxValue, 20000, first);
                if (row.Count > 0 && row[0] == first)
                    Fail.State(
                        "a script that Begin has begun cannot go on before another call of its store has ended; give scripts a store of their own"
                    );
            }
        }

        // steps: between two looks at the clock, some hundredths of a millisecond.
        internal void GoOn(double milliseconds, long steps, ScriptRun until)
        {
            // A method of the game that a script called.
            if (depth > 0)
                return;
            var watch = Stopwatch.StartNew();
            while (row.Count > 0 && (until == null || !until.IsDone))
            {
                ScriptRun one = row[0];
                ScriptError error = null;
                Back();
                if (one.Call == null)
                    late = null;
                depth = 1;
                try
                {
                    if (!GoesOn(one, milliseconds, steps, watch))
                    {
                        // What the engine did not fetch of an answer stays for it.
                        depth = 0;
                        return;
                    }
                }
                catch (WasmTrap e)
                {
                    error = Stopped(e) as ScriptError;
                }
                // Also an argument of the game that no script can get.
                catch (Exception e)
                {
                    error = e as ScriptError ?? new ScriptError(e.Message, "", e);
                    packed.Clear();
                }
                End();
                row.RemoveAt(0);
                Over(one, error, true);
                if (watch.Elapsed.TotalMilliseconds >= milliseconds)
                    return;
            }
        }

        // Whether it is done.
        bool GoesOn(ScriptRun one, double milliseconds, long steps, Stopwatch watch)
        {
            Store store = engine.Store;
            if (one.Call == null)
            {
                if (!store.IsOpen)
                    return false;
                if (one.Function != start)
                    Right();
                last = null;
                one.Call = one.Function.Begin(one.Arguments());
#if WASM_COMPILED
                one.Call.InSteps = true;
#endif
            }
            // As Execution.RunFor, and with the limit of a call for all frames together.
            while (!one.Call.Run(steps))
            {
                if (one.Call.Steps >= store.MostSteps)
                {
                    one.Call.Stop();
                    Fail.Limit(Fail.NoFuel);
                }
                if (one.Call.IsWaiting || watch.Elapsed.TotalMilliseconds >= milliseconds)
                    return false;
            }
            if (one.Function == start)
                Began(one.Call.Result);
            else if (one.Function != done)
                one.Gives = Answer((int)one.Call.Result);
            return true;
        }

        // The engine is at rest, and the next one can begin, also out of these events.
        void Over(ScriptRun one, ScriptError error, bool tells)
        {
            one.Error = error;
            one.IsDone = true;
            Exception e;
            ends++;
            try
            {
                if (error != null && tells)
                    Tell(null, error);
                e = late;
                late = null;
                one.End();
            }
            finally
            {
                ends--;
            }
            if (e != null)
                ExceptionDispatchInfo.Capture(e).Throw();
        }

        internal void Stop(ScriptRun one)
        {
            if (one.IsDone)
                return;
            if (depth > 0)
                Fail.State(
                    "a script cannot be stopped by a method of the game that it called: throw an exception there"
                );
            ScriptError error = null;
            if (one.Call != null)
            {
                one.Call.Stop();
                depth = 1;
                error = (ScriptError)Stopped(new WasmTrap(TrapKind.Limit, "the game gave it up"));
                End();
            }
            row.Remove(one);
            Over(one, error ?? new ScriptError("the game gave it up"), false);
        }
    }
}
#endif
