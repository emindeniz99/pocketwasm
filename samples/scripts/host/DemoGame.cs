#if UNITY_5_3_OR_NEWER
// A whole small game for one event: put it on an object, give it NAME.wasm and NAME.json as the panel saved them. Windows and buttons are those of OnGUI, for a first try on a phone.
using System;
using System.Collections.Generic;
using UnityEngine;
using WasmCore;
using WasmCore.Scripts;

namespace EventSample
{
    /// <summary>What NAME.json says. start: what the function start gets, as text.</summary>
    [Serializable]
    public sealed class About
    {
        public string name = "",
            begins = "",
            ends = "",
            start = "";
        public string[] functions = new string[0];
    }

    public sealed class DemoGame : UnityGame
    {
        public WasmFile module;
        public TextAsset about;
        public string playerName = "Ayşe";
        public int level = 12,
            coins = 1000;

        readonly List<string> bought = new List<string>(),
            bag = new List<string>();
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
            get { return coins; }
        }
        public override string[] Bought
        {
            get { return bought.ToArray(); }
        }

        public override void Pay(int price)
        {
            coins -= price;
        }

        public override void Give(Item item)
        {
            if (item.kind == "gold")
                coins += item.count;
            else
                bag.Add(item.count + " " + item.kind);
        }

        public override void Sold(string offer)
        {
            bought.Add(offer);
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

        void Start()
        {
            Try(() =>
            {
                var what = JsonUtility.FromJson<About>(about.text);
                DateTime now = DateTime.UtcNow;
                if (
                    !string.IsNullOrEmpty(what.begins) && now < Moment(what.begins)
                    || !string.IsNullOrEmpty(what.ends) && now >= Moment(what.ends)
                )
                {
                    wrong = "not now";
                    return;
                }
                host = new EventHost(what.name, this, new EventRules { May = what.functions });
                script = new JzScript(
                    new Module(module.Bytes),
                    host.Functions,
                    new Limits { Fuel = 20000000, Bytes = 16 << 20 }
                );
                script.Log = (level, line) => Debug.Log(line);
                script.Unhandled = e => Debug.LogWarning(e.Name + ": " + e.Message);
                host.Begin(script);
                if (string.IsNullOrEmpty(what.start))
                    script.Call("start");
                else
                    script.Call("start", what.start);
            });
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
            if (host == null)
                return;
            offerLeft -= Time.unscaledDeltaTime;
            if (badgeLeft >= 0)
                badgeLeft = Math.Max(0, badgeLeft - Time.unscaledDeltaTime);
            Try(() => host.Advance(Time.unscaledDeltaTime * 1000));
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
                Debug.LogWarning(e.Name + ": " + e.Message);
            }
            catch (Exception e) when (e is WasmTrap || e is ArgumentException || e is InvalidOperationException)
            {
                wrong = e.Message;
                host?.End();
                host = null;
                offer = null;
                badge = null;
                window = null;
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
            GUILayout.Label(playerName + ", " + coins + " coins  " + string.Join(", ", bag.ToArray()));
            if (wrong != null)
                GUILayout.Label("No event: " + wrong);
            if (badge != null)
                GUILayout.Box(badge + (badgeLeft >= 0 ? " " + Clock(badgeLeft) : ""));
            if (window != null)
            {
                WindowContent now = window;
                if (!string.IsNullOrEmpty(now.picture) && Pictures.TryGetValue(now.picture, out Texture2D picture))
                    GUILayout.Label(picture, GUILayout.MaxHeight(200));
                GUILayout.Label(now.title);
                GUILayout.Label(now.text);
                for (int i = 0; i <= now.buttons.Length; i++)
                    if (GUILayout.Button(i < now.buttons.Length ? now.buttons[i] : "Close", GUILayout.MinHeight(40)))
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
                    offer.title + ", " + offer.price + " coins  " + Clock(offerLeft),
                    GUILayout.MinHeight(60)
                )
            )
                Try(() => script.Call("touched"));
            GUILayout.EndArea();
        }
    }
}
#endif
