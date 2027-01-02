// The sample Windows on the stand-in for Unity: a player goes through the example in both languages, windows come from a server that is slow, silent, wrong or gone, movement arrives where it was told to, scripts end in the middle, and the game destroys what a script holds.
//   windows ENGINES RESOURCES        the tests. ENGINES has quickjs.wasm and lua.wasm
//   windows ENGINES RESOURCES cost   calls, steps and time for a window with 100 parts
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using PocketWasm;
using PocketWasm.Samples;
using TMPro;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;
using Debug = UnityEngine.Debug;

static class Program
{
    static int bad,
        good;
    static string engines,
        resources;
    static readonly Dictionary<string, WasmFile> files = new Dictionary<string, WasmFile>();
    static WindowsSample sample;

    static void Is(string what, object got, object wanted)
    {
        if (Equals(got + "", wanted + ""))
        {
            good++;
            return;
        }
        bad++;
        Console.WriteLine("FAILED " + what + "\n  got:    " + got + "\n  wanted: " + wanted);
    }

    static void Has(string what, string text, string part)
    {
        Is(what, text.Contains(part, StringComparison.Ordinal) ? part : text, part);
    }

    static WasmFile Engine(string name)
    {
        if (!files.TryGetValue(name, out WasmFile file))
            files[name] = file = new WasmFile { bytes = File.ReadAllBytes(Path.Combine(engines, name)) };
        return file;
    }

    // ---- prefabs, as a designer makes them

    static GameObject Prefab(string name, params string[] parts)
    {
        var o = new GameObject(name, typeof(RectTransform));
        var list = o.AddComponent<WindowParts>();
        foreach (string one in parts)
        {
            GameObject part = Below(o, one);
            list.Parts.Add(new WindowParts.Part { Name = one, Object = part });
        }
        return o;
    }

    static GameObject Below(GameObject parent, string name)
    {
        var o = new GameObject(name, typeof(RectTransform));
        o.transform.SetParent(parent.transform, false);
        if (name.StartsWith("text", StringComparison.Ordinal))
            o.AddComponent<Text>();
        if (name.StartsWith("tmp", StringComparison.Ordinal))
            o.AddComponent<TextMeshProUGUI>();
        if (name.StartsWith("picture", StringComparison.Ordinal))
            o.AddComponent<Image>();
        if (name.StartsWith("switch", StringComparison.Ordinal))
            o.AddComponent<Toggle>();
        if (name.StartsWith("slider", StringComparison.Ordinal))
            o.AddComponent<Slider>();
        if (name.StartsWith("field", StringComparison.Ordinal))
            o.AddComponent<InputField>();
        if (name.StartsWith("button", StringComparison.Ordinal) || name == "close")
        {
            o.AddComponent<Image>();
            o.AddComponent<Button>();
            Below(o, "text");
        }
        return o;
    }

    // ---- the sample

    // Starts the sample with a script, or with none. Whatever is in given is in Resources.
    static void New(string script, string engine = "quickjs.wasm", params GameObject[] given)
    {
        if (sample != null)
            UnityEngine.Object.Destroy(sample.gameObject);
        Debug.Lines.Clear();
        Resources.Given.Clear();
        foreach (GameObject one in given)
            Resources.Given[one.name] = one;
        Resources.Given["TMP Settings"] = new TMPro.TMP_Settings();
        AssetBundle.Files.Clear();
        AssetBundle.Open.Clear();
        UnityWebRequest.Server.Clear();
        UnityWebRequest.IsDown = UnityWebRequest.IsSilent = UnityWebRequest.Slow = false;
        Input.Keys.Clear();
        Time.Step = 0.05f;
        sample = new GameObject().AddComponent<WindowsSample>(s =>
        {
            s.Engine = Engine(engine);
            s.Script = new TextAsset { text = script };
            s.Address = "https://example.com/windows/";
        });
        Frames(1);
        Begin();
    }

    // Until the script has run. The module is read on another thread and starts over some frames, more of them while other tests run.
    static void Begin()
    {
        bool hasStarted = false;
        sample.gameObject.GetComponent<WasmBehaviour>().Started += x => hasStarted = true;
        for (int i = 0; i < 5000 && !hasStarted; i++)
        {
            Frames(1);
            System.Threading.Thread.Sleep(1);
        }
    }

    static void Play(string script)
    {
        sample.Play(script);
        Begin();
    }

    static void Frames(int count)
    {
        for (int i = 0; i < count; i++)
            Scene.Frame();
    }

    static string Lines()
    {
        string all = string.Join("\n", Debug.Lines);
        Debug.Lines.Clear();
        return all;
    }

    // The windows on the screen, from the back to the front.
    static string Open()
    {
        var names = new List<string>();
        foreach (Transform t in Children(sample.Canvas.transform))
            if (t.gameObject.activeSelf)
                names.Add(t.name.Replace("(Clone)", ""));
        return string.Join(" ", names);
    }

    static IEnumerable<Transform> Children(Transform t)
    {
        return Enumerable.Range(0, t.childCount).Select(t.GetChild).ToArray();
    }

    // An object below the canvas by the names on the way to it.
    static GameObject At(string path)
    {
        Transform t = sample.Canvas.transform;
        foreach (string name in path.Split('/'))
            t = Children(t).First(x => x.name == name || x.name == name + "(Clone)");
        return t.gameObject;
    }

    static string Words(string path)
    {
        return At(path).GetComponentInChildren<Text>(true).text;
    }

    static void Press(string path)
    {
        var b = At(path).GetComponent<Button>();
        if (b.interactable)
            b.onClick.Invoke();
    }

    static string Place(string path)
    {
        var r = (RectTransform)At(path).transform;
        return Math.Round(r.anchoredPosition.x, 1) + " " + Math.Round(r.anchoredPosition.y, 1);
    }

    static double SizeOf(string path)
    {
        return Math.Round(At(path).transform.localScale.x, 2);
    }

    const string Hear = "globalThis.onWindow = (w, part, n) => console.log(`${w} ${part} ${n}`)\n";

    static int Main(string[] args)
    {
        engines = args[0];
        resources = args[1];
        if (args.Length > 2)
            return Cost();
        foreach (
            Action test in new Action[]
            {
                Parts,
                Example,
                Fill,
                Page,
                Mistakes,
                Rows,
                Events,
                ManyEvents,
                Order,
                Destroyed,
                Ends,
                Server,
                ServerFails,
                Moves,
                MovesEnd,
                ManyMoves,
                Clips,
                Files,
            }
        )
            try
            {
                Scene.Clear();
                test();
            }
            catch (Exception e)
            {
                Is(test.Method.Name, e, "no exception");
            }
        Console.WriteLine((bad == 0 ? "PASS: " : "FAIL: ") + good + " good, " + bad + " bad");
        return bad == 0 ? 0 : 1;
    }

    // The menu of the component, and its warning.
    static void Parts()
    {
        GameObject window = Prefab("w");
        Below(window, "title");
        Below(window, "Background");
        GameObject list = Below(window, "list"),
            row = Below(list, "row");
        row.AddComponent<WindowParts>();
        Below(row, "price");
        Below(Below(window, "Group"), "title");
        var parts = window.GetComponent<WindowParts>();
        parts.FillFromChildren();
        Is(
            "the menu takes small names, and not what is in a row",
            string.Join(" ", parts.Parts.Select(p => p.Name)),
            "title list row title"
        );
        Is(
            "it warns of a name twice",
            Lines(),
            "Warning: w has two parts with the name title: a script gets the first one"
        );
        parts.Parts[3].Name = "subtitle";
        parts.FillFromChildren();
        Is(
            "again changes nothing",
            string.Join(" ", parts.Parts.Select(p => p.Name)) + Lines(),
            "title list row subtitle"
        );
    }

    // The two scripts of the sample do the same.
    static void Example()
    {
        foreach (string language in new[] { "js", "lua" })
        {
            New(
                File.ReadAllText(Path.Combine(resources, "windows." + language + ".txt")),
                language == "js" ? "quickjs.wasm" : "lua.wasm"
            );
            string at = language + ": ";
            Is(at + "the offer is there, and the shop waits", Open() + Lines(), "Dim offer");
            Is(at + "its words", Words("offer/title") + ", " + Words("offer/buy"), "Weekend chest, Get it for 300");
            Frames(12);
            Is(at + "it came to its place", Place("offer"), "0 0");
            var sizes = new HashSet<double>();
            for (int i = 0; i < 80; i++)
            {
                Frames(1);
                sizes.Add(SizeOf("offer/chest"));
            }
            Is(at + "the chest jumps again and again", sizes.Count > 5 && sizes.Max() > 1.1, true);
            Press("offer/buy");
            Frames(2);
            Is(at + "buy cannot be pressed twice", At("offer/buy").GetComponent<Button>().interactable, false);
            Frames(9);
            Is(at + "the chest is at the title", Place("offer/chest") + " " + SizeOf("offer/chest"), "0 420 0.2");
            Frames(7);
            Is(at + "the shop has its turn", Open() + "; " + Lines(), "Dim shop; paid 300, 300 gold left");
            Is(
                at + "its rows",
                string.Join(
                    ", ",
                    Children(At("shop/offers").transform)
                        .Where(t => t.gameObject.activeSelf)
                        .Select(t => t.gameObject.GetComponentInChildren<Text>(true).text)
                ),
                "50 gems, A red hat, A chest"
            );
            GameObject[] rows = Children(At("shop/offers").transform).Skip(1).Select(t => t.gameObject).ToArray();
            Is(
                at + "what costs too much",
                string.Join(
                    " ",
                    rows.Select(r => Children(r.transform).Last().gameObject.GetComponent<Button>().interactable)
                ),
                "True True False"
            );
            Children(rows[1].transform).Last().gameObject.GetComponent<Button>().onClick.Invoke();
            Frames(3);
            Is(
                at + "a row says its number",
                Lines() + "; " + Words("shop/gold"),
                "paid 250, 50 gold left; You have 50 gold"
            );
            Input.Keys.Add(KeyCode.Escape);
            Frames(1);
            Input.Keys.Clear();
            Frames(1);
            Is(at + "the back key closes it", Open() + "; " + Lines(), "; the player closed a window");
            UnityEngine.Object.Destroy(sample.gameObject);
            Is(
                at + "nothing of it stays",
                Scene.All.Count(c =>
                    !(c is UnityEngine.EventSystems.EventSystem || c is UnityEngine.EventSystems.StandaloneInputModule)
                ),
                0
            );
        }
    }

    static void Fill()
    {
        GameObject w = Prefab("w", "text", "tmp", "picture", "button", "switch", "slider", "field", "bar");
        var star = new Sprite { name = "star" };
        New(
            Hear
                + @"
const w = windows.open('w')
windows.fill(w, ['text', 'tmp', 'picture', 'button'], ['one', 'two', 'star', 'three'])
windows.show(w, 'bar', false)
windows.enable(w, 'button', false)
windows.number(w, 'switch', 1)
windows.number(w, 'slider', 0.5)
windows.number(w, 'picture', 0.25)
windows.color(w, 'text', '#ff8000')
windows.color(w, 'tmp', '#00FF00')
windows.color(w, 'picture', '#33669980')
windows.color(w, 'button', '#0000ff')
globalThis.typed = () => windows.typed(w, 'field')
globalThis.away = () => windows.picture(w, 'picture', '')
",
            "quickjs.wasm",
            w
        );
        Resources.Given["star"] = star;
        Has("a picture that is nowhere", Lines(), "no picture star for the window w");
        New(sample.Script.text, "quickjs.wasm", w);
        sample.Windows.Pictures = name => name == "star" ? star : null;
        Frames(2);
        // The script ran before the game gave its pictures.
        sample.End();
        Resources.Given["star"] = star;
        Lines();
        Play(sample.Script.text);
        Frames(2);
        Is("no mistake", Lines(), "1 opened 0");
        Is(
            "texts",
            Words("w/text") + " " + At("w/tmp").GetComponent<TMP_Text>().text + " " + Words("w/button"),
            "one two three"
        );
        Is("a picture", At("w/picture").GetComponent<Image>().sprite == star, true);
        Is("how much of it", At("w/picture").GetComponent<Image>().fillAmount, 0.25);
        // The shown colour of a text, of a picture that lets half through, and of a button, whose words keep theirs.
        Is(
            "colours",
            string.Join(
                " ",
                new Graphic[]
                {
                    At("w/text").GetComponent<Text>(),
                    At("w/tmp").GetComponent<TMP_Text>(),
                    At("w/picture").GetComponent<Image>(),
                    At("w/button").GetComponent<Image>(),
                    At("w/button").GetComponentInChildren<Text>(true),
                }.Select(g =>
                    string.Join(
                        ",",
                        new[] { g.color.r, g.color.g, g.color.b, g.color.a }.Select(v => Math.Round(v * 255))
                    )
                )
            ),
            "255,128,0,255 0,255,0,255 51,102,153,128 0,0,255,255 255,255,255,255"
        );
        Is("hidden", At("w/bar").activeSelf, false);
        Is("not to press", At("w/button").GetComponent<Button>().interactable, false);
        Is(
            "a switch and a slider",
            At("w/switch").GetComponent<Toggle>().isOn + " " + At("w/slider").GetComponent<Slider>().value,
            "True 0.5"
        );
        Is("the prefab stays as it was", w.GetComponentInChildren<Text>(true).text, "");
        At("w/field").GetComponent<InputField>().text = "Ada";
        var host = Host();
        Is("what a player wrote", host.Call("typed"), "Ada");
        host.Call("away");
        Is("without a picture no white box", At("w/picture").GetComponent<Image>().enabled, false);
    }

    static ScriptHost Host()
    {
        return (ScriptHost)
            typeof(WindowsSample)
                .GetField("scripts", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                .GetValue(sample);
    }

    // The script that unity/windows.md shows, and its lines for a loading screen.
    static void Page()
    {
        string page = File.ReadAllText(Path.Combine(resources, "../../../windows.md"));
        string block(string first)
        {
            int start = page.IndexOf(first, StringComparison.Ordinal);
            // Without its types.
            return page.Substring(start, page.IndexOf("```", start, StringComparison.Ordinal) - start)
                .Replace(": number", "")
                .Replace(": string", "");
        }
        Resources.Given.Clear();
        GameObject offer = Prefab("offer-2", "text", "button", "picture");
        // The names that the page has.
        offer.GetComponent<WindowParts>().Parts[0].Name = "title";
        offer.GetComponent<WindowParts>().Parts[1].Name = "buy";
        New("", "quickjs.wasm", offer);
        Resources.Given["chest"] = new Sprite { name = "chest" };
        Lines();
        Play(block("// behind the loading screen"));
        Is("the page: drawn once", Open(), "Dim offer-2");
        Frames(4);
        // It has no onWindow of its own there.
        Is("and gone", Open(), "");
        Lines();
        Play(block("await windows.load('offer-2')     "));
        Frames(20);
        Is(
            "the page: the window",
            Words("offer-2/text") + ", " + Words("offer-2/button") + " " + Place("offer-2") + Lines(),
            "Two days only, Get it 0 0"
        );
        Press("offer-2/button");
        Frames(20);
        Is("the page: bought", Open() + Lines(), "");
    }

    // What a script does wrong is an error with words, in the script, and it goes on.
    static void Mistakes()
    {
        GameObject w = Prefab("w", "text", "bar", "list", "picture"),
            bare = new GameObject("bare", typeof(RectTransform));
        New(
            Hear
                + @"
const w = windows.open('w')
const tries = [
  () => windows.open('nowhere'),
  () => windows.open('bare'),
  () => windows.text(w, 'titel', 'x'),
  () => windows.text(w, 'bar', 'x'),
  () => windows.text(99, 'text', 'x'),
  () => windows.enable(w, 'text'),
  () => windows.number(w, 'text', 1),
  () => windows.typed(w, 'text'),
  () => windows.picture(w, 'text', ''),
  () => windows.color(w, 'bar', '#ffffff'),
  () => windows.color(w, 'text', 'red'),
  () => windows.color(w, 'text', '#ff88'),
  () => windows.color(w, 'text', '#ff88zz'),
  () => windows.color(w, 'text', ''),
  () => windows.fill(w, ['text'], []),
  () => windows.fill(w, ['bar'], ['x']),
  () => windows.rows(w, 'list', ['a'], ['x']),
  () => windows.rows(w, 'list', ['a', 'b'], ['x']),
  () => windows.text(w, 'list/0/a', 'x'),
  () => windows.text(w, 'list/x', 'x'),
  () => windows.move(w, [{ part: 'text', x: 1 }], 0),
  () => windows.move(w, [{ part: 'text', x: NaN }]),
  () => windows.move(w, [{ part: 'nobody', x: 1 }]),
  () => windows.clip(w, 'text', 'Win'),
  () => { for (let i = 0; i < 30; i++) windows.open('w') },
]
for (const one of tries) try { await one(); console.log('no error') } catch (e) { console.log(e.message) }
",
            "quickjs.wasm",
            w,
            bare
        );
        string[] wanted =
        {
            "no window nowhere is loaded: await load first",
            "the window bare has no component Window Parts.",
            "the window w has no part titel, but text, bar, list, picture",
            "the part bar has no text",
            "the window 99 is closed",
            "the part text is nothing to press",
            "the part text is no switch, slider or picture",
            "the part text is no field to write into",
            "the part text has no Image",
            "the part bar has nothing to colour",
            "the colour red is not written as #ff8800 or #ff880080",
            "the colour #ff88 is not written as",
            "the colour #ff88zz is not written as",
            "the colour  is not written as",
            "fill has 1 parts and 0 values",
            "the part bar has neither a text nor a picture",
            "the part list has no row with parts of its own",
            "1 values do not fill rows of 2 parts",
            "no row 0 in list/0/a, which has 0 rows from 0 on",
            "no row x in list/x, which has 0 rows from 0 on",
            "steps that are played more than once take some time",
            "not a number that a movement can take: NaN",
            "the window w has no part nobody, but text, bar, list, picture",
            "the part text has no clip Win",
            "20 windows are open or wait already",
        };
        Frames(1);
        string[] got = Debug.Lines.Where(l => l != "1 opened 0").ToArray();
        for (int i = 0; i < wanted.Length; i++)
            Has("mistake " + i, i < got.Length ? got[i] : "nothing", wanted[i]);
        Is("and no more", got.Length, wanted.Length);
    }

    static GameObject WithRows()
    {
        GameObject w = Prefab("w", "list", "text"),
            row = Below(Children(w.transform).First().gameObject, "Row");
        var parts = row.AddComponent<WindowParts>();
        foreach (string name in new[] { "text", "button", "switch" })
            parts.Parts.Add(new WindowParts.Part { Name = name, Object = Below(row, name) });
        row.AddComponent<Button>();
        return w;
    }

    static void Rows()
    {
        New(
            Hear
                + @"
const w = windows.open('w')
globalThis.rows = (...names) => windows.rows(w, 'list', ['text', 'button'], names.flatMap(n => [n, 'buy ' + n]))
rows('a', 'b', 'c')
windows.text(w, 'list/1/text', 'B')
windows.number(w, 'list/2/switch', 1)
windows.show(w, 'list/0', false)
",
            "quickjs.wasm",
            WithRows()
        );
        Is("no mistake", Lines(), "");
        string seen() =>
            string.Join(
                ", ",
                Children(At("w/list").transform)
                    .Where(t => t.gameObject.activeSelf)
                    .Select(t => string.Join("+", t.gameObject.GetComponentsInChildren<Text>(true).Select(x => x.text)))
            );
        Is("rows, and the one of the designer is hidden", seen(), "B+buy b, c+buy c");
        GameObject third = Children(At("w/list").transform).Last().gameObject;
        Frames(1);
        Is("opened", Lines(), "1 opened 0");
        third.GetComponent<Button>().onClick.Invoke();
        third.GetComponentsInChildren<Button>(true).Last().onClick.Invoke();
        third.GetComponentsInChildren<Button>(true).Last().onClick.Invoke();
        third.GetComponentsInChildren<Toggle>(true).Last().onValueChanged.Invoke(true);
        Frames(1);
        Is(
            "the row, a button in it, and a switch in it",
            Lines(),
            "1 list 2\n1 list/button 2\n1 list/button 2\n1 list/2/switch 1"
        );
        int made = Scene.Made.Count;
        Host().Call("rows", "x");
        Is("fewer", seen(), "x+buy x");
        Host().Call("rows", "1", "2", "3");
        Is("the rows are used again", seen() + " " + (Scene.Made.Count - made), "1+buy 1, 2+buy 2, 3+buy 3 0");
        // A second movement of a whole row began where the first one had left it: cards that a script lays out flew out of the window.
        for (int i = 0; i < 2; i++)
            Host().Run("windows.move(1, [{ part: 'list/1', x: 30, y: -5, size: 2, turn: 10 }])", "row");
        var moved = (RectTransform)Children(At("w/list").transform).ElementAt(2);
        Is(
            "a row is measured from its place each time",
            moved.anchoredPosition.x
                + " "
                + moved.anchoredPosition.y
                + " "
                + moved.localScale.x
                + " "
                + moved.localEulerAngles.z,
            "30 -5 2 10"
        );
        Host().Call("rows", "x");
        try
        {
            Host().Run("windows.text(1, 'list/1/text', 'x')", "late");
            Is("a row that is not there now", "no error", "an error");
        }
        catch (ScriptError e)
        {
            Has("a row that is not there now", e.Message, "no row 1 in list/1/text, which has 1 rows from 0 on");
        }
        try
        {
            Host().Run("windows.rows(1, 'list', ['text'], Array(201).fill('x'))", "late");
            Is("too many rows", "no error", "an error");
        }
        catch (ScriptError e)
        {
            Has("too many rows", e.Message, "201 rows, and 200 are the most");
        }
        // No limit of the script counts what Unity holds: 190 texts of half a million letters were 182 MB beside the 2 MB of the script.
        foreach (
            string call in new[]
            {
                "windows.text(1, 'text', x)",
                "windows.fill(1, ['text'], [x])",
                "windows.rows(1, 'list', ['text'], [x])",
            }
        )
        {
            Host().Run("{ const x = 'x'.repeat(10000); " + call + " }", "long");
            try
            {
                Host().Run("{ const x = 'y'.repeat(10001); " + call + " }", "long");
                Is("a text that is too long, " + call, "no error", "an error");
            }
            catch (ScriptError e)
            {
                Has("a text that is too long, " + call, e.Message, "a text of 10001 letters, and 10000 are the most");
            }
        }
        Is("the texts of before stay", Words("w/text").Length + Words("w/text").Substring(0, 1), "10000x");
    }

    static void Events()
    {
        New(Hear + "windows.open('w')", "quickjs.wasm", Prefab("w", "button", "switch", "slider", "field", "close"));
        Frames(1);
        Lines();
        Press("w/button");
        Press("w/button");
        At("w/switch").GetComponent<Toggle>().onValueChanged.Invoke(true);
        At("w/switch").GetComponent<Toggle>().onValueChanged.Invoke(false);
        for (int i = 3; i >= 0; i--)
            At("w/slider").GetComponent<Slider>().onValueChanged.Invoke(i);
        At("w/field").GetComponent<InputField>().onEndEdit.Invoke("abc");
        Is("the script hears nothing in the middle of a frame", Lines(), "");
        Frames(1);
        Is(
            "each press, the last place of a slider",
            Lines(),
            "1 button 0\n1 button 0\n1 switch 1\n1 switch 0\n1 slider 0\n1 field 3"
        );
        Press("w/close");
        Frames(1);
        Is("close closes without the script", Lines() + "; " + Open(), "1 closed 0; ");

        New(
            "let n = 0; globalThis.onWindow = (w, part) => { if (part == 'button' && !n++) throw Error('oh'); console.log(part) }\nwindows.open('w')",
            "quickjs.wasm",
            Prefab("w", "button")
        );
        Lines();
        Press("w/button");
        Press("w/button");
        Frames(3);
        string all = Lines();
        Has("a mistake in onWindow is told", all, "Error: oh");
        Has("and the next press comes", all, "\nbutton");

        // Each window that opened or closed was a red line in the console, in a script that only shows something.
        foreach (string engine in new[] { "quickjs.wasm", "lua.wasm" })
        {
            New("windows.open('w')", engine, Prefab("w", "button", "close"));
            Frames(1);
            Is("a script without onWindow, " + engine, Open() + "; " + Lines(), "Dim w; ");
            Press("w/button");
            Frames(1);
            Has("a button that nobody hears", Lines(), "no function onWindow");
            Press("w/close");
            Frames(1);
            Is("and it closes", Open() + "; " + Lines(), "; ");
        }
    }

    // A script makes events itself: each window that it opens is one. A hundred calls of onWindow, each just below the limit of a call, held a frame for four seconds here.
    static void ManyEvents()
    {
        New(
            "let heard = ''\nfunction onWindow(w, part) { heard += w + part[0] + ' '; for (let i = 0; i < 100000; i++); }\nfor (let i = 0; i < 12; i++) windows.open('w', true)",
            "quickjs.wasm",
            Prefab("w", "button")
        );
        Press("w/button");
        Store store = sample.gameObject.GetComponent<WasmBehaviour>().Instance.Store;
        string heard() => Host().Run("heard") + "";
        string before = heard();
        int frames = 0,
            most = 0;
        for (; frames < 40 && !heard().Contains('b'); frames++)
        {
            int count = heard().Split(' ').Length;
            Frames(1);
            most = Math.Max(most, heard().Split(' ').Length - count);
        }
        Host().Call("onWindow", 0, "x");
        long one = store.MaxSteps - store.Fuel;
        Is(
            "the events of a frame share the steps of one call, " + one + " for each",
            most <= store.MaxSteps / one + 1 && frames > 1,
            true
        );
        Is(
            "the others come later, in their order",
            heard(),
            string.Concat(Enumerable.Range(1, 12).Select(i => i + "o ")) + "1b 0x "
        );
        Is("and no error", Lines(), "");
    }

    // Windows wait for their turn, or lie over each other.
    static void Order()
    {
        GameObject a = Prefab("a", "text"),
            b = Prefab("b", "text"),
            c = Prefab("c", "text");
        b.GetComponent<WindowParts>().Dims = false;
        c.GetComponent<WindowParts>().GoesBack = false;
        New(
            Hear
                + "const a = windows.open('a'), b = windows.open('b'), c = windows.open('c')\nwindows.text(b, 'text', 'while it waits')\nglobalThis.open = (n, now) => windows.open(n, now)\nglobalThis.close = n => windows.close(n)\nglobalThis.isOpen = n => windows.isOpen(n)",
            "quickjs.wasm",
            a,
            b,
            c
        );
        ScriptHost host = Host();
        Frames(1);
        Is("the first one", Open() + "; " + Lines(), "Dim a; 1 opened 0");
        Is("one that waits is not open", host.Call("isOpen", 1) + " " + host.Call("isOpen", 2), "True False");
        host.Call("close", 3);
        host.Call("close", 1);
        Frames(1);
        Is(
            "the next, without a dark layer. One that was closed while it waited does not come",
            Open() + "; " + Lines(),
            "b; 2 opened 0"
        );
        Is("filled while it waited", Words("b/text"), "while it waits");
        host.Call("open", "a", true);
        host.Call("open", "c", true);
        Frames(1);
        Is(
            "now is over the others, and the dark layer below the upper one",
            Open() + "; " + Lines(),
            "b a Dim c; 4 opened 0\n5 opened 0"
        );
        Is("the back key does not close c", sample.Windows.Back() + " " + Open(), "True b a Dim c");
        host.Call("close", 5);
        Is("the dark layer goes down with it", Open(), "b Dim a");
        Is("the back key closes a", sample.Windows.Back() + " " + Open(), "True b");
        Is("and b", sample.Windows.Back() + " " + Open(), "True ");
        Is("then the key is for the game", sample.Windows.Back(), false);
        Frames(1);
        Is("the script hears both", Lines(), "4 closed 0\n2 closed 0");
        host.Call("close", 2);
        Is("closed twice is no error", Lines(), "");
    }

    static void Destroyed()
    {
        New(
            Hear
                + "const w = windows.open('w'), v = windows.open('v')\nglobalThis.write = p => windows.text(w, p, 'x')\nglobalThis.open = () => windows.open('v')\nglobalThis.rows = () => windows.rows(w, 'list', ['text'], ['a', 'b'])\nrows()\nwindows.move(w, [{ part: 'text', x: 9, seconds: 1 }])\nwindows.play(w, [{ x: 9, seconds: 9 }]).then(x => console.log('play ' + x))",
            "quickjs.wasm",
            WithRows(),
            Prefab("v")
        );
        Frames(1);
        Lines();
        string tried(string function, params object[] args)
        {
            try
            {
                return "" + Host().Call(function, args);
            }
            catch (ScriptError e)
            {
                return e.Message;
            }
        }
        UnityEngine.Object.Destroy(Children(At("w/list").transform).Last().gameObject);
        Has(
            "a row is gone",
            tried("write", "list/1/text"),
            "the game has destroyed the part list/1/text of the window w"
        );
        Has("and the list says it too", tried("rows"), "the game has destroyed the part list/1 of the window w");
        UnityEngine.Object.Destroy(At("w/text"));
        Frames(2);
        Is("a movement of what is gone is no error", Lines(), "");
        Has("a part is gone", tried("write", "text"), "the game has destroyed the part text of the window w");
        UnityEngine.Object.Destroy(At("w"));
        Has("the window is gone", tried("write", "text"), "the game has destroyed the window w");
        Frames(2);
        Is(
            "the script hears it, and the next one comes",
            Lines() + "; " + Open(),
            "1 closed 0\n2 opened 0\nplay false; Dim v"
        );
        Has("later it is closed", tried("write", "text"), "the window 1 is closed");
        UnityEngine.Object.Destroy(sample.Canvas.gameObject);
        Frames(2);
        Has("the canvas is gone", Lines(), "2 closed 0");
        Has("no window without it", tried("open"), "the game has destroyed the canvas of the windows");
        UnityEngine.Object.Destroy(sample.gameObject);
        Is("and the end is quiet", Lines(), "");
    }

    // A script that ends, breaks or is replaced leaves nothing behind.
    static void Ends()
    {
        New(
            Hear + "windows.open('w'); windows.open('w'); windows.open('w', true)",
            "quickjs.wasm",
            Prefab("w", "button")
        );
        Lines();
        Press("w/button");
        Resources.Given["v"] = Prefab("v");
        sample.Play(Hear + "windows.open('v')");
        Is("a new script begins without windows", Open(), "");
        Begin();
        Frames(1);
        Is("and hears nothing of the old ones", Open() + "; " + Lines(), "Dim v; 1 opened 0");
        Is("nothing is left on the canvas", sample.Canvas.transform.childCount, 2);
        Play("windows.open('v'); while (true);");
        Frames(3);
        Has("an endless loop ends", Lines(), "fuel");
        Is("and its windows go", Open() + sample.Canvas.transform.childCount + (sample.Windows == null), "0True");
        Frames(3);
        Play("windows.open('v'); null.x");
        Frames(3);
        Has("a mistake", Lines(), "The script of the windows: ");
        Is("leaves the script alive with its window", Open(), "Dim v");
        UnityEngine.Object.Destroy(sample.gameObject);
        Is(
            "the component goes, and the canvas with it",
            Scene.Made.Count(o => o.name.Contains("Clone", StringComparison.Ordinal) || o.name == "Windows"),
            0
        );
    }

    const string Get =
        Hear
        + "try { await windows.load('gift-2'); console.log('came'); const w = windows.open('gift-2'); windows.picture(w, 'picture', 'gem') } catch (e) { console.log(e.message) }";

    static void Serve(string name, params UnityEngine.Object[] what)
    {
        UnityWebRequest.Server["https://example.com/windows/other/" + name] = Encoding.UTF8.GetBytes("file " + name);
        AssetBundle.Files["file " + name] = what;
    }

    static void Server()
    {
        New("");
        GameObject gift = Prefab("gift-2", "picture");
        var gem = new Sprite { name = "gem" };
        // Unity has more in a file than the window.
        Serve("gift-2", gem, new GameObject("other"), gift);
        Play(Get);
        Frames(6);
        Is("a window of the server, with its picture", Lines() + "; " + Open(), "came\n1 opened 0; Dim gift-2");
        Is("its picture", At("gift-2/picture").GetComponent<Image>().sprite == gem, true);
        Is(
            "the limits",
            UnityWebRequest.LastTimeout
                + " "
                + UnityWebRequest.LastRedirects
                + " "
                + UnityWebRequestAssetBundle.LastVersion,
            "300 0 1"
        );
        Is("one file is open", AssetBundle.Open.Count, 1);
        int asked = UnityWebRequest.Asked;
        Play("windows.forget('gift-2')\n" + Get);
        Is("the file is let go with the script", AssetBundle.Open.Count, 0);
        Frames(6);
        Is(
            "and comes again for the next",
            Lines() + "; " + Open() + " " + (UnityWebRequest.Asked - asked),
            "came\n1 opened 0; Dim gift-2 1"
        );
        asked = UnityWebRequest.Asked;
        Play(
            Hear
                + "const all = await Promise.all([windows.load('gift-2'), windows.load('gift-2')]); windows.forget('gift-2'); console.log(all); await windows.load('gift-2'); windows.open('gift-2'); try { windows.forget('gift-2') } catch (e) { console.log(e.message) }"
        );
        // Of two that wait for one task .NET goes on with one on another thread. Unity has all of it on the main thread.
        for (int i = 0; i < 5000 && Debug.Lines.Count < 3; i++)
        {
            Frames(1);
            System.Threading.Thread.Sleep(1);
        }
        Is(
            "two at once are one, and forget makes it come again",
            Lines() + " " + (UnityWebRequest.Asked - asked),
            "true,true\nthe window gift-2 is open\n1 opened 0 2"
        );

        // In the middle of a download, and in the middle of reading.
        for (int frames = 1; frames < 5; frames++)
        {
            Play(Get);
            Frames(frames);
            Lines();
            sample.End();
            Frames(5);
            Is(
                "the script ends " + frames + " frames after it began",
                Lines() + AssetBundle.Open.Count + sample.Canvas.transform.childCount,
                "00"
            );
        }
        New("");
        sample.End();
        GameObject mine = Prefab("mine");
        sample.Play(
            Hear
                + "await windows.load('mine'); windows.open('mine'); try { await windows.load('none') } catch (e) { console.log(e.message) }"
        );
        sample.Windows.Finds = name => System.Threading.Tasks.Task.FromResult(name == "mine" ? mine : null);
        sample.Windows.Address = "";
        Lines();
        Begin();
        Frames(3);
        Is(
            "a game that finds its prefabs itself",
            Open() + "; " + Lines(),
            "Dim mine; no window none in Resources, and the game has no address of a server\n1 opened 0"
        );
    }

    static void ServerFails()
    {
        string tried(Action server, int frames = 6)
        {
            New("");
            Lines();
            server();
            Play(Get);
            Frames(frames);
            return Lines();
        }
        const string file = "https://example.com/windows/other/gift-2";
        Is("not there", tried(() => { }), "the window gift-2 did not come: HTTP/1.1 404 Not Found: " + file);
        Is(
            "no network",
            tried(() => UnityWebRequest.IsDown = true),
            "the window gift-2 did not come: Cannot connect to destination host: " + file
        );
        Is(
            "no file of Unity",
            tried(() => UnityWebRequest.Server[file] = new byte[9]),
            "the window gift-2 did not come: it is no file with a window for this version of Unity: " + file
        );
        // After no answer and after a 404 there is nothing to throw away.
        Is("and the device does not keep it", string.Join(" ", Caching.Cleared), "gift-2");
        Has(
            "a file without a window",
            tried(() => Serve("gift-2", new GameObject("other"))),
            "the file " + file + " has no prefab with the component Window Parts."
        );
        Is("that file is let go", AssetBundle.Open.Count, 0);
        Is(
            "too large",
            tried(
                () =>
                {
                    Serve("gift-2", Prefab("gift-2"));
                    UnityWebRequest.Server[file] = new byte[70000000];
                    UnityWebRequest.Slow = true;
                },
                80
            ),
            "the window gift-2 did not come: it has more than 64 MB: " + file
        );
        Is("a silent server, before 30 seconds", tried(() => UnityWebRequest.IsSilent = true, 500), "");
        Frames(110);
        Is("and after", Lines(), "the window gift-2 did not come: nothing came in 30 seconds: " + file);
        New("");
        sample.Address = "http://example.com";
        Play(Get);
        Frames(3);
        Is("http", Lines(), "Insecure connection not allowed: http://example.com/other/gift-2");
        New(
            "for (const n of ['../x', 'A', '', 'a/b', 'a?b']) try { await windows.load(n); console.log('no error') } catch (e) { console.log(e.message) }"
        );
        Frames(3);
        Is(
            "a name that is none",
            Debug.Lines.Count + " " + Debug.Lines.Count(l => l.StartsWith("a window has ", StringComparison.Ordinal)),
            "5 5"
        );
    }

    static void Moves()
    {
        GameObject w = Prefab("w", "text", "box", "goal");
        var box = (RectTransform)Children(w.transform).First(t => t.name == "box");
        box.anchoredPosition = new Vector2(10, 20);
        box.localScale = new Vector3(2, 2, 1);
        var goal = Children(w.transform).First(t => t.name == "goal");
        // The counter hangs in a group that is larger and elsewhere.
        var group = new GameObject("Group", typeof(RectTransform));
        group.transform.SetParent(w.transform, false);
        group.transform.localPosition = new Vector3(100, 0, 0);
        group.transform.localScale = new Vector3(2, 2, 1);
        goal.SetParent(group.transform, false);
        goal.localPosition = new Vector3(50, 30, 0);
        New(
            Hear
                + "const w = windows.open('w')\nglobalThis.move = (steps, times) => windows.move(w, JSON.parse(steps), times)\nglobalThis.play = steps => windows.play(w, JSON.parse(steps)).then(x => console.log('end ' + x))",
            "quickjs.wasm",
            w
        );
        ScriptHost host = Host();
        Frames(1);
        Lines();
        host.Call("move", "[{\"x\":300}]", 1);
        host.Call("move", "[{\"part\":\"box\",\"x\":100}]", 1);
        Is("without a time it is there at once, from its place", Place("w/box"), "110 20");
        host.Call(
            "move",
            "[{\"part\":\"box\",\"x\":0,\"y\":0,\"seconds\":0.5,\"ease\":\"straight\"},{\"part\":\"box\",\"size\":0.5,\"seconds\":0.5,\"ease\":\"straight\"}]",
            1
        );
        Frames(5);
        Is("half of the way", Place("w/box") + " " + SizeOf("w/box"), "60 20 2");
        Frames(5);
        Is("the first step is done", Place("w/box"), "10 20");
        Frames(5);
        Is("then the second", SizeOf("w/box"), "1.5");
        Frames(5);
        Is("sizes are measured from the designer's", SizeOf("w/box"), "1");
        host.Call(
            "move",
            "[{\"part\":\"box\",\"to\":\"goal\",\"seconds\":0.2},{\"alpha\":0,\"seconds\":0.2,\"together\":true}]",
            1
        );
        Frames(4);
        Is("to another part, in another group", Place("w/box"), "200 60");
        Is("together", At("w").GetComponent<CanvasGroup>().alpha, 0);
        host.Call("play", "[{\"part\":\"box\",\"turn\":90,\"seconds\":0.2},{\"alpha\":1,\"wait\":0.2}]");
        Frames(6);
        Is("the end is not yet", Lines() + At("w").GetComponent<CanvasGroup>().alpha, "0");
        Frames(4);
        Is("the end, after the wait", Lines() + At("w").GetComponent<CanvasGroup>().alpha, "end true1");
        Is("turned", At("w/box").transform.localEulerAngles.z, 90);
        // Two at the same part: the new one has it. What it does not touch goes on.
        host.Call("move", "[{\"part\":\"box\",\"x\":1000,\"size\":3,\"seconds\":0.4,\"ease\":\"straight\"}]", 1);
        Frames(2);
        host.Call("move", "[{\"part\":\"box\",\"x\":0,\"y\":0,\"seconds\":0.1}]", 1);
        Frames(8);
        Is("a new place ends the old way, and the size goes on", Place("w/box") + " " + SizeOf("w/box"), "10 20 6");
        host.Call(
            "move",
            "[{\"part\":\"box\",\"size\":2,\"seconds\":0.1},{\"part\":\"box\",\"size\":1,\"seconds\":0.1}]",
            3
        );
        string sizes = "";
        for (int i = 0; i < 8; i++)
        {
            Frames(2);
            sizes += SizeOf("w/box") + " ";
        }
        Is("three times", sizes, "4 2 4 2 4 2 2 2 ");
        host.Call(
            "move",
            "[{\"part\":\"box\",\"size\":2,\"seconds\":0.1},{\"part\":\"box\",\"size\":1,\"seconds\":0.1}]",
            0
        );
        Frames(202);
        Is("without an end", SizeOf("w/box"), 4);
        // While it goes on elsewhere, and back again.
        host.Call(
            "move",
            "[{\"part\":\"box\",\"size\":1,\"wait\":0.3},{\"part\":\"text\",\"size\":4,\"seconds\":0.1}]",
            1
        );
        Frames(4);
        Is("a step that has to wait takes nothing yet", SizeOf("w/box"), 4);
        Frames(20);
        Is("then the endless one has lost it for good", SizeOf("w/box") + " " + SizeOf("w/text") + Lines(), "2 4");
        for (int i = 0; i < 300; i++)
            host.Call(
                "move",
                "[{\"part\":\"box\",\"turn\":9,\"seconds\":1},{\"part\":\"box\",\"turn\":0,\"seconds\":1}]",
                0
            );
        Frames(1);
        Is("a script that begins it again and again does not fill the memory", Lines(), "");
        try
        {
            host.Run("for (let i = 0; i < 300; i++) windows.move(1, [{ part: 'box', wait: 9, x: 5 }])", "many");
            Is("too many", "no error", "an error");
        }
        catch (ScriptError e)
        {
            Has("too many", e.Message, "200 movements go on already");
        }
        try
        {
            host.Call("move", "[{\"part\":\"box\",\"x\":5,\"seconds\":1,\"ease\":\"wild\"}]", 1);
            Is("an ease that is none", "no error", "an error");
        }
        catch (ScriptError e)
        {
            Has("an ease that is none", e.Message, "ease");
        }
    }

    // Each round of a movement begins all of its steps anew, while the script does nothing and no limit of it counts. 200 movements of 200 steps held such a frame for 13 seconds.
    static void ManyMoves()
    {
        New(
            Hear
                + @"
const w = windows.open('w')
windows.rows(w, 'list', ['text'], Array(20).fill('a'))
globalThis.add = (row, count, times) => windows.move(w, Array.from({ length: count }, (_, i) => ({ part: 'list/' + row + '/text', x: i, size: 1, turn: 1, alpha: 1, seconds: 0.05, together: true })), times)",
            "quickjs.wasm",
            WithRows()
        );
        ScriptHost host = Host();
        // What Unity is asked in a second of frames.
        long work()
        {
            long before = UnityEngine.Object.Compared;
            Frames(20);
            return UnityEngine.Object.Compared - before;
        }
        long none = work();
        for (int row = 0; row < 5; row++)
            host.Call("add", row, 100, 0);
        long half = work() - none;
        for (int row = 5; row < 9; row++)
            host.Call("add", row, 100, 0);
        host.Call("add", 9, 99, 0);
        long all = work() - none;
        Is("twice the steps are twice the work, by " + (double)all / half, all < half * 2.1, true);
        Is("and a step is little work in a frame, by " + all / 20 / 1000, all / 20 / 1000 < 20, true);
        Lines();
        string tried(int row, int count)
        {
            try
            {
                host.Call("add", row, count, 1);
                return "taken";
            }
            catch (ScriptError e)
            {
                return e.Message;
            }
        }
        Is("the last step that there is room for", tried(10, 1), "taken");
        Has("one more", tried(11, 1), "1001 steps move at the same time, and 1000 are the most");
        Frames(2);
        Is("a step that is over makes room, and the others go on", tried(11, 1) + Lines(), "taken");
        // At once, and so there is room for the next ones in the same frame.
        host.Run(
            "windows.close(1); const v = windows.open('w'); for (let i = 0; i < 20; i++) windows.move(v, Array(200).fill({ x: i }))",
            "at once"
        );
        Is("what takes no time needs no room", Lines(), "");

        GameObject two = Prefab("two", "text", "box");
        List<WindowParts.Part> parts = two.GetComponent<WindowParts>().Parts;
        parts[1].Object = parts[0].Object;
        New(
            Hear
                + "const w = windows.open('two')\nwindows.move(w, [{ part: 'text', x: 50, seconds: 9 }])\nwindows.move(w, [{ part: 'box', x: 7 }])",
            "quickjs.wasm",
            two
        );
        Frames(3);
        Is("an object with two names is moved by one of them", Place("two/text") + Lines(), "7 01 opened 0");
    }

    static void MovesEnd()
    {
        // Behind a loading screen, so that Unity has drawn it once: windows.md.
        New(
            Hear
                + "const first = windows.open('a')\nawait windows.play(first, [{ seconds: 0.1 }])\nwindows.close(first)\nconsole.log('ready')",
            "quickjs.wasm",
            Prefab("a")
        );
        Is("a step that changes nothing takes its time", Open() + Lines(), "Dim a");
        Frames(1);
        Is("one more", Open(), "Dim a");
        Frames(3);
        Is("then the script goes on", Open() + Lines(), "1 opened 0\nready");

        New(
            Hear
                + "const a = windows.open('a'), b = windows.open('b')\nwindows.play(b, [{ part: 'text', x: 10, seconds: 0.5 }]).then(x => console.log('b ' + x))\nwindows.play(a, [{ x: 10, seconds: 60 }]).then(x => console.log('a ' + x))\nglobalThis.close = w => windows.close(w)",
            "quickjs.wasm",
            Prefab("a"),
            Prefab("b", "text")
        );
        Frames(20);
        Is("a window that waits does not play yet", Lines(), "1 opened 0");
        Host().Call("close", 1);
        Frames(2);
        Is("the end of a window ends what it plays", Lines(), "2 opened 0\na false");
        Frames(4);
        Is("b has begun", Place("b/text") != "0 0" && Place("b/text") != "10 0", true);
        Frames(8);
        Is("and ends", Lines() + " " + Place("b/text"), "b true 10 0");
    }

    static void Clips()
    {
        GameObject w = Prefab("w", "box", "old");
        Children(w.transform).First().gameObject.AddComponent<Animator>().States = "Idle Win";
        var old = Children(w.transform).Last().gameObject.AddComponent<Animation>();
        old.Clips.Add(new AnimationClip { name = "Shake", length = 0.3f });
        New(
            Hear
                + "const w = windows.open('w')\nconsole.log('win ' + await windows.clip(w, 'box', 'Win'))\nconsole.log('shake ' + await windows.clip(w, 'old', 'Shake'))\nglobalThis.late = async () => { try { await windows.clip(w, 'box', 'Lose') } catch (e) { console.log(e.message) } }",
            "quickjs.wasm",
            w
        );
        Frames(1);
        Is(
            "the Animator plays it",
            At("w/box").GetComponent<Animator>().GetCurrentAnimatorStateInfo(0).IsName("Win"),
            true
        );
        Frames(10);
        Is("not over", Lines(), "1 opened 0");
        Frames(12);
        Is("the first is over", Lines(), "win true");
        Is("the second plays", At("w/old").GetComponent<Animation>().Played, "Shake ");
        Frames(8);
        Is("and is over", Lines(), "shake true");
        Host().Call("late");
        Frames(1);
        Is("a clip that is none", Lines(), "the part box has no clip Lose");
        Host().Run("windows.clip(windows.open('w'), 'box', 'Win').catch(e => console.log(e.message))", "waits");
        Frames(1);
        Has(
            "a window that waits",
            Lines(),
            "the part box cannot play a clip while it is hidden, or its window waits for its turn"
        );
    }

    // The menu that makes the files for a server.
    static void Files()
    {
        Resources.Given.Clear();
        Resources.Given["Assets/gift-2.prefab"] = Prefab("gift-2", "button");
        Resources.Given["Assets/bare.prefab"] = new GameObject("bare");
        string to = Path.Combine(Path.GetTempPath(), "pocketwasm-windows-" + Environment.ProcessId);
        BuildWindows.Build(to, new[] { "Assets/gift-2.prefab" });
        Is(
            "a file for each system that this editor has",
            string.Join(", ", UnityEditor.BuildPipeline.Built).Replace(to, "", StringComparison.Ordinal),
            "Android /android/gift-2, WebGL /web/gift-2, StandaloneLinux64 /other/gift-2"
        );
        string said = Lines();
        Has(
            "what it wants of the app",
            said,
            "gift-2 wants of the app: PocketWasm.Samples.WindowParts, UnityEngine.UI.Button, UnityEngine.UI.Image, UnityEngine.UI.Text"
        );
        Has("how large each file is", said, "web/gift-2: 12 KB");
        Has("which system is missing", said, "Warning: Not built: this editor has no module for iOS");
        Directory.Delete(to, true);
        UnityEditor.BuildPipeline.Built.Clear();
        BuildWindows.Build(to, new[] { "Assets/bare.prefab" });
        Is(
            "a prefab that is no window",
            Lines() + UnityEditor.BuildPipeline.Built.Count,
            "Error: No window, for it has no component Window Parts: Assets/bare.prefab0"
        );

        // On a phone a text of TextMeshPro was empty in an app without these files, and no server can bring them.
        Resources.Given.Remove("TMP Settings");
        new Windows(new GameObject("canvas", typeof(RectTransform)).transform).Dispose();
        Has(
            "a project without the files of TextMeshPro",
            Lines(),
            "Warning: In an app from this project, windows from a server show no texts of TextMeshPro"
        );
        Resources.Given["TMP Settings"] = new TMPro.TMP_Settings();
        new Windows(new GameObject("canvas", typeof(RectTransform)).transform).Dispose();
        Is("and one with them", Lines(), "");
    }

    // ---- what it costs

    static int Cost()
    {
        // 100 parts to fill: 96 texts and 4 pictures.
        string[] names = Enumerable
            .Range(0, 96)
            .Select(i => "text" + i)
            .Concat(Enumerable.Range(0, 4).Select(i => "picture" + i))
            .ToArray();
        GameObject big = Prefab("big", names),
            list = WithRows();
        string script =
            Hear
            + "const names = [...Array(96).keys()].map(i => 'text' + i).concat([...Array(4).keys()].map(i => 'picture' + i)), values = names.map((n, i) => i < 96 ? 'word ' + i : 'star')\nlet w\n"
            + "globalThis.open = name => { w = windows.open(name) }\n"
            + "globalThis.close = () => windows.close(w)\n"
            + "globalThis.fill = () => windows.fill(w, names, values)\n"
            + "globalThis.each = () => names.forEach((n, i) => i < 96 ? windows.text(w, n, values[i]) : windows.picture(w, n, values[i]))\n"
            + "globalThis.rows = () => windows.rows(w, 'list', ['text', 'button'], values)\n"
            + "globalThis.move = () => windows.move(w, [{ y: -1500 }, { y: 0, seconds: 0.4, ease: 'over' }])";
        foreach (bool lua in new[] { false, true })
        {
            if (lua)
                script =
                    "local names, values = {}, {}\nfor i = 0, 95 do names[#names + 1] = 'text' .. i values[#values + 1] = 'word ' .. i end\nfor i = 0, 3 do names[#names + 1] = 'picture' .. i values[#values + 1] = 'star' end\nlocal w\n"
                    + "function onWindow() end\n"
                    + "function open(name) w = windows.open(name) end\n"
                    + "function close() windows.close(w) end\n"
                    + "function fill() windows.fill(w, names, values) end\n"
                    + "function each() for i, n in ipairs(names) do if i <= 96 then windows.text(w, n, values[i]) else windows.picture(w, n, values[i]) end end end\n"
                    + "function rows() windows.rows(w, 'list', { 'text', 'button' }, values) end\n"
                    + "function move() windows.move(w, { { y = -1500 }, { y = 0, seconds = 0.4, ease = 'over' } }) end";
            New(script, lua ? "lua.wasm" : "quickjs.wasm", big, list);
            Resources.Given["star"] = new Sprite { name = "star" };
            foreach (string line in Debug.Lines)
                Console.WriteLine(line);
            ScriptHost host = Host();
            Store store = sample.gameObject.GetComponent<WasmBehaviour>().Instance.Store;
            foreach (string what in new[] { "open big", "fill", "each", "move", "open w", "rows" })
            {
                double first = 0,
                    best = double.MaxValue;
                long steps = 0;
                string[] words = what.Split(' ');
                for (int i = 0; i < 30; i++)
                {
                    // Each time in a window that is new.
                    if (words.Length == 1)
                        host.Call("open", what == "rows" ? "w" : "big");
                    var watch = Stopwatch.StartNew();
                    host.Call(words[0], words.Skip(1).ToArray<object>());
                    double ms = watch.Elapsed.TotalMilliseconds;
                    steps = store.MaxSteps - store.Fuel;
                    first = i == 0 ? ms : first;
                    best = Math.Min(best, ms);
                    host.Call("close");
                }
                Console.WriteLine(
                    (lua ? "Lua        " : "JavaScript ")
                        + what
                        + ": "
                        + steps
                        + " steps, "
                        + first.ToString("0.00")
                        + " ms the first time, "
                        + best.ToString("0.00")
                        + " ms later"
                );
            }
        }
        return 0;
    }
}
