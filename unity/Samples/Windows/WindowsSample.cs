#if WASM_SAMPLE_UI && WASM_GUESTS && !WASM_NO_GUEST_SCRIPTS
using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PocketWasm.Samples
{
    /// <summary>
    /// Add it to an empty object and press Play: an offer, and behind it a shop with a list. A script fills both windows and hears their buttons. ExampleWindows.cs makes the two prefabs in code; yours come from a designer.
    /// In your game: one such component for each script that has windows. Needs the tick "One class for all guests" and the package Unity UI.
    /// </summary>
    public sealed class WindowsSample : MonoBehaviour
    {
        [Tooltip("Runs the script: Engines/quickjs.wasm of the package for JavaScript, Engines/lua.wasm for Lua")]
        public WasmFile Engine;

        [Tooltip("The script. Empty: windows.js of the sample")]
        public TextAsset Script;

        [Tooltip(
            "The folder with your windows on a server, such as https://example.com/windows. Empty: windows of the app"
        )]
        public string Address = "";

        [Tooltip("Where windows stand. Empty: one that is made here, for a prefab of 1080 x 1920")]
        public Canvas Canvas;

        [Tooltip("Million steps for one call of the script. An endless loop ends there")]
        public float MillionSteps = 20;

        /// <summary>What a script can do with windows. A new one for each start of the script.</summary>
        public Windows Windows { get; private set; }

        ScriptHost scripts;
        WasmBehaviour engine;
        GameObject made;
        GameObject[] examples;
        bool isBroken;

#if UNITY_EDITOR
        // Unity calls it when somebody adds the component.
        void Reset()
        {
            Engine = UnityEditor.AssetDatabase.LoadAssetAtPath<WasmFile>(
                "Packages/com.emindeniz99.pocketwasm/Engines/quickjs.wasm"
            );
        }
#endif

        void Start()
        {
#if UNITY_EDITOR
            if (Engine == null)
                Reset();
#endif
            if (Canvas == null)
                MakeCanvas();
            Play(Script != null ? Script.text : Resources.Load<TextAsset>("windows.js").text);
        }

        /// <summary>Begins a script. The one before ends, and its windows go with it.</summary>
        public void Play(string text)
        {
            End();
            isBroken = false;
            Windows = new Windows(Canvas.transform) { Address = Address };
            examples = examples ?? new[] { ExampleWindows.Offer(), ExampleWindows.Shop() };
            foreach (GameObject one in examples)
                Windows.Give(one.name, one);
            ScriptHost mine = scripts = new ScriptHost().Add(Windows);
            scripts.Printed += line => Debug.Log(line, this);
            scripts.Failed += Failed;
            engine = WasmBehaviour.Create(gameObject, Engine);
            // Also while it is read: it may come from your server, and an endless loop holds the game there too.
            engine.MillionSteps = engine.MillionStepsForLongWork = MillionSteps;
            scripts.AddTo(engine.Imports);
            engine.Started += x =>
            {
                mine.Start(x.Instance);
                Try(() => mine.Run(text, "windows"));
            };
        }

        void Update()
        {
            if (Windows == null || scripts == null || engine.Instance == null)
                return;
            if (IsBack())
                Windows.Back();
            Try(() => Windows.Frame(scripts, engine.Instance.Store, Time.unscaledDeltaTime));
            Try(() => scripts?.Update());
        }

        // On Android the back key is Escape.
        static bool IsBack()
        {
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
            var board = UnityEngine.InputSystem.Keyboard.current;
            return board != null && board.escapeKey.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.Escape);
#endif
        }

        void Try(Action what)
        {
            try
            {
                what();
            }
            catch (ScriptError e)
            {
                Failed(e);
            }
            if (isBroken)
                End();
        }

        // A mistake: the script goes on. After a limit it cannot, and its windows must not stand there with nobody behind them.
        void Failed(ScriptError e)
        {
            Debug.LogError("The script of the windows: " + e.Message + "\n" + e.Calls, this);
            isBroken |= e.InnerException is WasmTrap;
        }

        /// <summary>Ends the script, and takes its windows away.</summary>
        public void End()
        {
            Windows?.Dispose();
            Windows = null;
            scripts = null;
            if (engine != null)
                Destroy(engine);
            engine = null;
        }

        void OnDestroy()
        {
            End();
            if (made != null)
                Destroy(made);
            foreach (GameObject one in examples ?? new GameObject[0])
                Destroy(one);
        }

        void MakeCanvas()
        {
            made = new GameObject("Windows", typeof(RectTransform));
            Canvas = made.AddComponent<Canvas>();
            Canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            Canvas.sortingOrder = 100; // over the screens of the game
            var scaler = made.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 1920);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            made.AddComponent<GraphicRaycaster>();
            if (EventSystem.current != null)
                return;
            var input = new GameObject("EventSystem");
            input.AddComponent<EventSystem>();
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
            input.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
#else
            input.AddComponent<StandaloneInputModule>();
#endif
        }
    }
}
#else
namespace PocketWasm.Samples
{
    /// <summary>The sample Windows without what it needs.</summary>
    public sealed class WindowsSample : UnityEngine.MonoBehaviour
    {
        void Start()
        {
            UnityEngine.Debug.LogError(
                "The sample Windows needs the package Unity UI (com.unity.ugui) and Project Settings > WebAssembly, tick \"One class for all guests\"",
                this
            );
        }
    }
}
#endif
