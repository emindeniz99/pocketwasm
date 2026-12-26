using System;
using UnityEngine;

namespace WasmCore.Samples
{
    /// <summary>
    /// Add it to an empty object and press Play twice: scripts in JavaScript that nobody compiled, run by QuickJS. The engine is not in the game: it comes from an address, 0.68 MB.
    /// The first start brings QuickJS up, loads the library heroes.txt and saves the state on the device. The second one goes on from there. The engine stays on the device too.
    /// </summary>
    public sealed class JavaScriptSample : MonoBehaviour
    {
        [Tooltip("Where QuickJS is. A game that players have should bring it from its own server, and sign it")]
        public string Address = "https://cdn.jsdelivr.net/npm/quickjs-wasi@3.11.0/quickjs.wasm";

        [Tooltip("Or the file as an asset of the project")]
        public WasmFile Engine;

        [TextArea]
        public string Script =
            "for (const hero of heroes) hire(hero); log('A die: ' + (1 + Math.floor(Math.random() * 6)));";

        readonly QuickJs scripts = new QuickJs();
        WasmSavedStart saved;
        double gold = 150;

        void Start()
        {
            scripts.Give("log", a =>
            {
                Debug.Log(a[0]);
                return null;
            });
            scripts.Give("pay", a =>
            {
                var price = (double)a[0];
                if (!(price >= 0 && price <= gold))
                    throw new InvalidOperationException("you have " + gold + " gold");
                return gold -= price;
            });
            scripts.Give("chance", a => (double)UnityEngine.Random.value);

            // The same in the Inspector: a component WebAssembly and a component WebAssembly Saved Start.
            WasmBehaviour quickjs = WasmBehaviour.Create(gameObject, Engine);
            if (Engine == null)
            {
                quickjs.Source = WasmSource.Url;
                quickjs.Place = Address;
                quickjs.SignedName = "quickjs";
            }
            scripts.AddTo(quickjs.Imports).MissingFunctionsTrap = true; // of modules and other things that this game has no use for
            string library = Resources.Load<TextAsset>("heroes").text;
            saved = gameObject.AddComponent<WasmSavedStart>();
            // Another library is another start. This sum is the same on each device, that of GetHashCode is not.
            foreach (char c in library)
                saved.Version = saved.Version * 31 + c;
            saved.First = engine =>
            {
                scripts.First(engine);
                scripts.Run(library);
            };
            quickjs.Started += Play;
        }

        void Play(WasmBehaviour quickjs)
        {
            Debug.Log(saved.WasSaved ? "QuickJS goes on from the device" : "QuickJS starts for the first time");
            scripts.Use(quickjs.Instance);
            try
            {
                scripts.Run(Script);
            }
            catch (ScriptError e)
            {
                Debug.LogError("The script: " + e.Message, this);
            }
        }
    }
}
