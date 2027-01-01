using System;
using System.Collections.Generic;
using PocketWasm;

#nullable disable
#if UNITY_5_3_OR_NEWER
// Without these lines a WebGL build does not check arrays. The attribute is in Runtime/Checks.cs of the package, src/PocketWasm/Checks.cs here: copy that file too, once.
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, true)]
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, true)]
#endif

namespace PocketWasm.Scripts
{
    /// <summary>An error of a script that it did not catch, such as a TypeError or its own throw. The script can go on. A <see cref="WasmTrap"/> is the other case: a limit or a fault, after which it cannot.</summary>
    public sealed class ScriptException : Exception
    {
        /// <summary>The class of the error in the script.</summary>
        public readonly string Name;

        /// <summary>The line of the script that ran: "42", or "1:42" for a line of the second file. Null when the script does not say it: build.mjs --fast.</summary>
        public readonly string Place;

        /// <summary>The function of the game whose error it is, or null.</summary>
        public readonly string Refused;

        public ScriptException(string name, string message, string place = null, string refused = null)
            : base(message)
        {
            Name = name;
            Place = place;
            Refused = refused;
        }

        /// <summary>What a game can send home: the class, the line, and which function of the game refused. Not the message, for a script can write the name of a player into it.</summary>
        public string Report()
        {
            // A script can give its own class any name.
            string known = Array.IndexOf(names, Name) >= 0 ? Name : "an error of its own";
            return "error: "
                + known
                + (Place == null ? "" : "\nline: " + Place)
                + (Refused == null ? "" : "\ncall: " + Refused);
        }

        static readonly string[] names =
        {
            "Error",
            "TypeError",
            "RangeError",
            "SyntaxError",
            "ReferenceError",
            "URIError",
            "EvalError",
        };
    }

    /// <summary>A script that tools/scripts made into a module, and the functions of the game that it can call. For one thread at a time.
    /// Values are null, bool, double, string and byte[]; what game.d.ts calls a list or an object is a string with JSON.</summary>
    public abstract class Script
    {
        sealed class Timer
        {
            public double Id,
                Due;
        }

        // What stands for undefined: a function of the game threw.
        protected static readonly object Undefined = new object();

        readonly Dictionary<string, Func<object[], object>> game;
        readonly List<Timer> timers = new List<Timer>();
        string error,
            refused;
        ScriptException failed;

        // Questions of a script get numbers that begin somewhere else each time: an answer for the one before must not fit this one. Below 2^53, so that a double holds them.
        readonly double first = ((uint)Guid.NewGuid().GetHashCode() & 0xFFFFFFF) * 1048576.0 + 1;

        /// <summary>Gets what console.log writes: log, warn or error, and the line.</summary>
        public Action<string, string> Log;

        /// <summary>Gets errors that no caller sees, such as one after an await. Without it, the call in which they happen throws them.</summary>
        public Action<ScriptException> Unhandled;

        /// <summary>The time for Date, in milliseconds since 1970. Give the time of your server when an event depends on it. Without it, the clock of the device.</summary>
        public Func<double> Clock;

        /// <summary>What Math.random begins with. Set it before <see cref="Start"/>, and a script with the same Seed, <see cref="Clock"/>, calls and answers does the same again, on a server too. Without it, others each time.</summary>
        public int? Seed;

        /// <summary>How many timers can run in one <see cref="Advance"/>. The others wait for the next one, as they do when the first ones took the steps of a whole call.</summary>
        public int TimersAtOnce = 1000;

        /// <summary>How many timers can wait.</summary>
        public int TimersWaiting = 10000;

        /// <summary>The milliseconds that <see cref="Advance"/> got so far.</summary>
        public double Time { get; private set; }

        protected Script(Dictionary<string, Func<object[], object>> game)
        {
            this.game = game ?? throw new ArgumentNullException(nameof(game));
        }

        bool started;

        /// <summary>Runs the code at the top of the script, once. The first call does it by itself; do it yourself when the script has its <see cref="Log"/> and <see cref="Clock"/>, and when the functions of the game know the script.</summary>
        /// <exception cref="WasmTrap">The script reached a limit or broke.</exception>
        public void Start()
        {
            if (started)
                return;
            started = true;
            RunTop();
        }

        protected virtual void RunTop() { }

        /// <summary>Calls a function that the script exports. That of an async function returns null at its first await.</summary>
        /// <exception cref="ScriptException">The script threw.</exception>
        /// <exception cref="WasmTrap">The script reached a limit or broke. Take a new one.</exception>
        public object Call(string name, params object[] arguments)
        {
            Start();
            return Settled(Run(name, arguments));
        }

        object Settled(object r)
        {
            ScriptException e = failed;
            failed = null;
            if (e == null)
                return r;
            if (r == Undefined || Unhandled == null)
                throw e;
            Unhandled(e);
            return r;
        }

        /// <summary>Gives the answer that a script waits for. The id is the last argument that the function of the game got where game.d.ts says Promise, or the one in the place of a callback.</summary>
        public void Answer(object id, object value = null)
        {
#if !WASM_NO_PAUSE
            if (id is Question one)
            {
                // One that was answered, or of another script.
                if (one != Asked)
                    return;
                Resume(value);
                if (failed != null)
                    Settled(Unhandled == null ? Undefined : null);
                return;
            }
#endif
            Call("$answer", id, value);
        }

#if !WASM_NO_PAUSE
        /// <summary>The script stands still for an answer, and there is none: it gets an Error with this message in that line, as when the function of the game throws. id: what <see cref="Wait"/> returned.</summary>
        public void Refuse(object id, string message)
        {
            error = message;
            refused = null;
            Answer(id, Undefined);
        }

        sealed class Question { }

        // What the script stands still for.
        protected object Asked;

        /// <summary>Whether the script stands still in the middle of a call, until <see cref="Answer"/>. Other calls and timers run meanwhile; a promise goes on after it.</summary>
        public bool IsWaiting
        {
            get { return Asked != null; }
        }

        // Whether the script can stand still where it is now.
        protected virtual bool CanWait
        {
            get { return false; }
        }

        protected virtual void Resume(object value) { }

        /// <summary>For a function of the game whose answer comes later, but which game.d.ts shows as a plain one: <c>return script.Wait()</c>, and give what it returned to <see cref="Answer"/> as the id. The script stands still in that line, and the call that brought it there gives null.
        /// Call it before you show a dialog: where the script cannot wait it throws, and the script gets an Error.</summary>
        public object Wait()
        {
            if (!CanWait)
                throw new InvalidOperationException(
                    "the script cannot wait here: it waits already, or this is the top of the script, or MayWait is off, or a function of the game called it"
                );
            return Asked = new Question();
        }
#endif

        /// <summary>Whether the script reached a limit or broke. It is of no use any more.</summary>
        public bool IsBroken { get; protected set; }

        /// <summary>The steps that the script took so far, about one for each instruction: the price of an event, the same on each device. All that its module does counts, also around a call, and a call that ended at a limit.</summary>
        public long Steps { get; protected set; }

        // Work: what Host did for it since somebody asked, for which it has to pay.
        protected long Work;

        /// <summary>The steps that one call may take.</summary>
        public virtual long MaxSteps
        {
            get { return long.MaxValue; }
        }

        /// <summary>Where <see cref="Steps"/> has to end: a call gets no more than what is left up to there. For who runs scripts of strangers and has so many steps for all together.</summary>
        public long MostSteps = long.MaxValue;

        /// <summary>The steps that it took to make the script, with something for what C# made. They are not among <see cref="Steps"/>. For who makes a new script again and again for somebody else.</summary>
        public long StepsToMake { get; protected set; }

        /// <summary>The module of a script, and the one way into it: nobody outside of this class can call one of its functions. So whatever a module does is among <see cref="Steps"/>, and no function of it gets more steps than its call has left.</summary>
        protected sealed class Inside
        {
            readonly Script script;
            readonly Instance wasm;
            readonly Limits given,
                limits;

            // Steps when the call of the game began that runs now.
            long begun;

            // letters: how many C# made for the types of the imports. The module says it in the name of each, and ten thousand with 999 arguments are ten million.
            public Inside(Script script, Module module, Imports imports, Limits limits, long letters)
            {
                this.script = script;
                given = limits;
                // One of its own: what is left of a call goes into it, and a game can give the same limits to many scripts.
                this.limits = new Limits
                {
                    Fuel = limits.Fuel,
                    Bytes = limits.Bytes,
                    Registers = limits.Registers,
                    Depth = limits.Depth,
                    Nesting = limits.Nesting,
                    NativeStack = limits.NativeStack,
                };
                var store = new Store(this.limits);
                wasm = new Instance(module, imports, store);
                // No compiler of tools/scripts makes a start function. One of somebody else counts here too.
                long memory = wasm.Memory == null ? 0 : wasm.Memory.Size;
                script.StepsToMake = limits.Fuel - store.Fuel + (store.BytesUsed - memory) / 2 + memory / 64 + letters;
            }

            public long MaxSteps
            {
                get { return given.Fuel; }
            }

            public Memory Memory
            {
                get { return wasm.Memory ?? throw Strange("it has no memory"); }
            }

            public Global Global(string name)
            {
                return wasm.Export(name) as Global;
            }

            public bool WarmUp(double milliseconds)
            {
                // Translating a function takes steps of its own.
                limits.Fuel = given.Fuel;
                return wasm.WarmUp(milliseconds);
            }

            /// <summary>A function that the module exports, or null.</summary>
            public Entry Find(string name)
            {
                return wasm.Export(name) is Function f ? new Entry(this, f) : null;
            }

            /// <summary>The game calls: all up to the next time share the steps of one call. What a function of the game calls shares those of the script that called it.</summary>
            public void Begin()
            {
                if (!wasm.Store.IsBusy)
                    begun = script.Steps;
            }

            long Left
            {
                get
                {
                    return Math.Max(0, Math.Min(given.Fuel - (script.Steps - begun), script.MostSteps - script.Steps));
                }
            }

            /// <summary>Takes steps for work of C# whose size the script chose, before it is done.</summary>
            public void Spend(long steps)
            {
                if (wasm.Store.IsBusy)
                {
                    wasm.Store.Spend(steps);
                    return;
                }
                bool enough = steps <= Left;
                script.Steps += enough ? steps : Left;
                if (!enough)
                    throw Enough();
            }

            static WasmTrap Enough()
            {
                return new WasmTrap(TrapKind.Limit, "out of fuel: the script took too many steps");
            }

            // Every call goes through here. One inside of another takes the steps of that one, which counts both.
            long Call(Function f, long most, long[] arguments)
            {
                Store store = wasm.Store;
                if (store.IsBusy)
                    return f.Call(arguments);
                limits.Fuel = most;
                try
                {
                    return f.Call(arguments);
                }
                finally
                {
                    script.Steps += most - Math.Max(0, Math.Min(most, store.Fuel));
                }
            }

            /// <summary>A function of the module.</summary>
            public sealed class Entry
            {
                readonly Inside module;
                readonly Function f;
                public readonly string Signature;

                public Entry(Inside module, Function f)
                {
                    this.module = module;
                    this.f = f;
                    Signature = f.Signature;
                }

                public long Call(params long[] arguments)
                {
                    return module.Call(f, module.Left, arguments);
                }

                /// <summary>For one that looks something up, also when the script has no steps any more.</summary>
                public long Ask()
                {
                    return module.Call(f, 1000, new long[0]);
                }

#if !WASM_NO_PAUSE
                public Slow Begin(params long[] arguments)
                {
                    return new Slow(module, f.Begin(arguments));
                }
#endif
            }

#if !WASM_NO_PAUSE
            /// <summary>A call that can stand still.</summary>
            public sealed class Slow
            {
                readonly Inside module;
                readonly Execution x;

                public Slow(Inside module, Execution x)
                {
                    this.module = module;
                    this.x = x;
                }

                public long Result
                {
                    get { return x.Result; }
                }

                /// <summary>Goes on until it is done, or false when it waits for an answer.</summary>
                public bool Run()
                {
                    long before = x.Steps,
                        left = module.Left;
                    // What cannot stop would take these on top.
                    module.limits.Fuel = 0;
                    try
                    {
                        if (x.Run(left))
                            return true;
                    }
                    finally
                    {
                        module.script.Steps += Math.Max(0, x.Steps - before);
                    }
                    if (x.IsWaiting)
                        return false;
                    x.Stop();
                    throw Enough();
                }
            }
#endif
        }

        /// <summary>Lets time pass for setTimeout and setInterval. Call it in each frame or each second, with 0 while the game stands still.</summary>
        /// <param name="spent">Steps that this frame has taken already, such as for answers: the timers get the rest of those of one call.</param>
        /// <exception cref="ScriptException">A timer threw, and there is no <see cref="Unhandled"/>. The others have run all the same.</exception>
        public void Advance(double milliseconds, long spent = 0)
        {
            Start();
            double end = Time + milliseconds;
            long steps = Steps - spent;
            ScriptException thrown = null;
            try
            {
                for (int count = 0; count < TimersAtOnce && Steps - steps < MaxSteps; count++)
                {
                    Timer next = null;
                    foreach (Timer one in timers)
                        if (one.Due <= end && (next == null || one.Due < next.Due))
                            next = one;
                    if (next == null)
                        break;
                    // To look for it, and for the way to it and back.
                    Steps += 100 + timers.Count;
                    timers.Remove(next);
                    Time = Math.Max(Time, next.Due);
                    Run("$answer", new object[] { next.Id, null });
                    ScriptException e = failed;
                    failed = null;
                    if (e == null)
                        continue;
                    if (Unhandled != null)
                        Unhandled(e);
                    else
                        thrown = thrown ?? e;
                }
            }
            finally
            {
                Time = end;
            }
            if (thrown != null)
                throw thrown;
        }

        // A note of lines.mjs: 100000 for each file before it, and the line.
        protected static string PlaceOf(double note)
        {
            if (!(note >= 1 && note < 1e9) || note % 100000 == 0)
                return null;
            int file = (int)note / 100000,
                line = (int)note % 100000;
            return file == 0 ? line + "" : file + ":" + line;
        }

        /// <summary>The line where a script broke, as in <see cref="ScriptException.Place"/>, or null.</summary>
        public virtual string Place
        {
            get { return null; }
        }

        /// <summary>What a game can send home of an exception of this script: what it was, the line, the steps so far, and for a trap the calls. Nothing that the script worked with, so also no message but that of a limit.</summary>
        public string Report(Exception e)
        {
            string r = e is ScriptException thrown
                ? thrown.Report()
                : "error: "
                    + (
                        e is WasmTrap t ? t.Kind + (t.Kind == TrapKind.Limit ? ", " + t.Message : "") : e.GetType().Name
                    );
            string place = e is ScriptException ? null : Place;
            if (place != null)
                r += "\nline: " + place;
            r += "\nsteps: " + Steps;
#if !WASM_NO_TRACES
            if (e is WasmTrap trap && trap.Calls != "")
                r += "\n" + trap.Calls.TrimEnd();
#endif
            return r;
        }

        /// <summary>Translates functions before their first call, for some milliseconds, and says whether all are done. The module keeps what it made, so a script that a loading thread makes and prepares, and that nobody ever starts, shortens the start of the next one with the same <see cref="Module"/>.</summary>
        public abstract bool WarmUp(double milliseconds = double.MaxValue);

        /// <summary>Whether the script exports a function with this name.</summary>
        public abstract bool Has(string name);

        /// <summary>How many arguments an exported function takes at most: <see cref="Call"/> refuses more.</summary>
        public virtual int Takes(string name)
        {
            return int.MaxValue;
        }

        /// <summary>Runs an export of the module.</summary>
        protected abstract object Run(string name, object[] arguments);

        // What a module says that no compiler of tools/scripts makes.
        protected static WasmTrap Strange(string what)
        {
            return new WasmTrap(TrapKind.Unlinkable, "no script of tools/scripts: " + what);
        }

        // An import has the name of a function, a mark, and how many arguments it takes. Says at the start what is missing or wrong, and not in the middle of an event.
        protected string Check(string import, char mark, out int count)
        {
            int end = import.LastIndexOf(mark);
            count = 0;
            for (int i = end + 1; i < import.Length; i++)
                count = import[i] >= '0' && import[i] <= '9' && count < 1000 ? count * 10 + import[i] - '0' : 1000;
            if (end < 1 || end == import.Length - 1 || count >= 1000)
                throw Strange("it imports " + (import.Length > 100 ? import.Substring(0, 100) : import));
            string function = import.Substring(0, end);
            // Those of the glue. Where $ is not allowed, a _ stands for it.
            if (mark == '_' && function[0] == '_')
                function = "$" + function.Substring(1);
            if (function[0] == '$')
            {
                if (
                    count
                    != (
                        function == "$fail" && count == 3 ? 3
                        : function == "$after" || function == "$fail" || function == "$log" ? 2
                        : function == "$cancel" ? 1
                        : function == "$error" || function == "$first" ? 0
                        : -1
                    )
                )
                    throw Strange("it imports " + import);
            }
            else if (!game.ContainsKey(function))
                throw new WasmTrap(
                    TrapKind.Unlinkable,
                    "the script needs a function of the game that is not there: " + function
                );
            return function;
        }

        static T As<T>(object value)
        {
            return value is T right
                ? right
                : throw new WasmTrap(TrapKind.Trap, "no script of tools/scripts: its glue got " + (value ?? "null"));
        }

        /// <summary>Does what the module asks of C#.</summary>
        protected object Host(string name, object[] a)
        {
            switch (name)
            {
                case "$after":
                    if (timers.Count >= TimersWaiting)
                        throw new WasmTrap(TrapKind.Limit, "too many timers");
                    timers.Add(new Timer { Id = As<double>(a[0]), Due = Time + As<double>(a[1]) });
                    return null;
                case "$cancel":
                {
                    double id = As<double>(a[0]);
                    Work += timers.Count;
                    for (int i = 0; i < timers.Count; i++)
                        if (timers[i].Id == id)
                        {
                            timers.RemoveAt(i);
                            break;
                        }
                    return null;
                }
                case "$first":
                    return Seed == null ? first : (Seed.Value & 0xFFFFFFF) * 1048576.0 + 1;
                case "$error":
                    return error;
                case "$fail":
                    if (failed == null)
                        failed = new ScriptException(
                            As<string>(a[0]),
                            As<string>(a[1]),
                            a.Length > 2 ? PlaceOf(As<double>(a[2])) : null,
                            refused != null && error == As<string>(a[1]) ? refused : null
                        );
                    return null;
                case "$log":
                {
                    string level = As<string>(a[0]),
                        line = As<string>(a[1]);
                    Log?.Invoke(level, line);
                    return null;
                }
            }
#if !WASM_NO_PAUSE
            object asked = Asked;
#endif
            try
            {
                object r = game[name](a);
#if !WASM_NO_PAUSE
                if (Asked != asked)
                {
                    if (r == Asked)
                        return r;
                    Asked = asked;
                }
#endif
                return r == null || r is bool || r is string || r is byte[] ? r : Number(r);
            }
            // The script gets it as an Error that it can catch, also when another module behind the function reached its limit. A trap of the script itself, which the function called, ends it.
            catch (Exception e) when (!(e is WasmTrap && IsBroken))
            {
#if !WASM_NO_PAUSE
                Asked = asked;
#endif
                error = e.Message;
                refused = name;
                // What .NET takes for an exception, as in ScriptHost.
                Work += 5000 + error.Length;
                return Undefined;
            }
        }

        protected double Now()
        {
            return Clock != null ? Clock() : (DateTime.UtcNow.Ticks - 621355968000000000) / 10000.0;
        }

        protected static double Number(object value)
        {
            switch (value)
            {
                case double d:
                    return d;
                case int i:
                    return i;
                case float f:
                    return f;
                case long l:
                    if (l > 1L << 53 || l < -(1L << 53))
                        throw new ArgumentException(
                            "a script cannot hold the number " + l + " exactly: give it as a text"
                        );
                    return l;
                default:
                    throw new ArgumentException("not a number: " + (value ?? "null"));
            }
        }
    }
}
