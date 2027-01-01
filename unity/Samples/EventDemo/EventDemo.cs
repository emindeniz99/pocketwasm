#if WASM_SAMPLE_UI && WASM_GUESTS && !WASM_NO_GUEST_SCRIPTS
using System;
using UnityEngine;

namespace PocketWasm.Samples.Events
{
    /// <summary>
    /// Add it to an empty object and press Play: the home screen of a small game, and events on it that one script brings: an offer that runs out, rewards for seven days, and a lucky wheel.
    /// The app has the garden, the coins and three empty windows. The script, and the values with texts, prices and chances, are what a server would send.
    /// Needs the sample Windows, the package Unity UI and the tick "One class for all guests".
    /// </summary>
    public sealed class EventDemo : MonoBehaviour
    {
        [Tooltip("Runs the script: Engines/quickjs.wasm of the package, which the editor puts here")]
        public WasmFile Engine;

        [Tooltip("The script of the events. Empty: events.js of the sample")]
        public TextAsset Script;

        [Tooltip("The values that the script gets, as JSON. Empty: events.json of the sample")]
        public TextAsset Values;

        [Tooltip("Million steps for one call of the script. An endless loop ends there")]
        public float MillionSteps = 20;

#if UNITY_EDITOR
        // Unity calls it when somebody adds the component.
        void Reset()
        {
            Engine = UnityEditor.AssetDatabase.LoadAssetAtPath<WasmFile>(
                "Packages/com.emindeniz99.pocketwasm/Engines/quickjs.wasm"
            );
        }
#endif

        /// <summary>What the page around the game wants. Fields that a command does not need stay empty.</summary>
        [Serializable]
        public sealed class Command
        {
            /// <summary>Of the question, for its answer.</summary>
            public int id;

            /// <summary>values, script, open, player, later, again or call.</summary>
            public string @do = "";

            /// <summary>values, script, open, player and later: the event whose window shall be open then, or "". call: a function of the script.</summary>
            public string name = "";

            /// <summary>values: the JSON. script: its text. player: "new" or "big".</summary>
            public string code = "";

            /// <summary>later: so many seconds. call: a number for the function.</summary>
            public float x;
        }

        [Serializable]
        public sealed class Answer
        {
            public int id;
            public bool ok;
            public string text = "";
        }

        /// <summary>"print", "error" or "note" with a text, and "open" with the name of an event whose button the player pressed.</summary>
        public event Action<string, string> Said;

        Garden game;
        HomeScreen screen;
        GameObject[] prefabs;
        EventScript now;
        string code, // of the script that runs, or that a new player gets
            before, // the one that ran until then
            values;
        bool hasChanged; // what the device shall keep

        void Awake()
        {
            // SendMessage of the page finds the object by its name.
            name = "Event Demo";
#if UNITY_EDITOR
            if (Engine == null)
                Reset();
#endif
            game = new Garden
            {
                Loads = key => PlayerPrefs.GetString("event-demo/" + key, ""),
                Saves = (key, text) =>
                {
                    PlayerPrefs.SetString("event-demo/" + key, text);
                    hasChanged = true;
                },
            };
            long.TryParse(game.Loads("skipped"), out game.Skipped);
            screen = new HomeScreen(game, Press);
            prefabs = new[] { GardenWindows.Offer(), GardenWindows.Days(), GardenWindows.Wheel() };
            code = (Script != null ? Script : Resources.Load<TextAsset>("events.js")).text;
            values = (Values != null ? Values : Resources.Load<TextAsset>("events.json")).text;
        }

        void Start()
        {
            Enter("new", "");
        }

        void Update()
        {
            Frame(Mathf.Min(Time.unscaledDeltaTime, 0.1f));
        }

        internal void Frame(float seconds)
        {
            if (IsBack())
                now?.Back();
            now?.Frame(seconds);
            if (now != null && now.IsBroken)
                GoBack();
            // Until here it is in memory alone. All that a script did in its call comes to the disk at once: the price, and what the player gets for it.
            if (hasChanged)
                PlayerPrefs.Save();
            hasChanged = false;
            screen.Frame(seconds);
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

        // ---- the script

        /// <summary>Runs this script from now on, with the values that are there. False: it has a mistake, and the one that ran before runs on.</summary>
        bool Begin(string text, string open, out string message)
        {
            EventScript next = null;
            message = "";
            try
            {
                next = new EventScript(
                    Engine.Module,
                    text,
                    game,
                    screen.Windows,
                    prefabs,
                    MillionSteps,
                    line => Say("print", line),
                    e => Say("error", EventScript.Words(e, MillionSteps))
                );
                next.Ask("onEvent", values);
                // Whoever changed a window sees it now, and its mistakes too.
                if (open.Length > 0)
                    next.Tell("onButton", open);
            }
            catch (Exception e) when (e is ScriptError || e is WasmTrap)
            {
                next?.Dispose();
                message = EventScript.Words(e, MillionSteps);
                return false;
            }
            now?.Dispose();
            now = next;
            if (code != text)
                before = code;
            code = text;
            return true;
        }

        // The script was stopped in the middle, and its engine cannot go on. The game does: with the script of before, or without events.
        void GoBack()
        {
            now.Dispose();
            now = null;
            string stopped = code;
            if (before != null && before != stopped && Begin(before, "", out _))
            {
                before = null;
                Say("note", "The game goes on with the script from before.");
                return;
            }
            game.Buttons.Clear();
            Say("note", "The game goes on without events.");
        }

        void Enter(string player, string open)
        {
            game.Enter(player);
            screen.Forget();
            if (!Begin(code, open, out string message))
                Say("error", message);
        }

        // The player wants to see an event.
        void Press(string name)
        {
            Say("open", name);
            Open(name);
        }

        void Open(string name)
        {
            if (now == null || name.Length == 0)
                return;
            try
            {
                now.Tell("onButton", name);
            }
            catch (ScriptError e)
            {
                Say("error", EventScript.Words(e, MillionSteps));
            }
        }

        void Say(string kind, string text)
        {
            if (kind == "error")
                Debug.LogWarning("The script of the events: " + text, this);
            else if (kind != "open")
                Debug.Log(text, this);
            Said?.Invoke(kind, text);
        }

        // ---- what the page around the game wants

        /// <summary>Does what a command says, and answers.</summary>
        public Answer Do(Command c)
        {
            var a = new Answer { id = c.id, ok = true };
            try
            {
                switch (c.@do)
                {
                    case "values":
                        now?.Ask("onEvent", c.code);
                        values = c.code;
                        Open(c.name);
                        break;
                    case "script":
                        a.ok = Begin(c.code, c.name, out a.text);
                        break;
                    case "open":
                        Open(c.name);
                        break;
                    case "player":
                        Enter(c.code, c.name);
                        break;
                    case "later":
                        game.Skipped += (long)c.x;
                        game.Saves("skipped", game.Skipped.ToString());
                        now?.Tell("onSecond");
                        Open(c.name);
                        break;
                    case "again":
                        game.Forget();
                        game.Saves("skipped", "");
                        Enter("new", c.name);
                        break;
                    case "call":
                        a.text = now?.Ask(c.name, (double)c.x) + "";
                        break;
                    default:
                        a.ok = false;
                        a.text = "no command " + c.@do;
                        break;
                }
            }
            catch (ScriptError e)
            {
                a.ok = false;
                a.text = EventScript.Words(e, MillionSteps);
            }
            return a;
        }

        void OnDestroy()
        {
            now?.Dispose();
            screen.Destroy();
            foreach (GameObject one in prefabs)
                Destroy(one);
        }

#if UNITY_WEBGL && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")]
        static extern void EventDemoTell(string kind, string text);

        void OnEnable()
        {
            // Otherwise Unity takes each key of the page, and nobody could write into the form.
            WebGLInput.captureAllKeyboardInput = false;
            Said += Tell;
        }

        void OnDisable()
        {
            Said -= Tell;
        }

        static void Tell(string kind, string text)
        {
            EventDemoTell(kind, text);
        }

        /// <summary>The page calls it: SendMessage("Event Demo", "FromPage", json).</summary>
        public void FromPage(string json)
        {
            EventDemoTell("answer", JsonUtility.ToJson(Do(JsonUtility.FromJson<Command>(json))));
        }
#endif
    }
}
#else
namespace PocketWasm.Samples.Events
{
    /// <summary>The sample Event demo without what it needs.</summary>
    public sealed class EventDemo : UnityEngine.MonoBehaviour
    {
        void Start()
        {
            UnityEngine.Debug.LogError(
                "This sample needs the package Unity UI (com.unity.ugui) and Project Settings > WebAssembly, tick \"One class for all guests\"",
                this
            );
        }
    }
}
#endif
