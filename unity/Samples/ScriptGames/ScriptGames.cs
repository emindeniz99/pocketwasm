using System;
using System.Collections.Generic;
using UnityEngine;

namespace PocketWasm.Samples.Games
{
    /// <summary>
    /// Add it to an empty object and press Play: a game whose rules, windows and pictures are one script, in JavaScript or Lua. This object and what it uses is the host: it stays the same for all games.
    /// A script can change while its game plays: from the page around a WebGL build, and with tools/live of the repository and the component Live Link in the editor and on a phone.
    /// Needs the tick "One class for all guests".
    /// </summary>
    public sealed class ScriptGames : MonoBehaviour
    {
        [Tooltip("Runs the games in JavaScript: Engines/quickjs.wasm of the package, which the editor puts here")]
        public WasmFile JavaScript;

        [Tooltip("Runs the games in Lua: Engines/lua.wasm of the package, which the editor puts here")]
        public WasmFile Lua;

        [Tooltip("The games, by their names in Resources, without .txt at the end. The first one begins")]
        public string[] Games =
        {
            "arena.js",
            "board.lua",
            "towers.js",
            "weather.lua",
            "quiz.js",
            "topple.js",
            "sand.lua",
        };

        [Tooltip(
            "What a script may take of a frame, in millions of steps. An endless loop ends there. To read a new script it may take five times as many"
        )]
        public float MillionSteps = 5;

        [Tooltip("Frames a second. 0: as many as the screen shows, on a phone too, where Unity itself begins with 30")]
        public int FrameRate;

        [Tooltip("A small line in the corner: frames a second, and how long the script takes in a frame")]
        public bool ShowSpeed = true;

#if UNITY_EDITOR
        // Unity calls it when somebody adds the component.
        void Reset()
        {
            const string engines = "Packages/com.emindeniz99.pocketwasm/Engines/";
            JavaScript = UnityEditor.AssetDatabase.LoadAssetAtPath<WasmFile>(engines + "quickjs.wasm");
            Lua = UnityEditor.AssetDatabase.LoadAssetAtPath<WasmFile>(engines + "lua.wasm");
        }
#endif

#if WASM_GUESTS && !WASM_NO_GUEST_SCRIPTS
        Stage stage;
        SolidWorld world;
        StageView view;
        ScriptGame game;
        Module javaScript,
            lua;
#if WASM_BROWSER
        bool isInBrowser; // the browser's engine runs the scripts
#endif

        /// <summary>What a terminal or the page wants. Fields that a command does not need stay empty.</summary>
        [Serializable]
        public sealed class Command
        {
            /// <summary>Of the question, for its answer.</summary>
            public int id;

            /// <summary>script, again, games, run, touch, look, engine or rate.</summary>
            public string @do = "";

            /// <summary>The name of a script, such as arena.js. Its end says the language.</summary>
            public string name = "";
            public string code = "";

            /// <summary>script: from the front, without the state. engine: that of the browser.</summary>
            public bool on;

            /// <summary>rate: frames a second in x, or 0 for those of the screen. touch: from here to there, as the script counts, in so many seconds.</summary>
            public float x,
                y,
                toX,
                toY,
                seconds;
        }

        [Serializable]
        public sealed class Answer
        {
            public int id;
            public bool ok;
            public string text = "";
        }

        /// <summary>"print", "error" or "note", and the text. For the page and for Live Link.</summary>
        public event Action<string, string> Said;

        void Awake()
        {
            // SendMessage of the page finds the object by its name.
            name = "Script Games";
#if UNITY_EDITOR
            if (JavaScript == null || Lua == null)
                Reset();
#endif
            stage = new Stage();
            world = new SolidWorld(stage);
            view = new StageView(stage, world);
            vSync = QualitySettings.vSyncCount;
            if (FrameRate > 0 || IsPhone)
                SetRate(FrameRate);
            game = new ScriptGame(stage, world, Engine)
            {
                MillionSteps = MillionSteps,
                Said = Say,
                Loads = Loads,
                Saves = Saves,
            };
        }

        static bool IsPhone
        {
            get
            {
                return Application.platform == RuntimePlatform.Android
                    || Application.platform == RuntimePlatform.IPhonePlayer;
            }
        }

        int vSync; // as the project has it

        // A browser and a PC follow the screen by themselves, so nothing is set there until somebody asks for less.
        void SetRate(int rate)
        {
            // A screen of 59.94 is one of 60: with 59 Unity would take the next rate that fits, 30.
            if (rate <= 0 && IsPhone)
            {
#if UNITY_2022_3_OR_NEWER
                rate = (int)Math.Round(Screen.currentResolution.refreshRateRatio.value);
#else
                rate = Screen.currentResolution.refreshRate; // a whole number in 2021.3, which can be 59
                if (rate % 10 == 9)
                    rate++;
#endif
                rate = Math.Max(30, rate);
            }
            // Unity looks at only one of the two.
            QualitySettings.vSyncCount = rate > 0 ? 0 : vSync;
            Application.targetFrameRate = rate > 0 ? rate : -1;
        }

        // What a game keeps is one text in PlayerPrefs, whatever names its script thinks of: a phone reads them all when the app starts.
        [Serializable]
        sealed class OnDevice
        {
            public string[] names,
                texts;
        }

        static Stage.KeptTexts Loads(string name)
        {
            var kept = new Stage.KeptTexts { Game = name };
            string json = PlayerPrefs.GetString("script-games/" + name, "");
            if (json.Length == 0)
                return kept;
            var all = JsonUtility.FromJson<OnDevice>(json);
            for (int i = 0; i < all.names.Length; i++)
            {
                kept.Texts[all.names[i]] = all.texts[i];
                kept.Letters += all.names[i].Length + all.texts[i].Length;
            }
            return kept;
        }

        static void Saves(Stage.KeptTexts kept)
        {
            var all = new OnDevice { names = new string[kept.Texts.Count], texts = new string[kept.Texts.Count] };
            kept.Texts.Keys.CopyTo(all.names, 0);
            kept.Texts.Values.CopyTo(all.texts, 0);
            PlayerPrefs.SetString("script-games/" + kept.Game, JsonUtility.ToJson(all));
        }

        // The engine for a language. It is read once, and it keeps the code that its first start made.
        Module Engine(bool isLua)
        {
            Module module = isLua ? lua : javaScript;
            if (module != null)
                return module;
            WasmFile file = isLua ? Lua : JavaScript;
            if (file == null)
                throw new WasmTrap(TrapKind.Trap, "the component has no engine for " + (isLua ? "Lua" : "JavaScript"));
#if WASM_BROWSER
            if (isInBrowser)
            {
                module = new Module(file.Bytes);
                if (!Browser.TryUse(module, out string why))
                    Say("note", "The browser does not run the scripts: " + why);
            }
            else
#endif
            module = file.Module;
            return isLua ? lua = module : javaScript = module;
        }

        void Start()
        {
            // Who listened has begun by now.
            if (Games.Length > 0 && game.Name.Length == 0)
                Play(Games[0]);
        }

        /// <summary>Begins a game of the project.</summary>
        public bool Play(string name)
        {
            var file = Resources.Load<TextAsset>(name);
            if (file != null)
                return Begin(name, file.text, true, out _);
            Say("error", "Resources has no " + name + ".txt");
            return false;
        }

        bool Begin(string name, string code, bool isNew, out string message)
        {
            if (!game.Play(name, code, isNew, out message))
                return false;
            // What was wrong with the script before is over.
            view.Hush();
            return true;
        }

        void Say(string kind, string text)
        {
            if (kind == "error")
            {
                Debug.LogWarning(text, this);
                view.Say(text);
            }
            else
                Debug.Log(text, this);
            Said?.Invoke(kind, text);
        }

        // ---- one frame

        void Update()
        {
            Frame(Mathf.Min(Time.unscaledDeltaTime, 0.1f));
        }

        internal void Frame(float seconds)
        {
            Finger(seconds);
            game.Frame(seconds);
            view.Draw(seconds);
            frames++;
            counted += Time.unscaledDeltaTime;
            if (!ShowSpeed)
                view.Speed("");
            else if (counted >= 0.5f)
            {
                view.Speed(
                    Mathf.RoundToInt(frames / counted)
                        + " fps, script "
                        + game.Milliseconds.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)
                        + " ms"
                );
                counted = frames = 0;
            }
        }

        // Of the line in the corner, for half a second.
        float frames,
            counted;

        Command touch; // a finger that a terminal moves
        float touched;

        void Finger(float seconds)
        {
            if (touch != null)
            {
                float t = touched == 0 || touch.seconds <= 0 ? 0 : Mathf.Min(1, touched / touch.seconds);
                stage.Finger(true, touch.x + (touch.toX - touch.x) * t, touch.y + (touch.toY - touch.y) * t);
                touched += seconds;
                if (touched < touch.seconds + 0.05f)
                    return;
                stage.Finger(false, touch.toX, touch.toY);
                touch = null;
                return;
            }
            Vector2 at,
                keys = new Vector2(0, 0);
            bool isDown;
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
            var pointer = UnityEngine.InputSystem.Pointer.current;
            at = pointer == null ? keys : pointer.position.ReadValue();
            isDown = pointer != null && pointer.press.isPressed;
            var board = UnityEngine.InputSystem.Keyboard.current;
            if (board != null)
                keys = new Vector2(
                    (board.rightArrowKey.isPressed ? 1 : 0) - (board.leftArrowKey.isPressed ? 1 : 0),
                    (board.upArrowKey.isPressed ? 1 : 0) - (board.downArrowKey.isPressed ? 1 : 0)
                );
#else
            at = Input.mousePosition;
            isDown = Input.GetMouseButton(0);
            keys = new Vector2(
                (Input.GetKey(KeyCode.RightArrow) ? 1 : 0) - (Input.GetKey(KeyCode.LeftArrow) ? 1 : 0),
                (Input.GetKey(KeyCode.UpArrow) ? 1 : 0) - (Input.GetKey(KeyCode.DownArrow) ? 1 : 0)
            );
#endif
            if (!isDown)
            {
                float part = keys.x != 0 && keys.y != 0 ? 0.7f : 1;
                stage.StickX = keys.x * part;
                stage.StickY = keys.y * part;
            }
            view.Place(at.x, at.y, out float x, out float y);
            stage.Finger(isDown, x, y);
        }

        // ---- commands of the page and of a terminal

        /// <summary>Does what a command says, and answers. Each way into the game ends here.</summary>
        public Answer Do(Command c)
        {
            var a = new Answer { id = c.id, ok = true };
            switch (c.@do)
            {
                case "script":
                    // Without a text it is a game of the project.
                    if (c.code.Length == 0)
                        a.ok = Play(c.name);
                    else
                        a.ok = Begin(c.name, c.code, c.on, out a.text);
                    break;
                case "again":
                    game.Again();
                    break;
                case "run":
                    a.ok = game.Run(c.code, out a.text);
                    break;
                case "touch":
                    touch = c;
                    touched = 0;
                    break;
                case "look":
                    a.text =
                        "{\"game\":"
                        + Json.Of(game.Name)
                        + ",\"milliseconds\":"
                        + Json.Of((float)game.Milliseconds)
                        + ",\"steps\":"
                        + game.Steps
                        + ",\"calls\":"
                        + game.Calls
                        + ",\"state\":"
                        + game.State
                        + ",\"screen\":"
                        + stage.Look()
                        + "}";
                    break;
                case "games":
                    a.text = Texts();
                    break;
                case "rate":
                    SetRate((int)c.x);
                    break;
                case "engine":
#if WASM_BROWSER
                    isInBrowser = c.on;
                    javaScript = lua = null;
                    game.Renew();
#else
                    a.ok = !c.on;
                    a.text = "Project Settings > WebAssembly, tick \"The browser's engine\"";
#endif
                    break;
                default:
                    a.ok = false;
                    a.text = "no command " + c.@do;
                    break;
            }
            return a;
        }

        // The games with their texts, for the page.
        string Texts()
        {
            var all = new Dictionary<string, object>();
            foreach (string one in Games)
                if (Resources.Load<TextAsset>(one) is TextAsset file)
                    all[one] = file.text;
            return Json.Of(all);
        }

        void OnDestroy()
        {
            view.Destroy();
        }

#if UNITY_WEBGL && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")]
        static extern void ScriptGamesTell(string kind, string text);

        void OnEnable()
        {
            // Otherwise Unity takes each key of the page, and nobody could write into the script. The canvas has the keys while it has the focus.
            WebGLInput.captureAllKeyboardInput = false;
            Said += Tell;
            ScriptGamesTell("ready", "");
        }

        void OnDisable()
        {
            Said -= Tell;
        }

        static void Tell(string kind, string text)
        {
            ScriptGamesTell(kind, text);
        }

        // For the time on the page, once in a second.
        float told;

        void LateUpdate()
        {
            told += Time.unscaledDeltaTime;
            if (told < 1)
                return;
            told = 0;
            ScriptGamesTell("time", Json.Of((float)game.Milliseconds));
        }

        /// <summary>The page calls it: SendMessage("Script Games", "FromPage", json).</summary>
        public void FromPage(string json)
        {
            ScriptGamesTell("answer", JsonUtility.ToJson(Do(JsonUtility.FromJson<Command>(json))));
        }
#endif
#else
        void Start()
        {
            Debug.LogError("This sample needs Project Settings > WebAssembly, tick \"One class for all guests\"", this);
        }
#endif
    }
}
