#if WASM_SAMPLE_UI && WASM_GUESTS && !WASM_NO_GUEST_SCRIPTS
using System;
using UnityEngine;

namespace PocketWasm.Samples.Events
{
    /// <summary>
    /// One script of events in an engine of its own, with the windows that it opened. Another script gets another one of these, and Dispose takes the windows of this one away.
    /// The game calls these functions of the script: onEvent(values), onButton(name), onSecond() and onWindow(window, part, number). A script has to have the first one, and onWindow when its windows have buttons.
    /// </summary>
    sealed class EventScript : IDisposable
    {
        public readonly string Code;
        readonly Windows windows;
        readonly ScriptHost scripts;
        readonly Store store;
        readonly Garden game;
        readonly Action<ScriptError> failed;
        long second;

        /// <summary>It was stopped in the middle of its work: by an endless loop, or by too much memory. Nothing runs in this engine any more.</summary>
        public bool IsBroken { get; private set; }

        /// <summary>Runs the script. An error in it comes out of here, and the caller disposes nothing.</summary>
        public EventScript(
            Module engine,
            string code,
            Garden game,
            Transform canvas,
            GameObject[] prefabs,
            float millionSteps,
            Action<string> prints,
            Action<ScriptError> failed
        )
        {
            Code = code;
            this.game = game;
            this.failed = failed;
            windows = new Windows(canvas) { Pictures = Pictures.Of };
            foreach (GameObject one in prefabs)
                windows.Give(one.name, one);
            scripts = new ScriptHost().Add(windows).Add(game);
            scripts.Printed += prints;
            scripts.Failed += Failed;
            // The engine needs more for its own start.
            var limits = new Limits { Fuel = 200000000, Bytes = 32 << 20 };
            store = new Store(limits);
            try
            {
                var instance = new Instance(engine, scripts.AddTo(new Imports()), store);
                if (instance.Export("_initialize") != null)
                    instance.Call("_initialize");
                scripts.Start(instance);
                limits.Fuel = (long)(millionSteps * 1e6);
                scripts.Run(code, "events.js");
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        /// <summary>Calls a function of the script, and an error comes out.</summary>
        public object Ask(string function, params object[] arguments)
        {
            try
            {
                return scripts.Call(function, arguments);
            }
            catch (ScriptError e)
            {
                IsBroken |= e.InnerException is WasmTrap;
                throw;
            }
        }

        /// <summary>The same for a function that a script may leave out: onButton and onSecond.</summary>
        public void Tell(string function, params object[] arguments)
        {
            try
            {
                Ask(function, arguments);
            }
            catch (ScriptError e) when (e.Message.Contains("scripts have no function " + function)) { }
        }

        void Failed(ScriptError e)
        {
            IsBroken |= e.InnerException is WasmTrap;
            failed(e);
        }

        /// <summary>One frame. Errors go to failed.</summary>
        public void Frame(float seconds)
        {
            Try(() => windows.Frame(scripts, store, seconds));
            // With the clock of the game, and not by adding up frames: a countdown would leave a second out now and then.
            if (second != (long)game.Now)
            {
                second = (long)game.Now;
                Try(() => Tell("onSecond"));
            }
            Try(() => scripts.Update());
        }

        void Try(Action what)
        {
            if (IsBroken)
                return;
            try
            {
                what();
            }
            catch (ScriptError e)
            {
                Failed(e);
            }
        }

        /// <summary>The back key of a phone. False: no window is open.</summary>
        public bool Back()
        {
            return windows.Back();
        }

        /// <summary>What a script did wrong, in words. The place comes first.</summary>
        public static string Words(Exception e, float millionSteps)
        {
            if (!(e.InnerException is WasmTrap trap))
                return e.Message;
            return trap.Kind == TrapKind.Limit && trap.Message.Contains("fuel")
                ? "stopped after " + millionSteps + " million steps. An endless loop?"
                : "stopped: " + trap.Message;
        }

        public void Dispose()
        {
            windows.Dispose();
        }
    }
}
#endif
