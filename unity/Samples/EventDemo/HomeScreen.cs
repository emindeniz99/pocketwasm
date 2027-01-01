#if WASM_SAMPLE_UI && WASM_GUESTS && !WASM_NO_GUEST_SCRIPTS
using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PocketWasm.Samples.Events
{
    /// <summary>The game itself, as far as a demo of events needs one: a garden, the coins above it, and a button for each event. It shows a Garden, and knows no event.</summary>
    sealed class HomeScreen
    {
        const float FlySeconds = 0.6f;
        const int MostOfOne = 8, // pictures of one gift
            MostFlying = 24;

        // A button of an event.
        sealed class Shown
        {
            public RectTransform At;
            public Image Picture;
            public Text Words;
            public GameObject Point;
            public int Slot; // 0 is to the right, 1 to the left, 2 below the first one
        }

        // A picture on its way from the middle of the screen to where the player has such things.
        sealed class Flying
        {
            public RectTransform At;
            public RectTransform To;
            public Vector3 From;
            public float Time; // below 0 it waits
        }

        readonly Garden game;
        readonly Action<string> pressed;
        readonly GameObject home,
            windows,
            above;
        readonly Text coins,
            player;
        readonly RectTransform purse;
        readonly Text[] counts = new Text[Garden.Kinds.Length];
        readonly RectTransform[] plants = new RectTransform[Garden.Kinds.Length];
        readonly Dictionary<string, Shown> buttons = new Dictionary<string, Shown>();
        readonly List<Flying> flying = new List<Flying>();
        float scale; // for which the texts were drawn
        double counted = -1; // the coins as they are shown, on their way to those that are there

        /// <summary>Where windows stand: over the garden, and below the coins.</summary>
        public Transform Windows
        {
            get { return windows.transform; }
        }

        /// <param name="pressed">Hears the name of an event when the player presses its button.</param>
        public HomeScreen(Garden game, Action<string> pressed)
        {
            this.game = game;
            this.pressed = pressed;
            home = Canvas("Home", 0);
            windows = Canvas("Windows", 1);
            above = Canvas("Above", 2);
            if (EventSystem.current == null)
            {
                var input = new GameObject("EventSystem");
                input.AddComponent<EventSystem>();
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
                input.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
#else
                input.AddComponent<StandaloneInputModule>();
#endif
            }
            Transform at = home.transform;
            // From the back to the front.
            Make.Picture(Make.Wide(at, "Sky"), "", 0x7cc8ef);
            Make.Picture(Make.Wide(at, "Haze", 0.2f), "fade", 0xffffff, 0.9f);
            Make.Picture(Make.Place(at, "Sun", 60, -230, 200, 200, 0.5f, 1), "disc", 0xfff3b0);
            Make.Picture(Make.Place(at, "Hill", -330, 130, 1500, 1150, 0.5f, 0), "disc", 0xa6dba0);
            Make.Picture(Make.Place(at, "Hill", 480, 40, 1700, 1150, 0.5f, 0), "disc", 0x8fcf8b);
            Make.Picture(Make.Place(at, "Tree", -250, 760, 330, 330, 0.5f, 0), "tree");
            Make.Picture(Make.Place(at, "Tree", 330, 690, 210, 210, 0.5f, 0), "tree");
            RectTransform grass = Make.Wide(at, "Grass", 0, 0);
            grass.sizeDelta = new Vector2(0, 560);
            grass.anchoredPosition = new Vector2(0, 280);
            Make.Picture(grass, "", 0x6bb870);
            for (int i = 0; i < plants.Length; i++)
            {
                // Four beds, and three before them.
                float x = i < 4 ? (i - 1.5f) * 250 : (i - 5) * 250;
                RectTransform bed = Make.Place(at, "Bed", x, i < 4 ? 340 : 120, 232, 120, 0.5f, 0);
                Make.Box(bed, 0x7a4b2c, 44);
                Make.Box(Make.Place(bed, "Earth", 0, 8, 212, 92), 0x94603c, 36);
                plants[i] = Make.Place(bed, "Plant", 0, 66, 136, 136);
                Make.Picture(plants[i], Garden.Kinds[i]);
                RectTransform tag = Make.Place(bed, "Tag", 74, -34, 96, 52);
                Make.Box(tag, 0xfff4d6, 24);
                counts[i] = Make.Words(Make.Place(tag, "Count", 0, 0, 84, 48), 36, 0x5b2c0c);
            }
            purse = Make.Place(above.transform, "Purse", 145, -70, 260, 92, 0, 1);
            Make.Box(purse, 0x3b1d08, 46, 0.85f);
            Make.Picture(Make.Place(purse, "Coin", -82, 0, 80, 80), "coin");
            coins = Make.Words(Make.Place(purse, "Coins", 42, 0, 156, 62), 48, 0xffffff);
            player = Make.Words(Make.Place(at, "Player", 145, -142, 260, 46, 0, 1), 36, 0xffffff, true);
        }

        // 1080 wide on a phone, and at least 1200 high where the page has a wide place for the game.
        static GameObject Canvas(string name, int order)
        {
            var o = new GameObject(name, typeof(RectTransform));
            var canvas = o.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = order;
            var scaler = o.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 1200);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            o.AddComponent<GraphicRaycaster>();
            return o;
        }

        public void Frame(float seconds)
        {
            // When the game gets larger Unity only stretches the letters that it has: after the keyboard of a phone they stay coarse.
            float now = home.GetComponent<Canvas>().scaleFactor;
            if (now != scale)
                foreach (GameObject root in new[] { home, windows, above })
                foreach (Text text in root.GetComponentsInChildren<Text>(true))
                    text.SetAllDirty();
            scale = now;
            if (counted < 0 || Math.Abs(game.Coins - counted) < 1)
                counted = game.Coins;
            else
                counted += (game.Coins - counted) * Math.Min(1, seconds * 8);
            Write(coins, ((int)counted).ToString("N0", CultureInfo.InvariantCulture));
            Write(player, "Level " + game.Level);
            foreach (Garden.Gift one in game.Gifts)
                Fly(one);
            game.Gifts.Clear();
            Move(seconds);
            for (int i = 0; i < plants.Length; i++)
            {
                Write(counts[i], game.Has[i] == 0 ? "" : "×" + game.Has[i]);
                counts[i].transform.parent.gameObject.SetActive(game.Has[i] > 0);
                plants[i].gameObject.SetActive(game.Has[i] > 0);
            }
            ShowButtons();
        }

        /// <summary>Another player: his coins stand there at once.</summary>
        public void Forget()
        {
            counted = -1;
            foreach (Flying one in flying)
                UnityEngine.Object.Destroy(one.At.gameObject);
            flying.Clear();
        }

        // A text that is written makes Unity lay out its letters again.
        static void Write(Text to, string text)
        {
            if (to.text != text)
                to.text = text;
        }

        // ---- the buttons of the events, to the right and to the left

        void ShowButtons()
        {
            // A script can think of any number of names.
            while (Gone() is string name)
            {
                UnityEngine.Object.Destroy(buttons[name].At.gameObject);
                buttons.Remove(name);
            }
            foreach (Garden.EventButton b in game.Buttons)
            {
                if (!buttons.TryGetValue(b.Name, out Shown s))
                    buttons.Add(b.Name, s = NewButton(b.Name));
                if (!s.At.gameObject.activeSelf)
                {
                    // The first free place. The others stay where they are when one goes.
                    s.Slot = 0;
                    while (IsTaken(s.Slot))
                        s.Slot++;
                    bool isLeft = s.Slot % 2 == 1;
                    s.At.anchorMin = s.At.anchorMax = new Vector2(isLeft ? 0 : 1, 1);
                    s.At.anchoredPosition = new Vector2(isLeft ? 130 : -130, (isLeft ? -285 : -140) - s.Slot / 2 * 250);
                    s.At.gameObject.SetActive(true);
                }
                s.Picture.sprite = Pictures.Of(b.Picture);
                Write(s.Words, b.Text);
                s.Point.SetActive(b.Waits);
            }
        }

        string Gone()
        {
            foreach (KeyValuePair<string, Shown> one in buttons)
                if (!game.Buttons.Exists(b => b.Name == one.Key))
                    return one.Key;
            return null;
        }

        bool IsTaken(int slot)
        {
            foreach (KeyValuePair<string, Shown> one in buttons)
                if (one.Value.Slot == slot && one.Value.At.gameObject.activeSelf)
                    return true;
            return false;
        }

        Shown NewButton(string name)
        {
            RectTransform at = Make.Place(home.transform, "Event", 0, 0, 190, 190);
            at.gameObject.SetActive(false);
            Make.Box(at, 0xc98a3c, 52).raycastTarget = true;
            Image face = Make.Box(Make.Place(at, "Face", 0, 5, 176, 170), 0xfff4d6, 46);
            var b = at.gameObject.AddComponent<Button>();
            b.targetGraphic = face;
            b.onClick.AddListener(() => pressed(name));
            var s = new Shown { At = at };
            s.Picture = Make.Picture(Make.Place(at, "Picture", 0, 14, 124, 124), "gift");
            RectTransform tag = Make.Place(at, "Tag", 0, -88, 204, 56);
            Make.Box(tag, 0x5b2c0c, 26);
            s.Words = Make.Words(Make.Place(tag, "Text", 0, 0, 184, 46), 36, 0xffffff);
            s.Point = Make.Place(at, "Point", 80, 82, 46, 46).gameObject;
            Make.Picture((RectTransform)s.Point.transform, "disc", 0xe5484d);
            return s;
        }

        // ---- gifts fly to where the player has them

        void Fly(Garden.Gift gift)
        {
            int kind = Array.IndexOf(Garden.Kinds, gift.What),
                count = Math.Min(Math.Min(MostOfOne, gift.Count), MostFlying - flying.Count);
            for (int i = 0; i < count; i++)
            {
                RectTransform at = Make.Place(above.transform, "Gift", (i % 3 - 1) * 90, (i / 3 - 1) * 70, 110, 110);
                Make.Picture(at, gift.What);
                flying.Add(
                    new Flying
                    {
                        At = at,
                        To = kind < 0 ? purse : plants[kind],
                        From = at.position,
                        Time = -0.05f * i,
                    }
                );
            }
        }

        void Move(float seconds)
        {
            for (int i = flying.Count - 1; i >= 0; i--)
            {
                Flying f = flying[i];
                f.Time += seconds;
                float t = Math.Max(0, Math.Min(1, f.Time / FlySeconds)),
                    way = t * t * (3 - 2 * t);
                Vector3 to = f.To.position;
                f.At.position = new Vector3(f.From.x + (to.x - f.From.x) * way, f.From.y + (to.y - f.From.y) * way, 0);
                float size = 1.2f - way * 0.5f;
                f.At.localScale = new Vector3(size, size, 1);
                if (t < 1)
                    continue;
                UnityEngine.Object.Destroy(f.At.gameObject);
                flying.RemoveAt(i);
                f.To.localScale = new Vector3(1.25f, 1.25f, 1);
            }
            // What something came to gets back to its size.
            Shrink(purse, seconds);
            foreach (RectTransform one in plants)
                Shrink(one, seconds);
        }

        static void Shrink(RectTransform at, float seconds)
        {
            float size = Math.Max(1, at.localScale.x - seconds);
            at.localScale = new Vector3(size, size, 1);
        }

        public void Destroy()
        {
            foreach (GameObject one in new[] { home, windows, above })
                if (one != null)
                    UnityEngine.Object.Destroy(one);
        }
    }
}
#endif
