#if WASM_GUESTS && !WASM_NO_GUEST_SCRIPTS
using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace PocketWasm.Samples.Games
{
    /// <summary>
    /// Runs the script of a game, and changes it while the game plays. It knows nothing of Unity.
    /// A new script gets an engine of its own, with the table "state" of the old one. When it fails, the old one plays on.
    /// </summary>
    sealed class ScriptGame
    {
        /// <summary>What a script may take of one frame, in millions of steps. An endless loop ends there.</summary>
        public float MillionSteps = 5;

        /// <summary>"print" for a line of the script, "error", or "note" for what the host did.</summary>
        public Action<string, string> Said;

        /// <summary>The device, which has the texts that a game keeps, by the name of the game.</summary>
        public Func<string, Stage.KeptTexts> Loads = name => new Stage.KeptTexts { Game = name };
        public Action<Stage.KeptTexts> Saves = kept => { };

        /// <summary>The time that scripts took in a frame, in milliseconds, over the last frames.</summary>
        public double Milliseconds { get; private set; }

        /// <summary>The same for the last frame alone.</summary>
        public double LastMilliseconds { get; private set; }

        /// <summary>How often the script called the host, since the first one.</summary>
        public long Calls { get; private set; }

        /// <summary>The steps of the last call of frame.</summary>
        public long Steps { get; private set; }

        public string Name
        {
            get { return now?.Name ?? ""; }
        }

        // One script in its engine.
        sealed class Player
        {
            public string Name,
                Code;
            public ScriptHost Scripts;
            public Instance Engine;
            public Limits Limits;
            public object[] Has; // which of the names in Functions the script has
        }

        static readonly string[] functions = { "start", "build", "frame", "touch", "arrived" };
        const int Start = 0,
            Build = 1,
            Frames = 2,
            Touch = 3,
            Arrive = 4;

        // In front of each script. "state" is what stays when the script changes.
        const string JavaScript =
                "var state = null; function __take(x) { state = x } function __give() { return state }"
                + "function __has() { return [typeof start, typeof build, typeof frame, typeof touch, typeof arrived].map(x => x === 'function') }",
            Lua =
                "state = nil function __take(x) state = x end function __give() return state end "
                + "function __has() local r = {} for i, x in ipairs { 'start', 'build', 'frame', 'touch', 'arrived' } do r[i] = type(_G[x]) == 'function' end return r end";

        const double FirstFrame = 1 / 60.0;

        // To read a script of 200 lines takes a million steps, before it does anything.
        const float ForReading = 5;

        readonly Stage stage;
        readonly SolidWorld solids;
        readonly Func<bool, Module> engineOf; // true: for Lua

        Player now;
        string before; // a script of this game that played well for some seconds
        World world; // how all was a second ago at most
        object state;
        double clock,
            began,
            stopped = -100,
            remembered,
            errorAt = -100;
        string error;

        public ScriptGame(Stage stage, SolidWorld solids, Func<bool, Module> engineOf)
        {
            this.stage = stage;
            this.solids = solids;
            this.engineOf = engineOf;
            stage.Touched = (what, x, y, thing) => Call(Touch, what, x, y, thing);
        }

        public static bool IsLua(string name)
        {
            return name.EndsWith(".lua", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Plays this script from now on. The same name again is a change: then the state stays, unless isNew. False: it failed, and what played before plays on.</summary>
        public bool Play(string name, string code, bool isNew, out string message)
        {
            bool isChange = now != null && now.Name == name && !isNew;
            object kept = null;
            World old = stage.World;
            message = "";
            if (isChange)
                try
                {
                    kept = Ask(now, "__give");
                }
                catch (ScriptError e)
                {
                    message = " Its state could not be kept: " + Words(e, MillionSteps);
                }
            Player next = null;
            if (kept != null)
            {
                next = Try(name, code, kept, old, out message, out bool isWorthMore);
                if (next == null && !isWorthMore)
                    return Refused(old, message);
                if (next == null)
                    message = " It could not go on with the old state: " + message;
            }
            if (next == null)
            {
                string first = message;
                bool isBad = (next = Try(name, code, null, old, out message, out _)) == null;
                if (isBad)
                    return Refused(old, message);
                message = name + " begins from the front." + first;
            }
            else
                message = name + " has changed, and its state is still there.";
            // What played for some seconds is good enough to go back to.
            before =
                isChange && clock - Math.Max(began, stopped) > 5 ? now.Code
                : isChange ? before
                : null;
            End(now);
            now = next;
            began = clock;
            error = null;
            Remember();
            Said?.Invoke("note", message);
            return true;
        }

        // A browser does not know when C# forgets an instance.
        static void End(Player p)
        {
#if WASM_BROWSER
            p?.Engine?.Dispose();
#endif
        }

        bool Refused(World old, string message)
        {
            stage.Set(old);
            Said?.Invoke(
                "error",
                message
                    + (
                        now == null
                            ? ""
                            : (message.EndsWith("?", StringComparison.Ordinal) ? "" : ".")
                                + " The script from before plays on."
                    )
            );
            return false;
        }

        // The script in a new engine, up to its first frame. Null: it failed. isWorthMore: it may go well without the state.
        Player Try(string name, string code, object kept, World old, out string message, out bool isWorthMore)
        {
            var p = new Player { Name = name, Code = code };
            isWorthMore = false;
            message = "";
            string place = null;
            // It has its own texts from its first line on. One that fails has written nothing, for only Write does, and the script of before goes on with those that it had.
            Write();
            Stage.KeptTexts before = stage.Kept;
            stage.Kept = Loads(name);
            try
            {
                // The old world stays as it is, for the script of before.
                stage.Set(kept == null ? new World() : old.Copy(true));
                Load(p);
                isWorthMore = kept != null;
                if (kept != null)
                    Ask(p, "__take", kept);
                else if (Has(p, Start))
                    Ask(p, place = "start");
                if (Has(p, Build))
                    Ask(p, place = "build");
                if (Has(p, Frames))
                    // Not 0 seconds: a script does nothing then, and its mistake would come later.
                    Ask(p, place = "frame", FirstFrame * stage.World.Pace);
                return p;
            }
            catch (ScriptError e)
            {
                message =
                    place == null
                        ? name + ": " + Words(e, MillionSteps * ForReading)
                        : name + ", in " + place + ": " + Words(e, MillionSteps);
                // It would only be stopped once more.
                isWorthMore &= !(e.InnerException is WasmTrap);
            }
            catch (WasmTrap e)
            {
                message = "the script engine did not start: " + e.Message;
                isWorthMore = false;
            }
            End(p);
            stage.Kept = before;
            return null;
        }

        // At the end of a frame, and not in each call of the script: all texts of a game are one on the device.
        void Write()
        {
            if (!stage.Kept.HasChanged)
                return;
            stage.Kept.HasChanged = false;
            try
            {
                Saves(stage.Kept);
            }
            catch (Exception e)
            {
                // A browser has room for a megabyte.
                Wrong(stage.Kept.Game + ": its texts are not kept: " + e.Message);
            }
        }

        void Load(Player p)
        {
            bool isLua = IsLua(p.Name);
            p.Limits = new Limits { Fuel = 200000000, Bytes = 32 << 20 };
            p.Scripts = new ScriptHost().Add(stage).Add(solids);
            p.Scripts.Printed += line => Said?.Invoke("print", line);
            p.Scripts.Failed += e => Failed(p.Name, e);
            Imports imports = p.Scripts.AddTo(new Imports());
            imports.Each((names, function) => names[1] == "call" ? Counted(function) : function);
            p.Engine = new Instance(engineOf(isLua), imports, new Store(p.Limits));
            if (p.Engine.Export("_initialize") != null)
                p.Engine.Call("_initialize");
            p.Scripts.Start(p.Engine);
            p.Limits.Fuel = (long)(MillionSteps * ForReading * 1e6);
            p.Scripts.Run(isLua ? Lua : JavaScript, "host");
            p.Scripts.Run(p.Code, p.Name);
            p.Limits.Fuel = (long)(MillionSteps * 1e6);
            p.Has = (object[])p.Scripts.Call("__has");
        }

        HostFunction Counted(HostFunction function)
        {
            return c =>
            {
                Calls++;
                return function(c);
            };
        }

        static bool Has(Player p, int function)
        {
            return p.Has[function] is true;
        }

        object Ask(Player p, string function, params object[] arguments)
        {
            return p.Scripts.Call(function, arguments);
        }

        // What a script did wrong, for a person. The first part is the place.
        static string Words(ScriptError e, float steps)
        {
            return !(e.InnerException is WasmTrap trap) ? e.Message
                : trap.Kind == TrapKind.Limit && trap.Message.Contains("fuel")
                    ? "stopped after " + steps + " million steps. An endless loop?"
                : "stopped: " + trap.Message;
        }

        void Failed(string where, ScriptError e)
        {
            Wrong(where + ": " + Words(e, MillionSteps));
        }

        // An error that comes in each frame is said once in a while.
        void Wrong(string message)
        {
            if (message == error && clock - errorAt < 10)
                return;
            error = message;
            errorAt = clock;
            Said?.Invoke("error", message);
        }

        void Call(int function, params object[] arguments)
        {
            Player p = now;
            if (p == null || !Has(p, function))
                return;
            try
            {
                Ask(p, functions[function], arguments);
                if (function == Frames)
                    Steps = p.Limits.Fuel - p.Engine.Store.Fuel;
            }
            catch (ScriptError e)
            {
                Failed(p.Name + ", in " + functions[function], e);
                if (e.InnerException is WasmTrap)
                    Revive();
            }
        }

        /// <summary>One frame: things move, and then the script has its turn.</summary>
        public void Frame(float seconds)
        {
            clock += seconds;
            stage.Step(seconds);
            if (now != null)
                Scripts(seconds);
            stage.GoAlong();
        }

        void Scripts(float seconds)
        {
            long begin = Stopwatch.GetTimestamp();
            Player p = now;
            if (!Has(p, Arrive))
                stage.Arrived.Clear();
            // All that arrives shares the steps of one call, for a script can send off as much as it likes. The rest comes in the next frame. One that is stopped begins another world, in which nothing has arrived.
            long spent = 0;
            while (now == p && stage.Arrived.Count > 0 && spent < p.Limits.Fuel)
            {
                int thing = stage.Arrived[0];
                stage.Arrived.RemoveAt(0);
                Call(Arrive, thing);
                spent += p.Limits.Fuel - p.Engine.Store.Fuel;
            }
            Call(Frames, (double)(seconds * stage.World.Pace));
            if (now == p)
                now.Scripts.Update();
            if (now != null && clock - remembered >= 1)
                Remember();
            Write();
            double took = (Stopwatch.GetTimestamp() - begin) * 1000.0 / Stopwatch.Frequency;
            LastMilliseconds = took;
            Milliseconds += (took - Milliseconds) * 0.05;
        }

        void Remember()
        {
            remembered = clock;
            try
            {
                state = Ask(now, "__give");
                world = stage.World.Copy();
            }
            catch (ScriptError e)
            {
                Failed(now.Name + ": state cannot be kept", e);
                if (e.InnerException is WasmTrap)
                    Revive();
            }
        }

        // The engine stands in the middle of its work, and no script runs in it any more. A new one goes on from a second ago.
        void Revive()
        {
            Player lost = now;
            now = null;
            End(lost);
            bool isAgain = clock - stopped < 5 && before != null;
            stopped = clock;
            string code = isAgain ? before : lost.Code;
            if (isAgain)
                before = null;
            World old = world;
            string message;
            now = (state == null ? null : Try(lost.Name, code, state, old, out message, out _))
                ?? Try(lost.Name, code, null, old, out message, out _);
            if (now == null)
            {
                stage.Set(old);
                Said?.Invoke("error", "The game stands still until a script comes that runs.");
                return;
            }
            Said?.Invoke(
                "note",
                isAgain
                    ? "It was stopped twice, so the script from before plays on."
                    : "The game goes on from a second ago."
            );
            remembered = clock;
        }

        /// <summary>Runs a line in the script that plays, and gives its value as text. For a terminal.</summary>
        public bool Run(string code, out string answer)
        {
            Player p = now;
            answer = "no script plays";
            if (p == null)
                return false;
            try
            {
                object value;
                if (IsLua(p.Name))
                    try
                    {
                        value = p.Scripts.Run("return " + code, "line");
                    }
                    // No expression but a statement. What ran and failed does not run twice.
                    catch (ScriptError e) when (e.InnerException == null && e.Calls.Length == 0)
                    {
                        value = p.Scripts.Run(code, "line");
                    }
                else
                    value = p.Scripts.Run(code, "line");
                answer = Json.Of(value);
                return true;
            }
            catch (ScriptError e)
            {
                answer = Words(e, MillionSteps);
                if (e.InnerException is WasmTrap)
                    Revive();
                return false;
            }
        }

        /// <summary>The same script and state in a new engine, such as that of the browser.</summary>
        public void Renew()
        {
            if (now != null)
                Play(now.Name, now.Code, false, out _);
        }

        public void Again()
        {
            if (now != null)
                Play(now.Name, now.Code, true, out _);
        }

        /// <summary>What the script keeps, as text.</summary>
        public string State
        {
            get { return Json.Of(state); }
        }
    }
}
#endif
