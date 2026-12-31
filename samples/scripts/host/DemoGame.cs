#nullable disable
#if UNITY_5_3_OR_NEWER
// A whole small game for one event: put it on an object, give it NAME.VERSION.wasm and NAME.json as the panel saved them. Windows and buttons are those of OnGUI, for a first try on a phone: the first one after a start holds a small phone for 0.8 seconds, so make those of your game with something else (docs/live-game.md).
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using PocketWasm;
using PocketWasm.Scripts;

#if UNITY_5_3_OR_NEWER
// Without these lines a WebGL build does not check arrays. The attribute is in Runtime/Checks.cs of the package, src/PocketWasm/Checks.cs here: copy that file too, once.
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, true)]
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, true)]
#endif

namespace EventSample
{
    /// <summary>What the player has. given: the names of all givings that are in here.</summary>
    [Serializable]
    public sealed class Owned
    {
        public int coins;
        public string[] bag = new string[0],
            bought = new string[0],
            given = new string[0];
    }

    public sealed class DemoGame
        : UnityGame,
            IEventViews,
            IEventHappenings,
            IEventScreens,
            IEventStatistics,
            IEventReminders,
            IEventAds,
            IEventSharing,
            IEventRating,
            IEventVibration,
            IEventStage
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
            adWord = "Here is an ad",
            watchedWord = "Watch to the end",
            noEvent = "No event",
            notNow = "not now";
        public string playerName = "Ayşe";
        public int level = 12,
            coins = 1000;

        Owned owned = new Owned();
        bool changed,
            isRead;
        EventHost host;
        JzScript script;
        Offer offer;
        string badge,
            wrong;
        double offerLeft,
            badgeLeft,
            until = double.MaxValue;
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
            ShowWindow(null, question, place => answer(place == 0));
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
            string[] given = owned.given,
                bag = owned.bag;
            int coins = owned.coins;
            // All of them stay: an older file of an event, or another phone, may ask for one again.
            owned.given = More(given, giving);
            foreach (Item item in items)
                if (item.kind == "gold")
                    owned.coins += item.count;
                else
                    owned.bag = More(owned.bag, item.count + " " + item.kind);
            try
            {
                Keep();
            }
            catch
            {
                // The event asks again. A name that only the memory knows would let it note this one as given.
                owned.given = given;
                owned.bag = bag;
                owned.coins = coins;
                throw;
            }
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
            // The file could not be read: nothing goes over it.
            if (!isRead)
                throw new IOException("the player is not read yet");
            Save("demo.player", Write(owned));
            changed = false;
        }

        public override void ShowOffer(string eventName, Offer offer, double secondsLeft)
        {
            this.offer = offer;
            offerLeft = secondsLeft;
        }

        public override void HideOffer(string eventName, string id)
        {
            offer = null;
        }

        public override void ShowBadge(string eventName, string text, double secondsLeft)
        {
            badge = text;
            badgeLeft = secondsLeft;
        }

        public override void HideBadge(string eventName)
        {
            badge = null;
        }

        public override void ShowWindow(string eventName, WindowContent content, Action<int> answer)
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

        // ---- version 3: building-blocks.md, groups 7 and 8. Each of these says on the screen what a real game does.

        // Unity's package Mobile Notifications goes here.
        public bool Remind(string eventName, string id, string text, double seconds)
        {
            wrong = "in " + Clock(seconds) + ": " + text;
            return true;
        }

        public void Forget(string eventName, string id)
        {
            wrong = null;
        }

        // Your ad service. This one is a window.
        public void ShowAd(string place, Action<string> answer)
        {
            if (window != null)
            {
                answer("none");
                return;
            }
            var ad = new WindowContent { title = adWord, buttons = new[] { watchedWord } };
            ShowWindow(null, ad, button => answer(button == 0 ? "watched" : "closed"));
        }

        // Unity has no window of the phone for this: a plugin has. The text goes to where a player can paste it.
        public void Share(string text, string picture, Action<bool> answer)
        {
            GUIUtility.systemCopyBuffer = text;
            wrong = text;
            answer(true);
        }

        // On iOS UnityEngine.iOS.Device.RequestStoreReview, on Android Google's plugin.
        public void AskForRating()
        {
            wrong = "*****";
        }

        // Handheld.Vibrate has one strength, and Unity then asks for the permission on Android.
        public void Vibrate(bool isStrong)
        {
            Debug.Log(isStrong ? "vibrates" : "vibrates a little");
        }

        sealed class Thing
        {
            public string Asset,
                Place;
            public Action Touched;
        }

        // A real scene has UnityStage. Here a thing is a button with its picture and the name of its place.
        readonly Dictionary<object, Thing> stage = new Dictionary<object, Thing>();

        public void Put(object thing, string asset, string place, Action touched, Action<bool> answer)
        {
            stage[thing] = new Thing
            {
                Asset = asset,
                Place = place,
                Touched = touched,
            };
            answer(true);
        }

        public void Move(object thing, string place, double seconds)
        {
            if (stage.TryGetValue(thing, out Thing one))
                one.Place = place;
        }

        public void Play(object thing, string animation)
        {
            Debug.Log("plays " + animation);
        }

        public void TakeAway(object thing)
        {
            stage.Remove(thing);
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
            Try(ReadBag);
            // Without a file, another script calls Begin when it has one from the server.
            if (module != null && about != null)
                Try(() => Begin(module.Module, about.text));
        }

        // When another program has the file just now, no event begins: it would save a bag with nothing but its own things over it.
        void ReadBag()
        {
            if (isRead)
                return;
            string kept = Load("demo.player");
            if (kept != null)
                owned = Read<Owned>(kept);
            else
                owned.coins = coins;
            isRead = true;
        }

        /// <summary>Begins an event: NAME.VERSION.wasm, and the text of NAME.json.</summary>
        public void Begin(Module wasm, string json)
        {
            Try(() => Begin(wasm, JsonUtility.FromJson<About>(json)));
        }

        /// <summary>The same with what <see cref="UnityGame.Follow"/> gave.</summary>
        public void Begin(Module wasm, About what)
        {
            Try(() =>
            {
                ReadBag();
                if (!anyTime && !what.IsOn(Now))
                {
                    wrong = notNow;
                    return;
                }
                // One at a time: UnityEvents.cs runs many.
                End();
                EndsAt(what);
                EventRules rules = what.Rules();
                host = new EventHost(what.name, this, rules) { Version = what.version };
                script = new JzScript(
                    wasm,
                    host.Functions,
                    new Limits { Fuel = rules.Steps, Bytes = rules.Megabytes << 20 }
                );
                script.Log = (level, line) => Debug.Log(line);
                if (HasServerTime)
                    script.Clock = () => Now;
                script.Unhandled = e =>
                {
                    Say(e);
                };
                host.Begin(script);
                script.Call("start", what.Start());
            });
        }

        /// <summary>When the open event ends, by a newer order for it: a team takes an event back with an end that is now.</summary>
        public void EndsAt(About what)
        {
            until = anyTime ? double.MaxValue : what.Until;
        }

        void OnDestroy()
        {
            host?.End();
        }

        // Nothing of the event stays.
        void End()
        {
            host?.End();
            host = null;
            offer = null;
            badge = null;
            window = null;
            view = null;
        }

        void Update()
        {
            if (changed)
                Try(Keep);
            if (host == null)
                return;
            // A game can stay open for days.
            if (Now >= until)
            {
                End();
                wrong = notNow;
                return;
            }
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
                End();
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
            Action touch = null;
            foreach (Thing one in stage.Values)
                if (GUILayout.Button(one.Asset + " (" + one.Place + ")", GUILayout.MinHeight(40)))
                    touch = one.Touched;
            touch?.Invoke();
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
