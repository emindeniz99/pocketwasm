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
    /// Add it to an empty object and press Play twice: scripts in JavaScript that nobody compiled, run by QuickJS, which is Engines/quickjs.wasm of the package.
    /// Needs the tick "One class for all guests". The first start brings QuickJS up and loads the library heroes.txt. With the tick "Saved starts" it saves the state on the device, and the second one goes on from there.
    /// </summary>
    public sealed class JavaScriptSample : MonoBehaviour
    {
        [Tooltip("The engine: Engines/quickjs.wasm of the package, which the editor puts here")]
        public WasmFile Engine;

        [TextArea]
        public string Script =
            "for (const hero of heroes) hire(hero); game.log('A die: ' + (1 + Math.floor(Math.random() * 6)));";

#if UNITY_EDITOR
        // Unity calls it when somebody adds the component.
        void Reset()
        {
            Engine = UnityEditor.AssetDatabase.LoadAssetAtPath<WasmFile>(
                "Packages/com.emindeniz99.csharp-wasm-core/Engines/quickjs.wasm"
            );
        }
#endif

#if WASM_GUESTS && !WASM_NO_GUEST_SCRIPTS
        ScriptHost scripts;

        void Start()
        {
#if UNITY_EDITOR
            if (Engine == null)
                Reset();
#endif
            scripts = new ScriptHost().Add(new ScriptedGame()).Add(new Phone());
            scripts.Failed += Show;

            // The same in the Inspector: a component WebAssembly and a component WebAssembly Saved Start.
            WasmBehaviour quickjs = WasmBehaviour.Create(gameObject, Engine);
            scripts.AddTo(quickjs.Imports);
            string library = Resources.Load<TextAsset>("heroes").text;
            var saved = gameObject.AddComponent<WasmSavedStart>();
            // Another library is another start. This sum is the same on each device, that of GetHashCode is not.
            foreach (char c in library)
                saved.Version = saved.Version * 31 + c;
            saved.First = engine =>
            {
                scripts.Start(engine);
                scripts.Run(library, "heroes.txt");
            };
            // A state from before an update of the app is of no use when ScriptedGame has other members now. This finds out.
            saved.Restored = scripts.StartRestored;
            quickjs.Started += x =>
            {
                Debug.Log(saved.WasRestored ? "QuickJS goes on from the device" : "QuickJS starts for the first time");
                scripts.Checkpoint();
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
