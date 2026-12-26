#if UNITY_5_3_OR_NEWER
// A whole small game for one event: put it on an object, give it NAME.VERSION.wasm and NAME.json as the panel saved them. Windows and buttons are those of OnGUI, for a first try on a phone.
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using WasmCore;
using WasmCore.Scripts;

#if UNITY_5_3_OR_NEWER
// Without these lines a WebGL build does not check arrays. The attribute is in Runtime/Checks.cs of the package, src/WasmCore/Checks.cs here: copy that file too, once.
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, true)]
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, true)]
#endif

namespace EventSample
{
    /// <summary>What NAME.json says. start: what the function start gets, as text, and startIs what it is: json, string, number, boolean, or nothing.</summary>
    [Serializable]
    public sealed class About
    {
        public string name = "",
            begins = "",
            ends = "",
            start = "",
            startIs = "";
        public int version;
        public ModuleFile module = new ModuleFile();
        public string[] functions = new string[0],
            optional = new string[0];

        public object[] Start()
        {
            return string.IsNullOrEmpty(startIs)
                ? new object[0]
                : new object[]
                {
                    startIs == "number" ? double.Parse(start, System.Globalization.CultureInfo.InvariantCulture)
                    : startIs == "boolean" ? start == "true"
                    : (object)start,
                };
        }
    }

    /// <summary>The module beside NAME.json. sha256: that of the file, in small letters.</summary>
    [Serializable]
    public sealed class ModuleFile
    {
        public string file = "",
            sha256 = "";
    }

    /// <summary>What the player has. given: of each event, the last giving that is in here.</summary>
    [Serializable]
    public sealed class Owned
    {
        public int coins;
        public string[] bag = new string[0],
            bought = new string[0],
            given = new string[0];
    }

    public sealed class DemoGame : UnityGame, IEventViews, IEventHappenings, IEventScreens, IEventStatistics
    {
        public WasmFile module;
        public TextAsset about;

        [Tooltip("For a try: also before the event begins and after its end")]
        public bool anyTime;

        [Header("What the player reads")]
        public string gem = "gem";
        public string gems = "gems",
            skin = "skin",
            skins = "skins",
            coinsWord = "coins",
            closeWord = "Close",
            payWord = "Pay",
            noEvent = "No event",
            notNow = "not now";
        public string playerName = "Ayşe";
        public int level = 12,
            coins = 1000;

        Owned owned = new Owned();
        bool changed;
        EventHost host;
        JzScript script;
        Offer offer;
        string badge,
            wrong;
        double offerLeft,
            badgeLeft;
        WindowContent window;
        Action<int> answer;

        public override string PlayerName
        {
            get { return playerName; }
        }
        public override int Level
        {
            get { return level; }
        }
        public override int Coins
        {
            get { return owned.coins; }
        }
        public override string[] Bought
        {
            get { return owned.bought; }
        }

        public override string NameOf(Item[] items)
        {
            return string.Join(
                ", ",
                Array.ConvertAll(items, one =>
                    one.count
                    + " "
                    + (
                        one.kind == "gold" ? coinsWord
                        : one.kind == "gem"
                            ? one.count == 1 ? gem
                                : gems
                        : one.kind == "skin"
                            ? one.count == 1 ? skin
                                : skins
                        : one.kind
                    )
                )
            );
        }

        public override void Pay(int price)
        {
            owned.coins -= price;
            changed = true;
        }

        public override void AskToPay(int price, Action<bool> answer)
        {
            var question = new WindowContent { buttons = new[] { payWord }, price = price };
            ShowWindow(question, place => answer(place == 0));
        }

        // The coin of the game, which no text of an event can imitate, is a word here.
        string Priced(string text, double price)
        {
            return price > 0 ? text + "  [" + price + " " + coinsWord + "]" : text;
        }

        // The things and the name of the giving are saved in one step, with what was paid just before.
        public override void Give(string giving, Item[] items)
        {
            if (Array.IndexOf(owned.given, giving) >= 0)
                return;
            var given = new List<string>(owned.given);
            given.RemoveAll(one =>
                one.StartsWith(giving.Substring(0, giving.IndexOf('/') + 1), StringComparison.Ordinal)
            );
            given.Add(giving);
            owned.given = given.ToArray();
            foreach (Item item in items)
                if (item.kind == "gold")
                    owned.coins += item.count;
                else
                    owned.bag = More(owned.bag, item.count + " " + item.kind);
            Keep();
        }

        public override void Sold(string offer)
        {
            owned.bought = More(owned.bought, offer);
            changed = true;
        }

        static string[] More(string[] all, string one)
        {
            Array.Resize(ref all, all.Length + 1);
            all[all.Length - 1] = one;
            return all;
        }

        // No event has a name with a dot.
        void Keep()
        {
            Save("demo.player", Write(owned));
            changed = false;
        }

        public override void ShowOffer(Offer offer, double secondsLeft)
        {
            this.offer = offer;
            offerLeft = secondsLeft;
        }

        public override void HideOffer(string id)
        {
            offer = null;
        }

        public override void ShowBadge(string text, double secondsLeft)
        {
            badge = text;
            badgeLeft = secondsLeft;
        }

        public override void HideBadge()
        {
            badge = null;
        }

        public override void ShowWindow(WindowContent content, Action<int> answer)
        {
            window = content;
            this.answer = answer;
        }

        // ---- version 2: building-blocks.md

        Part view;
        Action<string, string> used;
        double viewAt;
        readonly Dictionary<string, Vector2> scrolled = new Dictionary<string, Vector2>();

        string viewOf;

        public void ShowView(string eventName, Part view, Action<string, string> used)
        {
            // Another event is over, and this one's window stays.
            if (view == null && viewOf != eventName)
                return;
            viewOf = eventName;
            this.view = view;
            this.used = used;
            viewAt = Time.realtimeSinceStartup;
        }

        public string[] Happenings
        {
            get { return new[] { "levelWon", "levelLost", "coinsSpent" }; }
        }

        // A real game goes there.
        public bool OpenScreen(string name, string data)
        {
            wrong = "goes to " + name + " " + data;
            return true;
        }

        public void Track(string eventName, int version, string name, Fact[] facts)
        {
            Debug.Log("counts " + eventName + " " + version + " " + name + " " + Write(new FactList { list = facts }));
        }

        // The plainest form of each part. The moves are left out here.
        void Draw(Part p)
        {
            switch (p.kind)
            {
                case "column":
                    GUILayout.BeginVertical();
                    p.Parts.ForEach(Draw);
                    GUILayout.EndVertical();
                    break;
                case "row":
                    double all = 0;
                    foreach (Part one in p.Parts)
                        all += one.share;
                    GUILayout.BeginHorizontal();
                    foreach (Part one in p.Parts)
                    {
                        GUILayout.BeginVertical(GUILayout.MaxWidth((float)(one.share / all * width)));
                        Draw(one);
                        GUILayout.EndVertical();
                    }
                    GUILayout.EndHorizontal();
                    break;
                case "scroll":
                    scrolled.TryGetValue(p.id ?? "", out Vector2 at);
                    scrolled[p.id ?? ""] = GUILayout.BeginScrollView(at, GUILayout.MaxHeight(250));
                    p.Parts.ForEach(Draw);
                    GUILayout.EndScrollView();
                    break;
                case "tabs":
                    int open = Math.Max(0, Math.Min((int)p.value, p.Parts.Count - 1)),
                        next = GUILayout.Toolbar(open, p.Parts.ConvertAll(one => one.text ?? "").ToArray());
                    if (next != open && !string.IsNullOrEmpty(p.id))
                        used(p.id, next + "");
                    if (open < p.Parts.Count)
                        Draw(p.Parts[open]);
                    break;
                case "text":
                    GUILayout.Label(p.text);
                    break;
                case "picture":
                    if (Pictures.TryGetValue(p.picture ?? "", out Texture2D picture))
                        GUILayout.Label(picture, GUILayout.MaxHeight(200));
                    break;
                case "button":
                    if (GUILayout.Button(Priced(p.text, p.price), GUILayout.MinHeight(40)))
                        used(p.id, "");
                    break;
                case "bar":
                    Rect r = GUILayoutUtility.GetRect(10, 18);
                    GUI.Box(r, "");
                    GUI.Box(new Rect(r.x, r.y, r.width * (float)p.value, r.height), "");
                    break;
                case "field":
                    string now = GUILayout.TextField(p.text ?? "", 200);
                    if (now != (p.text ?? ""))
                        used(p.id, now);
                    break;
                case "clock":
                    GUILayout.Label(Clock(p.value - (Time.realtimeSinceStartup - viewAt)));
                    break;
            }
        }

        float width;

        void Start()
        {
            Try(() =>
            {
                string kept = Load("demo.player");
                if (kept != null)
                    owned = Read<Owned>(kept);
                else
                    owned.coins = coins;
            });
            // Without a file, another script calls Begin when it has one from the server.
            if (module != null && about != null)
                Try(() => Begin(new Module(module.Bytes), about.text));
        }

        /// <summary>Begins an event: NAME.VERSION.wasm, and the text of NAME.json.</summary>
        public void Begin(Module wasm, string json)
        {
            Try(() =>
            {
                var what = JsonUtility.FromJson<About>(json);
                DateTime now = DateTime.UtcNow;
                if (
                    !anyTime
                    && (
                        !string.IsNullOrEmpty(what.begins) && now < Moment(what.begins)
                        || !string.IsNullOrEmpty(what.ends) && now >= Moment(what.ends)
                    )
                )
                {
                    wrong = notNow;
                    return;
                }
                var rules = new EventRules { May = what.functions, Optional = what.optional };
                host = new EventHost(what.name, this, rules) { Version = what.version };
                script = new JzScript(
                    wasm,
                    host.Functions,
                    new Limits { Fuel = rules.Steps, Bytes = rules.Megabytes << 20 }
                );
                script.Log = (level, line) => Debug.Log(line);
                script.Unhandled = e =>
                {
                    Say(e);
                };
                host.Begin(script);
                script.Call("start", what.Start());
            });
        }

        void OnDestroy()
        {
            host?.End();
        }

        static DateTime Moment(string text)
        {
            return DateTime.Parse(
                text,
                System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.AdjustToUniversal
                    | System.Globalization.DateTimeStyles.AssumeUniversal
            );
        }

        void Update()
        {
            if (changed)
                Try(Keep);
            if (host == null)
                return;
            offerLeft -= Time.unscaledDeltaTime;
            if (badgeLeft >= 0)
                badgeLeft = Math.Max(0, badgeLeft - Time.unscaledDeltaTime);
            Try(() => host.Advance(Time.unscaledDeltaTime * 1000));
        }

        // For the person who tries it: on the screen, and in the Console what the server gets. The panel finds the line with it. The event goes on.
        void Say(ScriptException e)
        {
            wrong = e.Message;
            Debug.LogWarning(e.Name + ": " + e.Message + "\n" + script.Report(e));
            host?.Failed(e);
        }

        // The event ends and the game goes on.
        void Try(Action act)
        {
            try
            {
                act();
            }
            catch (ScriptException e)
            {
                Say(e);
            }
            catch (Exception e)
                when (e is WasmTrap
                    || e is IOException
                    || e is UnauthorizedAccessException
                    || e is ArgumentException
                    || e is FormatException
                    || e is InvalidOperationException
                )
            {
                wrong = e.Message;
                host?.Failed(e);
                host?.End();
                host = null;
                offer = null;
                badge = null;
                window = null;
                view = null;
                if (script != null)
                    Debug.LogWarning(script.Report(e));
                Debug.LogWarning(e.Message);
            }
        }

        static string Clock(double seconds)
        {
            return TimeSpan.FromSeconds(Math.Max(0, Math.Floor(seconds))).ToString("c");
        }

        void OnGUI()
        {
            float scale = Mathf.Max(1, Screen.height / 640f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
            GUILayout.BeginArea(new Rect(10, 40, Screen.width / scale - 20, Screen.height / scale - 50));
            GUILayout.Label(playerName + ", " + owned.coins + " " + coinsWord + "  " + string.Join(", ", owned.bag));
            if (wrong != null)
                GUILayout.Label((host == null ? noEvent + ": " : "") + wrong);
            if (badge != null)
            {
                string text = badge + (badgeLeft >= 0 ? " " + Clock(badgeLeft) : "");
                // Not every event does something when the player touches it.
                if (window != null || host == null || !script.Has("touched"))
                    GUILayout.Box(text);
                else if (GUILayout.Button(text))
                    Try(host.Touched);
            }
            // For a try: what the game itself tells.
            if (host != null && script != null && script.Has("happened") && GUILayout.Button("Win a level"))
                Try(() => host.Tell("levelWon", level));
            if (window == null && view != null)
            {
                width = Screen.width / scale - 20;
                Action<string, string> now = used;
                // Above the parts: below them, many parts push it off the screen.
                if (GUILayout.Button(closeWord))
                    now("close", "");
                Draw(view);
            }
            else if (window != null)
            {
                WindowContent now = window;
                if (!string.IsNullOrEmpty(now.picture) && Pictures.TryGetValue(now.picture, out Texture2D picture))
                    GUILayout.Label(picture, GUILayout.MaxHeight(200));
                GUILayout.Label(now.title);
                GUILayout.Label(now.text);
                for (int i = 0; i <= now.buttons.Length; i++)
                    if (
                        GUILayout.Button(
                            i < now.buttons.Length ? Priced(now.buttons[i], i == 0 ? now.price : 0) : closeWord,
                            GUILayout.MinHeight(40)
                        )
                    )
                    {
                        window = null;
                        answer(i < now.buttons.Length ? i : -1);
                        break;
                    }
            }
            else if (
                offer != null
                && host != null
                && GUILayout.Button(
                    offer.title + ", " + offer.price + " " + coinsWord + "  " + Clock(offerLeft),
                    GUILayout.MinHeight(60)
                )
            )
                Try(host.Touched);
            GUILayout.EndArea();
        }
    }
}
#endif
