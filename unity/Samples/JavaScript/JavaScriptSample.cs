using System;
using UnityEngine;

namespace WasmCore.Samples
{
#if WASM_GUESTS && !WASM_NO_GUEST_SCRIPTS
    /// <summary>What the script may use, as "game". Its public members are there for scripts, and nothing else is.</summary>
    [Guest("game")]
    public sealed partial class ScriptedGame
    {
        public double Gold { get; private set; } = 150;

        public void Log(string text)
        {
            Debug.Log(text);
        }

        public void Pay(double price)
        {
            if (!(price >= 0 && price <= Gold))
                throw new InvalidOperationException("you have " + Gold + " gold");
            Gold -= price;
        }

        public double Chance()
        {
            return UnityEngine.Random.value;
        }
    }
#endif

    /// <summary>
    /// Add it to an empty object and press Play twice: scripts in JavaScript that nobody compiled, run by QuickJS, which lies beside this file.
    /// The first start brings QuickJS up, loads the library heroes.txt and saves the state on the device. The second one goes on from there.
    /// Needs the tick "One class for all guests".
    /// </summary>
    public sealed class JavaScriptSample : MonoBehaviour
    {
        [Tooltip("The engine. Empty: quickjs.wasm of this sample")]
        public WasmFile Engine;

        [TextArea]
        public string Script =
            "for (const hero of heroes) hire(hero); game.log('A die: ' + (1 + Math.floor(Math.random() * 6)));";

#if WASM_GUESTS && !WASM_NO_GUEST_SCRIPTS
        ScriptHost scripts;

        void Start()
        {
            scripts = new ScriptHost().Give(new ScriptedGame());
            scripts.Failed += Show;

            // The same in the Inspector: a component WebAssembly and a component WebAssembly Saved Start.
            WasmBehaviour quickjs = WasmBehaviour.Create(
                gameObject,
                Engine != null ? Engine : Resources.Load<WasmFile>("quickjs")
            );
            scripts.AddTo(quickjs.Imports);
            string library = Resources.Load<TextAsset>("heroes").text;
            var saved = gameObject.AddComponent<WasmSavedStart>();
            // Another library is another start. This sum is the same on each device, that of GetHashCode is not.
            foreach (char c in library)
                saved.Version = saved.Version * 31 + c;
            saved.First = engine =>
            {
                scripts.First(engine);
                scripts.Run(library, "heroes.txt");
            };
            // A state from before an update of the app is of no use when ScriptedGame has other members now. This finds out.
            saved.Again = scripts.Use;
            quickjs.Started += x =>
            {
                Debug.Log(saved.WasSaved ? "QuickJS goes on from the device" : "QuickJS starts for the first time");
#if !WASM_NO_SNAPSHOTS
                scripts.Remember();
#endif
                try
                {
                    scripts.Run(Script);
                }
                catch (ScriptError e)
                {
                    Show(e);
                }
            };
        }

        void Update()
        {
            scripts.Update();
        }

        void Show(ScriptError e)
        {
            Debug.LogError("The script: " + e.Message + "\n" + e.Calls, this);
        }
#else
        void Start()
        {
            Debug.LogError("This sample needs Project Settings > WebAssembly, tick \"One class for all guests\"", this);
        }
#endif
    }
}
