// The .asmdef beside this file sets WASM_SAMPLE_UI when the project has the package Unity UI, and WASM_SAMPLE_TMP when it has TextMeshPro.
#if WASM_SAMPLE_UI && WASM_GUESTS && !WASM_NO_GUEST_SCRIPTS
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.UI;

namespace PocketWasm.Samples
{
    /// <summary>
    /// Windows that a designer makes and a script fills, as "windows": prefabs with <see cref="WindowParts"/>, from the app or from a server. One object for each run of a script; Dispose takes all of its windows away.
    /// What a player does comes to one function of the script, onWindow(window, part, number): "buy" and 0 for a button, "sound" and 1 for a switch, "offers/buy" and 2 for a button in the third row, and "opened" and "closed" for the window itself.
    /// A part is "title", or "offers/2/title" for one in the third row of a list.
    /// </summary>
    [Guest("windows")]
    public sealed partial class Windows : IDisposable
    {
        const int MostWindows = 20,
            MostRows = 200,
            MostLetters = 10000, // in one text, for Unity makes some hundred bytes of each
            MostEvents = 100; // that wait for the script

        // One object of a prefab, with what Unity has on it.
        sealed class Part
        {
            public readonly GameObject Object;
            public readonly RectTransform? At; // nothing for what is no Unity UI, such as particles
            public readonly Text? Words;
#if WASM_SAMPLE_TMP
            public readonly TMPro.TMP_Text? Letters;
#endif
            public readonly bool IsPicture; // and nothing to press: a button is a picture too, and a script means its text

            // As the designer placed it, from the first time that it moves.
            public Vector2 Home;
            public Vector3 HomeSize;
            public float HomeTurn;
            public bool HasHome;
            public CanvasGroup? Group;
            public readonly Act?[] Movers = new Act?[5]; // the step that has each value now

            // Of a list.
            public WindowParts? Row;
            public readonly List<Parts> Rows = new List<Parts>();
            public int RowCount;

            public Part(GameObject o)
            {
                Object = o;
                At = o.transform as RectTransform;
                var own = o.GetComponent<Graphic>();
                IsPicture = (own is Image || own is RawImage) && o.GetComponent<Selectable>() == null;
                if (IsPicture)
                    return;
                Words = o.GetComponentInChildren<Text>(true);
#if WASM_SAMPLE_TMP
                Letters = o.GetComponentInChildren<TMPro.TMP_Text>(true);
#endif
            }
        }

        // The parts of a window or of a row, by name.
        sealed class Parts
        {
            public readonly GameObject Root;
            public readonly Part Whole; // the same one each time, for it knows where it was placed
            public readonly Dictionary<string, Part> Known = new Dictionary<string, Part>();

            public Parts(WindowParts from)
            {
                Root = from.gameObject;
                Whole = new Part(Root);
                // An object with two names is one part, for two movements shall not pull at it.
                var all = new Dictionary<GameObject, Part> { { Root, Whole } };
                foreach (WindowParts.Part p in from.Parts)
                    if (p.Object != null && !Known.ContainsKey(p.Name))
                    {
                        if (!all.TryGetValue(p.Object, out Part? part))
                            all.Add(p.Object, part = new Part(p.Object));
                        Known.Add(p.Name, part);
                    }
            }
        }

        sealed class Window
        {
            public int Id;
            public string Name = "";
            public Parts Parts = null!;
            public bool Dims,
                GoesBack;
        }

        readonly Transform canvas;
        readonly GameObject dim;
        readonly List<Window> shown = new List<Window>(),
            waiting = new List<Window>();
        int last;

        // What the script has not heard yet.
        sealed class Told
        {
            public int Window;
            public string Part = "";
            public double Number;
        }

        readonly List<Told> told = new List<Told>();

        /// <summary>Finds a picture that neither the window's file nor Resources has, such as in an atlas of the game.</summary>
        [GuestHidden]
        public Func<string, Sprite?>? Pictures;

        /// <param name="canvas">Below which windows stand.</param>
        public Windows(Transform canvas)
        {
            this.canvas = canvas;
#if UNITY_EDITOR && WASM_SAMPLE_TMP
            // Here, and not in the build of the app: this package does not touch how Unity builds a game.
            if (Resources.Load<TMPro.TMP_Settings>("TMP Settings") == null)
                Debug.LogWarning(
                    "In an app from this project, windows from a server show no texts of TextMeshPro: choose Window > TextMeshPro > Import TMP Essential Resources before the release. After it nobody can repair that. When you never want such texts, this is no mistake."
                );
#endif
            dim = new GameObject("Dim", typeof(RectTransform));
            Fill((RectTransform)dim.transform, canvas);
            dim.AddComponent<Image>().color = new Color(0, 0, 0, 0.6f);
            dim.SetActive(false);
        }

        static void Fill(RectTransform r, Transform parent)
        {
            r.SetParent(parent, false);
            r.anchorMin = new Vector2(0, 0);
            r.anchorMax = new Vector2(1, 1);
            r.offsetMin = r.offsetMax = new Vector2(0, 0);
        }

        // ---- open and close

        /// <summary>Opens a window and gives its number. It has to be loaded, or in Resources. When another one is open it waits for its turn, and "opened" comes when it is there; fill it before. now: it comes at once, over the others.</summary>
        public int Open(string name, bool now = false)
        {
            GameObject prefab = Loaded(name)
                ?? throw new InvalidOperationException("no window " + name + " is loaded: await load first");
            if (shown.Count + waiting.Count >= MostWindows)
                throw new InvalidOperationException(MostWindows + " windows are open or wait already");
            if (canvas == null)
                throw new InvalidOperationException("the game has destroyed the canvas of the windows");
            GameObject root = UnityEngine.Object.Instantiate(prefab, canvas, false);
            root.SetActive(false);
            var list = root.GetComponent<WindowParts>();
            var w = new Window
            {
                Id = ++last,
                Name = name,
                Parts = new Parts(list),
                Dims = list.Dims,
                GoesBack = list.GoesBack,
            };
            // The row of a list is there for the designer to see.
            foreach (WindowParts row in root.GetComponentsInChildren<WindowParts>(true))
                if (row != list)
                    row.gameObject.SetActive(false);
            foreach (KeyValuePair<string, Part> p in w.Parts.Known)
                Hear(w.Id, p.Key, () => 0, p.Value.Object);
            if (now || shown.Count == 0)
                Show(w);
            else
                waiting.Add(w);
            return w.Id;
        }

        void Show(Window w)
        {
            shown.Add(w);
            w.Parts.Root.SetActive(true);
            w.Parts.Root.transform.SetAsLastSibling();
            Dim();
            Tell(w.Id, "opened", 0);
        }

        // The dark layer lies right below the uppermost window that wants one.
        void Dim()
        {
            if (dim == null)
                return; // the game took it away with its canvas
            Window? over = null;
            foreach (Window w in shown)
                if (w.Dims)
                    over = w;
            dim.SetActive(over != null);
            if (over == null)
                return;
            dim.transform.SetAsLastSibling();
            for (int i = shown.IndexOf(over); i < shown.Count; i++)
                shown[i].Parts.Root.transform.SetAsLastSibling();
        }

        /// <summary>Closes a window. One that is gone already is no error. When the player does it, with a part "close" or the back key, "closed" comes to onWindow.</summary>
        public void Close(int window)
        {
            Window? w = shown.Find(x => x.Id == window) ?? waiting.Find(x => x.Id == window);
            if (w == null)
                return;
            shown.Remove(w);
            waiting.Remove(w);
            EndMoves(w);
            if (w.Parts.Root != null)
                UnityEngine.Object.Destroy(w.Parts.Root);
            if (shown.Count == 0 && waiting.Count > 0)
            {
                Window next = waiting[0];
                waiting.RemoveAt(0);
                Show(next);
            }
            else
                Dim();
        }

        void CloseByPlayer(int window)
        {
            Tell(window, "closed", 0);
            Close(window);
        }

        /// <summary>Whether a window is on the screen.</summary>
        public bool IsOpen(int window)
        {
            return shown.Exists(x => x.Id == window && x.Parts.Root != null);
        }

        /// <summary>The back key: closes the uppermost window. False: none is open, and the key is for the game. A window whose prefab says no stays, and the key does nothing.</summary>
        [GuestHidden]
        public bool Back()
        {
            if (shown.Count == 0)
                return false;
            Window top = shown[shown.Count - 1];
            if (top.GoesBack)
                CloseByPlayer(top.Id);
            return true;
        }

        // ---- fill

        /// <summary>Writes a text into a part, or into the first text below it, as in a button.</summary>
        public void Text(int window, string part, string words)
        {
            Part p = Find(window, part);
            if (!Write(p, words))
                throw new InvalidOperationException("the part " + part + " has no text");
        }

        static bool Write(Part p, string words)
        {
            if (words.Length > MostLetters)
                throw new ArgumentException(
                    "a text of " + words.Length + " letters, and " + MostLetters + " are the most"
                );
            if (p.Words != null)
                p.Words.text = words;
#if WASM_SAMPLE_TMP
            else if (p.Letters != null)
                p.Letters.text = words;
#endif
            else
                return false;
            return true;
        }

        /// <summary>Puts a picture into a part, by its name in the file of the window or in Resources. An empty name takes it away.</summary>
        public void Picture(int window, string part, string name)
        {
            Put(Get(window), Find(window, part), name);
        }

        void Put(Window w, Part p, string name)
        {
            Sprite? sprite = null;
            if (name.Length > 0)
                sprite = InFile(w.Name, name)
                    ?? Resources.Load<Sprite>(name)
                    ?? Pictures?.Invoke(name)
                    ?? throw new InvalidOperationException("no picture " + name + " for the window " + w.Name);
            var graphic = p.Object.GetComponent<Graphic>();
            if (graphic is Image image)
                image.sprite = sprite;
            else if (graphic is RawImage raw)
                raw.texture = sprite == null ? null : sprite.texture;
            else
                throw new InvalidOperationException("the part " + p.Object.name + " has no Image");
            // Without a picture Unity draws a white box.
            graphic.enabled = sprite != null;
        }

        /// <summary>Colours a part: its picture, or its text when it is none. White shows a picture as it was drawn.</summary>
        /// <param name="color">As on a web page: #ff8800, or #ff880080 to let half of what lies behind through.</param>
        public void Color(int window, string part, string color)
        {
            Part p = Find(window, part);
            var graphic = p.Object.GetComponent<Graphic>();
            if (graphic == null)
                graphic = p.Words;
#if WASM_SAMPLE_TMP
            if (graphic == null)
                graphic = p.Letters;
#endif
            if (graphic == null)
                throw new InvalidOperationException("the part " + part + " has nothing to colour");
            if (
                (color.Length != 7 && color.Length != 9)
                || color[0] != '#'
                || !uint.TryParse(
                    color.Substring(1),
                    NumberStyles.AllowHexSpecifier,
                    CultureInfo.InvariantCulture,
                    out uint c
                )
            )
                throw new InvalidOperationException("the colour " + color + " is not written as #ff8800 or #ff880080");
            if (color.Length == 7)
                c = c << 8 | 255;
            graphic.color = new Color(
                (c >> 24) / 255f,
                (c >> 16 & 255) / 255f,
                (c >> 8 & 255) / 255f,
                (c & 255) / 255f
            );
        }

        /// <summary>Shows a part, or hides it.</summary>
        public void Show(int window, string part, bool on = true)
        {
            Find(window, part).Object.SetActive(on);
        }

        /// <summary>Whether a player can press a part: a button, a switch, a field.</summary>
        public void Enable(int window, string part, bool on = true)
        {
            Selectable? s = Find(window, part).Object.GetComponent<Selectable>();
            if (s == null)
                throw new InvalidOperationException("the part " + part + " is nothing to press");
            s.interactable = on;
        }

        /// <summary>Sets a switch, 0 or 1, a slider, or how much of a picture is there, 0 to 1, such as in a bar.</summary>
        public void Number(int window, string part, double value)
        {
            GameObject o = Find(window, part).Object;
            if (o.GetComponent<Toggle>() is Toggle t && t != null)
                t.SetIsOnWithoutNotify(value != 0);
            else if (o.GetComponent<Slider>() is Slider s && s != null)
                s.SetValueWithoutNotify((float)value);
            else if (o.GetComponent<Image>() is Image i && i != null)
                i.fillAmount = (float)value;
            else
                throw new InvalidOperationException("the part " + part + " is no switch, slider or picture");
        }

        /// <summary>What the player wrote into a field.</summary>
        public string Typed(int window, string part)
        {
            GameObject o = Find(window, part).Object;
            if (o.GetComponent<InputField>() is InputField f && f != null)
                return f.text;
#if WASM_SAMPLE_TMP
            if (o.GetComponent<TMPro.TMP_InputField>() is TMPro.TMP_InputField t && t != null)
                return t.text;
#endif
            throw new InvalidOperationException("the part " + part + " is no field to write into");
        }

        /// <summary>Many parts in one call: their names, and a text for each. A picture takes it for the name of a picture.</summary>
        public void Fill(int window, string[] parts, string[] values)
        {
            Window w = Get(window);
            if (values.Length != parts.Length)
                throw new ArgumentException("fill has " + parts.Length + " parts and " + values.Length + " values");
            for (int i = 0; i < parts.Length; i++)
                Set(w, Find(window, parts[i]), parts[i], values[i]);
        }

        void Set(Window w, Part p, string name, string value)
        {
            if (p.IsPicture)
                Put(w, p, value);
            else if (!Write(p, value))
                throw new InvalidOperationException("the part " + name + " has neither a text nor a picture");
        }

        /// <summary>Fills a list in one call. parts: names of parts in a row. values: those of the first row, then those of the second, as many as you like up to 200 rows. The list is a part whose first child with parts of its own is the row; that one is copied.</summary>
        public void Rows(int window, string list, string[] parts, string[] values)
        {
            Window w = Get(window);
            Part p = Find(window, list);
            if (parts.Length == 0 || values.Length % parts.Length != 0)
                throw new ArgumentException(values.Length + " values do not fill rows of " + parts.Length + " parts");
            int count = values.Length / parts.Length;
            if (count > MostRows)
                throw new ArgumentException(count + " rows, and " + MostRows + " are the most");
            if (p.Row == null)
                foreach (WindowParts one in p.Object.GetComponentsInChildren<WindowParts>(true))
                    if (p.Row == null && one.gameObject != p.Object)
                        p.Row = one;
            WindowParts row = p.Row
                ?? throw new InvalidOperationException("the part " + list + " has no row with parts of its own");
            while (p.Rows.Count < count)
            {
                int number = p.Rows.Count;
                WindowParts copy = UnityEngine.Object.Instantiate(row, row.transform.parent, false);
                var made = new Parts(copy);
                p.Rows.Add(made);
                foreach (KeyValuePair<string, Part> one in made.Known)
                    Hear(window, list + "/" + one.Key, () => number, one.Value.Object);
                // The whole row can be a button.
                if (copy.GetComponent<Selectable>() != null)
                    Hear(window, list, () => number, copy.gameObject);
            }
            p.RowCount = count;
            for (int i = 0; i < p.Rows.Count; i++)
            {
                Parts one = p.Rows[i];
                if (one.Root == null)
                    throw Gone(list + "/" + i, w);
                one.Root.SetActive(i < count);
                if (i < count)
                    for (int k = 0; k < parts.Length; k++)
                        Set(w, In(one, parts[k], w, list + "/" + i + "/"), parts[k], values[i * parts.Length + k]);
            }
        }

        // ---- find

        Window Get(int window)
        {
            Window? w = shown.Find(x => x.Id == window) ?? waiting.Find(x => x.Id == window);
            if (w == null)
                throw new InvalidOperationException("the window " + window + " is closed");
            if (w.Parts.Root == null)
                throw new InvalidOperationException("the game has destroyed the window " + w.Name);
            return w;
        }

        // An empty name is the whole window.
        Part Find(int window, string part)
        {
            Window w = Get(window);
            if (part.Length == 0)
                return w.Parts.Whole;
            int slash = part.IndexOf('/');
            if (slash < 0)
                return In(w.Parts, part, w, "");
            int second = part.IndexOf('/', slash + 1);
            Part list = In(w.Parts, part.Substring(0, slash), w, "");
            string number = second < 0 ? part.Substring(slash + 1) : part.Substring(slash + 1, second - slash - 1);
            if (
                !int.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out int row)
                || row >= list.RowCount
            )
                throw new InvalidOperationException(
                    "no row " + number + " in " + part + ", which has " + list.RowCount + " rows from 0 on"
                );
            if (list.Rows[row].Root == null)
                throw Gone(part, w);
            return second < 0
                ? list.Rows[row].Whole
                : In(list.Rows[row], part.Substring(second + 1), w, part.Substring(0, second + 1));
        }

        static Part In(Parts parts, string name, Window w, string where)
        {
            if (!parts.Known.TryGetValue(name, out Part? p))
            {
                var names = new List<string>();
                foreach (KeyValuePair<string, Part> one in parts.Known)
                    names.Add(one.Key);
                throw new InvalidOperationException(
                    "the window " + w.Name + " has no part " + where + name + ", but " + string.Join(", ", names)
                );
            }
            if (p.Object == null)
                throw Gone(where + name, w);
            return p;
        }

        static Exception Gone(string part, Window w)
        {
            return new InvalidOperationException(
                "the game has destroyed the part " + part + " of the window " + w.Name
            );
        }

        // ---- what a player does

        void Hear(int window, string part, Func<int> row, GameObject o)
        {
            if (o.GetComponent<Button>() is Button b && b != null)
                b.onClick.AddListener(() =>
                {
                    if (part == "close")
                        CloseByPlayer(window);
                    else
                        Tell(window, part, row());
                });
            // A switch and a slider in a list say their value, for the script knows its rows by "offers/2/on".
            string whole = part.IndexOf('/') < 0 ? part : part.Replace("/", "/" + row() + "/");
            if (o.GetComponent<Toggle>() is Toggle t && t != null)
                t.onValueChanged.AddListener(on => Tell(window, whole, on ? 1 : 0));
            if (o.GetComponent<Slider>() is Slider s && s != null)
                s.onValueChanged.AddListener(value => Tell(window, whole, value, true));
            if (o.GetComponent<InputField>() is InputField f && f != null)
                f.onEndEdit.AddListener(words => Tell(window, whole, words.Length));
#if WASM_SAMPLE_TMP
            if (o.GetComponent<TMPro.TMP_InputField>() is TMPro.TMP_InputField i && i != null)
                i.onEndEdit.AddListener(words => Tell(window, whole, words.Length));
#endif
        }

        // The script hears it in the next Frame, and never in the middle of a call of its own.
        void Tell(int window, string part, double number, bool isSlider = false)
        {
            // A slider says each step of the finger. The last one counts.
            if (
                isSlider
                && told.Count > 0
                && told[told.Count - 1] is Told one
                && one.Window == window
                && one.Part == part
            )
                one.Number = number;
            else if (told.Count < MostEvents)
                told.Add(
                    new Told
                    {
                        Window = window,
                        Part = part,
                        Number = number,
                    }
                );
        }

        /// <summary>In each frame, before scripts.Update: things move, downloads go on, and the script hears what the player did. All that it hears in a frame shares the steps of one call, for a script can make events itself. The rest comes in the next frame, and so does what stands behind an error of its onWindow, which comes out of here as a ScriptError.</summary>
        /// <param name="store">That of the engine in which the scripts run.</param>
        [GuestHidden]
        public void Frame(ScriptHost scripts, Store store, float seconds)
        {
            Watch(seconds);
            Move(seconds);
            // Windows that the game destroyed itself, such as with a scene.
            for (int i = shown.Count - 1; i >= 0; i--)
                if (shown[i].Parts.Root == null)
                    CloseByPlayer(shown[i].Id);
            long spent = 0;
            for (int count = told.Count; count > 0 && told.Count > 0 && spent < store.MaxSteps; count--)
            {
                Told one = told[0];
                told.RemoveAt(0);
                try
                {
                    scripts.Call("onWindow", one.Window, one.Part, one.Number);
                }
                catch (ScriptError e)
                {
                    // A script that only shows something needs no onWindow. A button that nobody hears is a mistake.
                    if (one.Part != "opened" && one.Part != "closed" || !e.Message.Contains("no function onWindow"))
                        throw;
                }
                // Each call begins with all of its steps.
                spent += store.MaxSteps - store.Fuel;
            }
        }

        /// <summary>Takes all windows away, stops downloads and lets go of the files. When the script ends, breaks or is replaced.</summary>
        [GuestHidden]
        public void Dispose()
        {
            while (waiting.Count > 0)
                Close(waiting[0].Id);
            while (shown.Count > 0)
                Close(shown[0].Id);
            told.Clear();
            if (dim != null)
                UnityEngine.Object.Destroy(dim);
            EndLoads();
        }
    }
}
#endif
