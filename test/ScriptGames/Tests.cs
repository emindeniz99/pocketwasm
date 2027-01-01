// The sample Script Games on the stand-in for Unity: each game reaches a goal, a changed script takes effect and keeps its state, errors and endless loops leave the game playing, and tools/live sends scripts from outside.
//   games ENGINES RESOURCES        the tests. ENGINES has quickjs.wasm and lua.wasm
//   games ENGINES RESOURCES cost   calls, steps and time for each frame of the games
//   games ENGINES RESOURCES play ADDRESS CODE [SECONDS]   a game without a window that tools/live can talk to
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using PocketWasm;
using PocketWasm.Samples.Games;
using UnityEngine;
using UnityEngine.Networking;
using Debug = UnityEngine.Debug;

static partial class Program
{
    static int bad,
        good;
    static string engines;
    static readonly Dictionary<string, WasmFile> files = new Dictionary<string, WasmFile>();
    static ScriptGames game;

    // What the sample names before somebody changes the list in the Inspector.
    static string[] atFirst;
    static readonly string[] games =
    {
        "arena.js",
        "board.lua",
        "towers.js",
        "weather.lua",
        "quiz.js",
        "topple.js",
        "sand.lua",
    };
    static readonly List<string> said = new List<string>();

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

    static ScriptGames New(string first)
    {
        Scene.Clear();
        said.Clear();
        PlayerPrefs.All.Clear();
        Physics.Outside = new Falls();
        Time.Step = 1f / 60;
        game = new GameObject().AddComponent<ScriptGames>(g =>
        {
            g.JavaScript = Engine("quickjs.wasm");
            g.Lua = Engine("lua.wasm");
            atFirst = g.Games;
            g.Games = first == null ? new string[0] : new[] { first };
        });
        game.Said += (kind, text) => said.Add(kind + ": " + text);
        Frames(1);
        return game;
    }

    static void Frames(int count)
    {
        for (int i = 0; i < count; i++)
            Scene.Frame();
    }

    static ScriptGames.Answer Do(string what, string name = "", string code = "", bool on = false)
    {
        return game.Do(
            new ScriptGames.Command
            {
                @do = what,
                name = name,
                code = code,
                on = on,
            }
        );
    }

    // A line in the script that plays.
    static string Run(string code)
    {
        ScriptGames.Answer a = Do("run", "", code);
        return a.ok ? a.text : "error: " + a.text;
    }

    static string Said()
    {
        string all = string.Join(" | ", said);
        said.Clear();
        return all;
    }

    // A finger from one place to another, both as the script counts.
    static void Pull(double x, double y, double toX, double toY)
    {
        game.Do(
            new ScriptGames.Command
            {
                @do = "touch",
                x = (float)x,
                y = (float)y,
                toX = (float)toX,
                toY = (float)toY,
                seconds = 0.2f,
            }
        );
        Frames(20);
    }

    static void Tap(double x, double y)
    {
        Pull(x, y, x, y);
    }

    // Which place in the order of drawing a thing of the script has.
    static int Above(string thing)
    {
        string[] place = Run("stage.place(" + thing + ")").Trim('[', ']').Split(',');
        return Scene
            .All.OfType<SpriteRenderer>()
            .Single(s =>
                s.gameObject.activeSelf
                && s.transform.parent.gameObject.activeSelf
                && Math.Abs(s.transform.parent.localPosition.x - double.Parse(place[0])) < 0.01
                && Math.Abs(s.transform.parent.localPosition.y - double.Parse(place[1])) < 0.01
            )
            .sortingOrder;
    }

    // What the player sees written.
    static string Seen(bool withHost = true)
    {
        return string.Join(
            " | ",
            Scene
                .All.OfType<TextMesh>()
                .Where(t => t.gameObject.activeSelf && t.transform.parent.gameObject.activeSelf)
                .Select(t => t.text)
                .Where(t => !t.Contains(" fps") && (withHost || !t.Contains("arena.js")))
                .OrderBy(t => t, StringComparer.Ordinal)
        );
    }

    // ---- the games

    static void Arena()
    {
        New("arena.js");
        Has("the arena begins", Said(), "note: arena.js begins from the front.");
        Has("it shows its words", Seen(), "Wave 1");
        int frames = 0;
        // The hero shoots by himself, and the player runs in circles.
        for (; frames < 6000 && Run("state.shop") != "true"; frames += 30)
        {
            Input.Keys.Clear();
            Input.Keys.Add(
                new[] { KeyCode.UpArrow, KeyCode.RightArrow, KeyCode.DownArrow, KeyCode.LeftArrow }[frames / 30 % 4]
            );
            Frames(30);
        }
        Input.Keys.Clear();
        Is("the first wave is done", frames < 6000 && Run("state.wave") != "0", true);
        Frames(60);
        Has("the shop is open", Seen(), "Next wave");
        string monsters = Run("Object.keys(state.monsters).length");
        Is("nobody is left", monsters, "0");
        Run("state.gold = 100");
        string power = Run("state.power");
        Tap(0, 14);
        Is("stronger shots", Run("state.power") != power && double.Parse(Run("state.gold")) < 100, true);
        string wave = Run("state.wave");
        Tap(0, -24);
        Is("the next wave", Run("state.wave"), double.Parse(wave) + 1);
        bool hasCome = false;
        for (int i = 0; i < 40 && !hasCome; i++)
        {
            Frames(5);
            hasCome = Run("stage.near(0, 0, 999, 'monsters').length") != "0";
        }
        Is("monsters come again", hasCome, true);
        Is("no word of an error", Said(), "");
        Is("it had sounds", AudioSource.Played > 10, true);
    }

    static void Steering()
    {
        New("arena.js");
        // As a player: the mouse, in pixels. The middle of the screen is 270, 480.
        Frames(5);
        Input.mousePosition = new Vector2(270, 480);
        Input.IsDown = true;
        Frames(1);
        Input.mousePosition = new Vector2(370, 480);
        Frames(30);
        double x = double.Parse(Run("stage.place(state.hero)[0]"));
        Input.IsDown = false;
        Frames(2);
        Is("half a second to the right with 38 in a second", Math.Abs(x - 19) < 1.5, true);
        double then = double.Parse(Run("stage.place(state.hero)[0]"));
        Frames(30);
        Is("and it stands", Math.Abs(double.Parse(Run("stage.place(state.hero)[0]")) - then) < 0.01, true);
    }

    static void Board()
    {
        New("board.lua");
        Is(
            "six seeds",
            Run("(function() local n = 0 for _, l in ipairs(state.cells) do n = n + l end return n end)()"),
            6
        );
        // Pull equal ones together until somebody can be served.
        int moves = 0;
        for (; moves < 200 && Run("state.served") == "0"; moves++)
        {
            int[] cells = Run("state.cells").Trim('[', ']').Split(',').Select(int.Parse).ToArray(),
                orders = Run("state.orders").Trim('[', ']').Split(',').Select(int.Parse).ToArray();
            int order = Array.FindIndex(orders, o => cells.Contains(o));
            if (order >= 0)
            {
                Tap((order - 1) * 31, 52);
                continue;
            }
            int from = -1,
                to = -1;
            for (int i = 0; i < cells.Length && from < 0; i++)
                if (cells[i] > 0 && (to = Array.IndexOf(cells, cells[i], i + 1)) > 0)
                    from = i;
            if (from < 0)
            {
                Tap(-22, -69);
                continue;
            }
            Pull(X(from), Y(from), X(to), Y(to));
            Is("a better plant", Run("state.cells[" + (to + 1) + "]"), cells[from] + 1);
        }
        Is("somebody got a plant", Run("state.served") + " " + (int.Parse(Run("state.gold")) >= 8), "1 True");
        Frames(60);
        Has("the counter ran up", Seen(), "Gold " + Run("state.gold"));
        Is("no word of an error", Said().Replace("note: board.lua begins from the front.", ""), "");
        double X(int cell) => (cell % 5 - 2) * 16;
        double Y(int cell) => 28 - cell / 5 * 16;
    }

    // ---- frames a second

    static string Rate()
    {
        return UnityEngine.Application.targetFrameRate + " " + QualitySettings.vSyncCount;
    }

    static void Rates()
    {
        // It lay over a button of the board at first.
        foreach (string one in games)
        {
            New(one);
            Frames(40);
            TextMesh[] texts = Scene
                .All.OfType<TextMesh>()
                .Where(t => t.gameObject.activeSelf && t.transform.parent.gameObject.activeSelf)
                .ToArray();
            float High(TextMesh t) => t.transform.parent.localPosition.y;
            float line = High(texts.Single(t => t.text.Contains(" fps")));
            Is(
                one + ": the line of the speed is above all of the game",
                texts.All(t => t.text.Contains(" fps") || High(t) < line - 2),
                true
            );
        }
        New("arena.js");
        Is("a PC and a browser follow their screen by themselves", Rate(), "-1 1");
        game.Do(new ScriptGames.Command { @do = "rate", x = 30 });
        Is("30 are asked for, which a wait for the screen would hide", Rate(), "30 0");
        Do("rate");
        Is("back to the screen", Rate(), "-1 1");
        Frames(40);
        string said = Scene.All.OfType<TextMesh>().Select(t => t.text).Single(t => t.Contains(" fps"));
        Has("the line in the corner", said, "60 fps, script ");
        game.ShowSpeed = false;
        Frames(1);
        Is(
            "and without it",
            Scene.All.OfType<TextMesh>().Single(t => t.text.Contains(" fps")).gameObject.activeSelf,
            false
        );
        // A phone begins with 30, and a screen of 59.94 is one of 60.
        UnityEngine.Application.platform = RuntimePlatform.Android;
        foreach (double screen in new[] { 59.94, 120 })
        {
            Screen.currentResolution = new Resolution { refreshRateRatio = new RefreshRate { value = screen } };
            New("arena.js");
            Is("a phone of " + screen, Rate(), Math.Round(screen) + " 0");
        }
        UnityEngine.Application.platform = RuntimePlatform.LinuxPlayer;
        UnityEngine.Application.targetFrameRate = -1;
        QualitySettings.vSyncCount = 1;
    }

    // ---- a script changes

    static string Text(string name)
    {
        return Resources.Load<TextAsset>(name).text;
    }

    // Two new games were in the folder and in no list, so nobody who opened the sample saw them, and each test named them itself.
    static void Names()
    {
        New(null);
        var there = new List<string>();
        foreach (string file in Directory.GetFiles("Assets", "*.*.txt"))
            there.Add(Path.GetFileNameWithoutExtension(file));
        there.Sort(string.CompareOrdinal);
        var named = new List<string>(atFirst);
        named.Sort(string.CompareOrdinal);
        Is("the sample names each game that it has", string.Join(" ", named), string.Join(" ", there));
    }

    static void Change()
    {
        New("arena.js");
        Frames(200);
        // It stands still, so that nothing else changes.
        Run("stage.pace(0); state.gold = 77; state.hp = 3");
        string monsters = Run("stage.near(0, 0, 999, 'monsters')"),
            place = Run("stage.place(state.hero)");
        Said();
        string code = Text("arena.js").Replace("'Gold '", "'Coins '").Replace("..gggg..", "..rrrr..");
        ScriptGames.Answer a = Do("script", "arena.js", code);
        Is("a change", a.ok + " " + a.text, "True arena.js has changed, and its state is still there.");
        Frames(40);
        Has("the new words are there", Seen(), "Coins 77");
        Is("the old ones are not", Seen().Contains("Gold"), false);
        Has("the state stays", Seen(), "Life 3");
        Is(
            "the monsters stay",
            monsters.Trim('[', ']').Split(',').All(m => Run("stage.near(0, 0, 999, 'monsters')").Contains(m)),
            true
        );
        Is("the hero stays", Run("stage.place(state.hero)"), place);
        Is(
            "a slime of the same thing is red now",
            Scene
                .All.OfType<SpriteRenderer>()
                .Any(s => s.sprite?.texture.Points.Any(p => p.r == 0xe5 && p.g == 0x48) == true),
            true
        );
        a = Do("script", "arena.js", code, true);
        Frames(30);
        Is("from the front", a.text + Run("state.gold"), "arena.js begins from the front.0");
        // The state of another form: the new script cannot live with it, and begins anew.
        code =
            "function start() { state = { list: [1] } } function build() { stage.text('n' + state.list.length, 0, 0, 9) }";
        a = Do("script", "arena.js", code);
        Has(
            "a state of another form",
            a.ok + " " + a.text,
            "True arena.js begins from the front. It could not go on with the old state: arena.js, in build: arena.js:1:"
        );
        Frames(1);
        Has("and it runs", Seen(), "n1");
        // Lua.
        New("board.lua");
        Run("state.gold = 5");
        a = Do("script", "board.lua", Text("board.lua").Replace("New seed", "One seed"));
        Frames(60);
        Is("a change in Lua", a.ok + " " + a.text, "True board.lua has changed, and its state is still there.");
        Is("its button and its state", Seen().Contains("One seed") && Seen().Contains("Gold 5"), true);
        // What cannot be kept is said, and the game goes on.
        Run("state.f = function() end");
        a = Do("script", "board.lua", Text("board.lua"));
        Has(
            "a function in the state",
            a.ok + " " + a.text,
            "True board.lua begins from the front. Its state could not be kept"
        );
    }

    static void Errors()
    {
        New("arena.js");
        Frames(100);
        Run("state.gold = 9");
        Said();
        string things = Run("stage.near(0, 0, 999, 'monsters').length"),
            seen = Seen(false);
        ScriptGames.Answer a = Do(
            "script",
            "arena.js",
            Text("arena.js").Replace("state.next -= seconds", "state.next -= second")
        );
        Is(
            "an error in frame",
            a.ok + " " + a.text,
            "False arena.js, in frame: arena.js:"
                + (1 + Text("arena.js").Split('\n').ToList().FindIndex(l => l.Contains("state.next -= seconds")))
                + ":17: ReferenceError: second is not defined"
        );
        Has("it says who plays on", Said(), "The script from before plays on.");
        string kept = Run("state.gold") + Run("stage.near(0, 0, 999, 'monsters').length");
        Frames(1);
        Is("and all is as before", kept + Seen(false), "9" + things + seen);
        Has("the player reads why", Seen(), "script from before plays on.");
        Do("script", "arena.js", Text("arena.js"));
        Frames(1);
        Is("and no longer when the script is right again", Seen().Contains("plays on."), false);
        Said();
        a = Do("script", "arena.js", "function frame( {");
        Has("a script that is none", a.ok + a.text, "Falsearena.js: arena.js:1:");
        Frames(400);
        Is("the game goes on", Run("state.gold") != "" && Run("state.next") != "", true);
        // Later, in the middle of the game: once in the log, and the frames go on.
        Said();
        a = Do(
            "script",
            "arena.js",
            Text("arena.js").Replace("state.safe -= seconds", "state.safe -= seconds; if (state.bad) nobody()"),
            true
        );
        Is("it runs at first", a.ok, true);
        Run("state.bad = true");
        Said();
        Frames(100);
        Has("the error of a later frame", Said(), "error: arena.js, in frame: arena.js:");
        Frames(100);
        Is("once, and not in each frame", Said(), "");
        Run("state.bad = false");
        Frames(10);
        Is("then all is well", Said(), "");
        Run("stage.pace(0); state.gold = 51");
        a = Do("script", "x.lua", "function build() stage.nobody() end");
        Has("an error in Lua", a.text, "x.lua, in build: x.lua:1: ");
        Is("another game that fails leaves this one", Run("state.gold"), 51);
        a = Do("script", "arena.js", "stage.add('cat', 0, 0, 5)");
        Has("a picture that is not there", a.text, "arena.js:1:6: Error: no picture \"cat\": call picture first");
        a = Do("script", "arena.js", "stage.move(1, NaN, 0)");
        Has("no number", a.text, "not a number that the stage can take: NaN");
        a = Do("script", "arena.js", "for (;;) stage.add('box', 0, 0, 5)");
        Has("too many things", a.text, "there are 1500 things already");
        Is("and the arena still plays", Run("state.gold"), 51);
    }

    static void Loops()
    {
        New("arena.js");
        Frames(100);
        Run("state.gold = 9");
        Said();
        string code = Text("arena.js").Replace("state.wait -= seconds", "while (true) {}");
        var watch = Stopwatch.StartNew();
        ScriptGames.Answer a = Do("script", "arena.js", code);
        Is(
            "an endless loop",
            a.ok + " " + a.text,
            "False arena.js, in frame: stopped after 5 million steps. An endless loop?"
        );
        Console.WriteLine("  an endless loop held the game for " + watch.ElapsedMilliseconds + " ms, on this machine");
        Said();
        Frames(300);
        Is("the arena plays on", Run("state.gold") != "0" && Said() == "", true);
        // One that begins later: the engine is lost, and a new one goes on from a second ago.
        a = Do(
            "script",
            "arena.js",
            Text("arena.js").Replace("state.wait -= seconds", "state.wait -= seconds; if (state.bad) for (;;);"),
            true
        );
        Run("state.gold = 500");
        Frames(70);
        string monsters = Run("Object.keys(state.monsters).length");
        Said();
        Run("state.bad = true");
        Frames(1);
        Is(
            "a loop in the middle of the game",
            Said(),
            "error: arena.js, in frame: stopped after 5 million steps. An endless loop? | note: The game goes on from a second ago."
        );
        Is("with its state", Run("state.gold >= 500 && state.gold < 510"), "true");
        Is(
            "what the state knows is there, and nothing else",
            Run(
                "JSON.stringify(Object.keys(state.monsters).map(Number).sort()) === JSON.stringify(stage.near(0, 0, 999, 'monsters').sort())"
            ),
            "true"
        );
        // Again and again, half a second after each start: the script from before takes its place.
        New("arena.js");
        Frames(400);
        // The shop would stop it.
        Run("state.shop = false; state.left = 99; state.hp = 99; stage.pace(1)");
        Do(
            "script",
            "arena.js",
            "let frames = 0\n"
                + Text("arena.js")
                    .Replace("state.wait -= seconds", "state.wait -= seconds; if (frames++ > 30) for (;;);")
        );
        Said();
        Frames(80);
        string all = Said();
        Has("the first time it goes on", all, "note: The game goes on from a second ago.");
        Has(
            "the second time it is the one from before",
            all,
            "note: It was stopped twice, so the script from before plays on."
        );
        Frames(200);
        Is("which has no loop", Said() + Run("typeof frames"), "\"undefined\"");
        // In a touch, and in Lua.
        New("board.lua");
        Do(
            "script",
            "board.lua",
            Text("board.lua")
                .Replace("elseif thing == seedButton then", "elseif thing == seedButton then while true do end")
        );
        Run("state.gold = 7");
        Frames(70);
        Said();
        Tap(-22, -69);
        Has("a loop behind a button", Said(), "error: board.lua, in touch: stopped after 5 million steps");
        Frames(5);
        Has("the board plays on", Seen(), "Gold 7");
        a = Do("run", "", "while true do end");
        Is("a loop from the terminal", a.ok + Run("state.gold"), "False7");
        // A memory without end.
        a = Do("script", "board.lua", "local t = {} while true do t[#t + 1] = string.rep('x', 100000) .. #t end");
        Is("all of the memory", a.ok + " " + (Run("state.gold") == "7"), "False True");
    }

    static void Stages()
    {
        New(null);
        ScriptGames.Answer a = Do(
            "script",
            "a.js",
            "function build() { a = stage.add('box', 0, 0, 10); b = stage.add('circle', 50, 0, 10); stage.group(b, 'b') } "
                + "function arrived(x) { console.log('there ' + (x === a)) } function touch(...x) { console.log(x.slice(0, 1) + ' ' + (x[3] === c)) } let c = 0"
        );
        Is("a game of one line", a.ok, true);
        Said();
        Run("stage.move(a, 30, 0, 0.5, 'straight')");
        Frames(15);
        double x = double.Parse(Run("stage.place(a)[0]"));
        Is("half of the way", Math.Abs(x - 15) < 1, true);
        Frames(20);
        Is("the end", Run("stage.place(a)") + Said(), "[30,0]print: there true");
        // What lies above what. After 499 things a new one was below the old ones.
        Run("n = stage.text('', 0, 40, 8); stage.count(n, 7, 0, 'Gold ')");
        Frames(1);
        Has("a number at once", Seen(), "Gold 7");
        Is("the newer one is above", Above("b") > Above("a"), true);
        Run("stage.drag(a)");
        int wrong = 0;
        for (int i = 0; i < 520; i++)
        {
            Run("if (c) stage.remove(c); c = stage.add('circle', 50, 20, 10)");
            Frames(1);
            if (Above("c") < Above("b") || Above("b") < Above("a"))
                wrong++;
        }
        Is("also after 499 things", wrong, 0);
        game.Do(
            new ScriptGames.Command
            {
                @do = "touch",
                x = 30,
                toX = 30,
                seconds = 0.5f,
            }
        );
        Frames(5);
        Is("what the finger pulls is above all of its layer", Above("a") > Above("c") && Above("a") < 1000, true);
        Frames(40);
        Is("and then in its place again", Above("a") < Above("b"), true);
        Run("stage.remove(c); stage.remove(n); c = 0");
        Said();

        Run("stage.path(a, [30, 20, 0, 20], 100)");
        Frames(40);
        Is("a path", Run("stage.place(a)") + Said(), "[0,20]print: there true");
        Run("stage.pace(0); stage.move(a, 0, 0, 0.1)");
        Frames(20);
        Is("a stopped game", Run("stage.place(a)"), "[0,20]");
        Run("stage.pace(1)");
        Frames(20);
        Is("and on", Run("stage.place(a)"), "[0,0]");
        Said();
        Run("stage.chase(a, b, 50)");
        Frames(120);
        Is("it comes near", Run("stage.group(a, 'a'); stage.hits('a', 'b').length"), 2);
        Is("the nearest first", Run("stage.near(50, 0, 99, 'a').length + stage.near(-90, 0, 9, 'a').length"), 1);
        Run("c = stage.button('Go', 0, -30, 30, 10); stage.add('star', 0, -30, 5)");
        Tap(0, -30);
        Is("a button below a picture", Said(), "print: press true");
        Run("wall = stage.add('box', 0, -30, 50); stage.layer(wall, 10)");
        Tap(0, -30);
        Is("a window covers it", Said(), "print: down false | print: up false");
        Run("stage.remove(wall)");
        Pull(0, -30, 40, 40);
        Is("the finger leaves the button", Said(), "");
        Run("stage.remove(a); stage.move(a, 1, 1, 1); stage.flash(a); stage.label(a, 'x')");
        Is("one that is gone", Run("stage.place(a).length"), 0);
        Run("stage.save('best', '12')");
        Frames(1);
        Is(
            "what is kept",
            Run("stage.load('best') + stage.load('other')") + PlayerPrefs.All["script-games/a.js"],
            "\"12\"{\"names\":[\"best\"],\"texts\":[\"12\"]}"
        );
        int before = Scene.Made.Count;
        for (int i = 0; i < 20; i++)
        {
            Run("stage.burst(0, 0, 'red', 40); stage.rise('+1', 0, 0)");
            Frames(60);
        }
        Is("sparks are used again", Scene.Made.Count - before < 200, true);
        Run("stage.picture('flag', ['rrrr', 'wwww']); stage.add('flag', 0, 0, 40, 20)");
        Frames(1);
        Transform flag = Scene.All.OfType<SpriteRenderer>().Last(s => s.sprite?.texture.width == 4).transform;
        // The sprite is 1 wide and half as high.
        Is("a picture that is not square", flag.localScale.x + " " + flag.localScale.y, "40 40");
        // 201 pictures with names of 300,000 letters were 117 MB that no limit of the script counts.
        Is("a name of 40 letters", Run("stage.picture('x'.repeat(40), ['w'])"), "null");
        Has(
            "and not more",
            Run("stage.picture('x'.repeat(41), ['w'])"),
            "the name of a picture has 40 letters at most: 41"
        );
        ScriptGames.Answer look = Do("look");
        Has("the screen as text", look.text, "\"words\":\"Go\"");
        Is(
            "wrong colours and letters",
            Run("stage.add('box', 0, 0, 1, 1, 'mauve')").Contains("no colour \"mauve\""),
            true
        );
        Is("a hole and a shape", Run("stage.picture('x', ['.w', 'zz'])").Contains("no colour has the letter z"), true);
        Has(
            "nothing in place of a text",
            Run("stage.text(null, 0, 0, 9)"),
            "text: argument 1 should be a text and is null"
        );
        Is("no such command", Do("jump").text, "no command jump");
    }

    // Each game has its own texts on the device, from its first line on, and a script that the game refuses has written nothing.
    static void Keeps()
    {
        New(null);
        const string first =
            "function start() { n = Number(stage.load('best')) + 1; stage.save('best', String(n)) } let n; function read() { return stage.load('best') }";
        bool play(string name, string code) => Do("script", name, code, true).ok;
        Is("a game that keeps something in its start", play("first.js", first), true);
        Is("has it then", Run("read()"), "\"1\"");
        Is("and in its next start", play("first.js", first) + Run("read()"), "True\"2\"");
        Is(
            "another game does not see it",
            play("second.js", first.Replace("String(n)", "'second ' + n")) + Run("read()"),
            "True\"second 1\""
        );
        Frames(1);
        Is("nor the first one that of the other", play("first.js", first) + Run("read()"), "True\"3\"");
        // Refused: another game, and another version of the one that plays.
        string wrong = "const was = stage.load('best'); stage.save('best', 'wrong'); function start() { null.x }";
        foreach (string name in new[] { "second.js", "first.js" })
        {
            Is("a script with a mistake, " + name, play(name, wrong), false);
            Frames(2);
            Is("the one that plays has its text", Run("read()"), "\"3\"");
        }
        Is(
            "the refused one left nothing",
            play("second.js", first.Replace("Number(stage.load('best')) + 1", "stage.load('best')")) + Run("read()"),
            "True\"second 1\""
        );
        Run("stage.save('best', '9')");
        Frames(1);
        // A game has room for 100,000 letters in all, names too, however many names its script thinks of.
        Has(
            "too much",
            Run("for (let i = 10; i < 22; i++) stage.save('k' + i, 'x'.repeat(10000))"),
            "the texts that a game keeps have 100000 letters together at most"
        );
        Is("what fits is there", Run("stage.load('k18').length + stage.load('k19').length"), "10000");
        Is(
            "a new text takes the room of the old one",
            Run("stage.save('k18', 'y'.repeat(10000)); stage.load('k18')[0]"),
            "\"y\""
        );
        Run("for (let i = 10; i < 19; i++) stage.save('k' + i, ''); stage.save('k20', 'x'.repeat(10000))");
        Is("shorter ones make room", Run("stage.load('k20').length"), "10000");
        Frames(1);
        Is(
            "one key for each game",
            string.Join(" ", PlayerPrefs.All.Keys.OrderBy(k => k)),
            "script-games/first.js script-games/second.js"
        );
        PlayerPrefs.IsFull = true;
        Said();
        Run("stage.save('best', '8')");
        Frames(1);
        PlayerPrefs.IsFull = false;
        Has("a device without room", Said(), "error: second.js: its texts are not kept: Could not store");
        game = new GameObject().AddComponent<ScriptGames>(g =>
        {
            g.JavaScript = Engine("quickjs.wasm");
            g.Games = new string[0];
        });
        Is(
            "the app starts again",
            play("second.js", first.Replace("String(n)", "'second ' + n")) + Run("read()"),
            "True\"second 10\""
        );
        // It counts what it reads back.
        Has(
            "with the room that is left",
            Run("for (let i = 30; i < 40; i++) stage.save('k' + i, 'x'.repeat(10000))"),
            "100000 letters"
        );
        Is("and not more", Run("stage.load('k37').length + stage.load('k38').length"), "10000");
    }

    // A script sends off as many things as there may be, and each that arrives is a call. 1,490 calls below the limit of one held a frame for 12 seconds.
    static void Arrivals()
    {
        New(null);
        Do(
            "script",
            "a.js",
            "let heard = [], ids = []; function start() { for (let i = 0; i < 60; i++) ids.push(stage.add('circle', i, 0, 1)) } function send() { for (const id of ids) stage.move(id, 0, 0, 0.001) } function arrived(x) { heard.push(x); for (let i = 0; i < 20000; i++); }",
            true
        );
        Run("send()");
        int most = 0,
            frames = 0;
        for (int before = 0; frames < 200 && before < 60; frames++)
        {
            Frames(1);
            int now = int.Parse(Run("heard.length"));
            most = Math.Max(most, now - before);
            before = now;
        }
        Is("some in each frame, " + most + " at most, in " + frames + " frames", most < 20 && frames > 3, true);
        Is(
            "all of them, once, in their order",
            Run("String(heard) === String(ids)") + Said().Contains("error"),
            "trueFalse"
        );
        // One that is stopped goes on from a second ago, and what had arrived since is over.
        Run("heard = []; send(); arrived = () => { while (true); }");
        Frames(3);
        Has("an endless loop in arrived", Said(), "in arrived: stopped after");
    }

    // To look for pairs costs a script the same for two things and for a million pairs. 3,300 such calls, within the steps of a frame, took 11 seconds.
    static void Hits()
    {
        New(null);
        Do(
            "script",
            "a.js",
            "function start() { for (const name of ['a', 'b']) for (let i = 0; i < 400; i++) stage.group(stage.add('circle', i * 2, name === 'a' ? 0 : 50, 1), name) } let most = 0; function many(n) { for (most = 0; most < n; most++) stage.hits('a', 'b'); return most } function frame() { if (every) many(every) } let every = 0",
            true
        );
        Is("400 things against 400 others, three times", Run("many(3)"), "3");
        Has(
            "and once more",
            Run("stage.hits('a', 'b')"),
            "stage.hits and stage.near compare 500000 things in a frame at most"
        );
        Is("a pair less is fine in the next frame", Frame(1) + Run("many(1)"), "1");
        Run("every = 3000");
        Frames(1);
        Has("in frame the script hears it too", Said(), "in frame: a.js:1:");
        Is("and it stopped there", Run("most"), "3");
        Run("every = 0");
        Frames(1);
        Has(
            "to look through all things for groups that nobody has is work too",
            Run("for (let i = 0; i < 1000; i++) stage.hits('x', 'y')"),
            "stage.hits and stage.near compare"
        );
        Frames(1);
        Has(
            "near looks through them as well",
            Run("for (let i = 0; i < 1000; i++) stage.near(0, 0, 1, 'x')"),
            "stage.hits and stage.near compare"
        );
    }

    static string Frame(int count)
    {
        Frames(count);
        return "";
    }

    // The towers of docs and more: towers.js has to be winnable by a player who builds.
    static void Towers()
    {
        New("towers.js");
        Has("the towers begin", Seen(), "Wave 1");
        string first = Run("spots[0]"),
            second = Run("spots[1]");
        foreach (string spot in new[] { first, second })
        {
            double[] at = spot.Trim('[', ']').Split(',').Select(double.Parse).ToArray();
            Tap(at[0], at[1]);
        }
        Is("two towers", Run("state.towers.length"), 2);
        int frames = 0;
        for (; frames < 6000 && Run("state.wave") == "1"; frames += 30)
            Frames(30);
        Is("the first wave is gone", Run("state.wave") + " " + (double.Parse(Run("state.lives")) > 0), "2 True");
        Is("no word of an error", Said().Replace("note: towers.js begins from the front.", ""), "");
    }

    // ---- weather.lua

    static double[] Numbers(string json)
    {
        return json.Trim('[', ']').Split(',').Select(double.Parse).ToArray();
    }

    // From the middle of a place to that of another one.
    static void Swap(int from, int to)
    {
        double[] a = Numbers(Run("{ placeOf(" + from + ") }")),
            b = Numbers(Run("{ placeOf(" + to + ") }"));
        Pull(a[0], a[1], b[0], b[1]);
    }

    // Until rows, falls and chains are over.
    static void Still()
    {
        for (int i = 0; i < 2000 && Run("state.wait > 0") == "true"; i++)
            Frames(1);
        Is("the board comes to rest", Run("state.wait > 0"), "false");
    }

    // A board as the test wants it, without a row, and what comes from above makes none.
    static void Lay(string rows, int kind)
    {
        New("weather.lua");
        Frames(40);
        Run(
            "(function() local n = 0 chance = chance or math.random math.random = function() n = n + 1 return n % 2 == 0 and 6 or n % 5 + 1 end end)()"
        );
        Run(
            "(function() state.cells = { "
                + string.Join(", -1, ", rows.Split(' ').Select(r => string.Join(", ", r.ToCharArray())))
                + ", -1 } state.kind = "
                + kind
                + " build() end)()"
        );
        Frames(30);
        Is(
            "no row before the pull",
            Run("(function() for c = 1, 49 do if row(c, 1) > 2 or row(c, 7) > 2 then return c end end return 0 end)()"),
            0
        );
        Said();
    }

    // Any pull that makes a row: [from, to], or an empty text.
    const string AnyMove =
        "(function() for c = 1, 49 do for _, s in ipairs { 1, 7 } do local good = change(c, c + s) change(c, c + s) if good then return { c, c + s } end end end return '' end)()";

    static void Weather()
    {
        New("weather.lua");
        Frames(20);
        Has("the goal and the moves", Seen(), "15 | Moves 15");
        Is("nothing is higher than the line of the speed", Highest() <= 60, true);
        // Who does nothing sees a hand that goes from a piece to its neighbour.
        double[] hand = new double[0],
            then = hand;
        for (int i = 0; i < 300 && hand.Length == 0; i++)
        {
            Frames(1);
            hand = PlacesOf("weather8");
        }
        Frames(40);
        then = PlacesOf("weather8");
        Is(
            "the hand shows a pull to a neighbour",
            hand.Length == 2 && Math.Abs(Math.Abs(then[0] - hand[0]) + Math.Abs(then[1] - hand[1]) - 14) < 1,
            true
        );
        Is("and stays large on its way", Things().Any(t => t.look == "weather8" && t.high == 24), true);
        Frames(60);
        Is("then it goes", PlacesOf("weather8").Length, 0);

        Lay("123451 345123 512345 234512 451234 123451 345123", 1);
        string cells = Run("state.cells");
        Swap(1, 2);
        Is("a pull for nothing goes back, and costs no move", Run("state.cells") + Run("state.used"), cells + "0");
        Frames(10);
        Is("the piece is at home again", Things().Count(t => t.x == -35 && t.y == 29.5 && t.look == "weather1"), 1);

        // No piece has one of its kind near enough for a row.
        Is("a board without a move", Run(AnyMove), "\"\"");
        Run("(function() math.random = chance end)()");
        Frames(420);
        Is("the wind mixes it, and there is one", Run(AnyMove) != "\"\"" && Run("state.cells") != cells, true);

        // The 1 of the fifth row makes three 1 below each other. Then the 3 above them falls beside two 3.
        Lay("123451 345123 512345 344512 214234 125451 133423", 3);
        Swap(29, 30);
        Still();
        Is("a pull costs a move", Run("state.used"), 1);
        Is("three pieces in the second row of a chain count twice", Run("state.got"), 6);
        Is("no hole stays", Run("state.cells").Contains("0"), false);
        Frames(30);
        Is("the cards say it", Seen().Contains("Moves 14") && Things().Any(t => t.words == "9"), true);
        cells = Run("state.cells");
        Is(
            "each place shows what the state says",
            string.Join(",", Numbers(cells).Where(k => k > 0).Select(k => "weather" + k)),
            string.Join(
                ",",
                Things()
                    .Where(t => t.look.StartsWith("weather", StringComparison.Ordinal) && t.y < 40)
                    .OrderBy(t => -t.y * 1000 + t.x)
                    .Select(t => t.look)
            )
        );

        // Four 1 beside each other in the last row leave a lightning, and it takes the row and the column to which it is pulled.
        Lay("123451 345123 512345 234512 451234 421551 112133", 5);
        Swap(38, 45);
        Still();
        Is("a lightning in place of four", Run("state.cells[44]"), 7);
        Run("state.got = 0");
        Swap(44, 37);
        int[] now = Numbers(Run("state.cells")).Select(n => (int)n).ToArray();
        Is(
            "the lightning takes its row and its column",
            string.Join(" ", now.Select((kind, i) => kind == 0 ? i + 1 : 0).Where(i => i > 0)),
            "2 9 16 23 30 36 37 38 39 40 41 44"
        );
        Is("and what it takes counts", Run("state.got") != "0", true);
        string got = Run("state.got");
        Said();
        Do("script", "weather.lua", Text("weather.lua"));
        Is(
            "a change in the middle of a fall",
            Said() + Run("state.got"),
            "note: weather.lua has changed, and its state is still there." + got
        );
        Still();
        Is("and the holes are filled", Run("state.cells").Contains("0"), false);

        // A player who pulls whatever makes a row, up to the second level.
        New("weather.lua");
        Frames(40);
        int pulls = 0;
        for (; pulls < 300 && Run("state.level") == "1"; pulls++)
        {
            if (Run("state.isOver") == "true")
            {
                Frames(30);
                Has("the end says what it was", Seen(), Run("open()") == "0" ? "Level 1 is done!" : "No moves left");
                Tap(0, -44);
                Frames(40);
                continue;
            }
            string move = Run(AnyMove);
            if (move == "\"\"")
            {
                // The wind mixes the pieces.
                Frames(500);
                continue;
            }
            string used = Run("state.used");
            Swap((int)Numbers(move)[0], (int)Numbers(move)[1]);
            Is("each pull is taken", Run("state.used"), double.Parse(used) + 1);
            Still();
        }
        Is("the second level asks for more", Run("state.level") + " " + Run("open()"), "2 20");
        Is("no word of an error", Said().Replace("note: weather.lua begins from the front.", ""), "");

        // Its numbers, changed while it plays.
        Run("state.used = 4");
        cells = Run("state.cells");
        Do("script", "weather.lua", Text("weather.lua").Replace("MOVES = 15", "MOVES = 30"));
        Frames(30);
        Is("more moves at once, on the same board", Seen().Contains("Moves 26") + Run("state.cells"), "True" + cells);
        Do("script", "weather.lua", Text("weather.lua").Replace("COLUMNS, ROWS = 6, 7", "COLUMNS, ROWS = 8, 8"));
        Frames(30);
        Is(
            "a larger board is dealt anew",
            Things().Count(t => t.y < 38 && t.look.StartsWith("weather", StringComparison.Ordinal)),
            64
        );
        // With one kind all goes at once. It ends with the level, and not in an endless loop.
        Do("script", "weather.lua", Text("weather.lua").Replace("KINDS = 5", "KINDS = 1"), true);
        Still();
        Is("one kind alone", Run("state.isOver") + " " + Run("open()"), "true 0");
        Is(
            "a change says so and nothing else",
            Said().Replace("note: weather.lua has changed, and its state is still there.", "").Replace(" | ", ""),
            "note: weather.lua begins from the front."
        );
    }

    // ---- quiz.js

    // The finger on an answer: 0 is the right one.
    static void Choose(int answer)
    {
        double[] at = Numbers(Run("stage.place(buttons[" + answer + "])"));
        Tap(at[0], at[1]);
    }

    static void Quiz()
    {
        New("quiz.js");
        Frames(20);
        Has("the first question", Seen().Replace("\n", " "), "Who has three hearts?");
        Has("and its answers", Seen(), "A horse | A shark | An octopus");
        Is("nothing is higher than the line of the speed", Highest() <= 60, true);
        Choose(0);
        double fast = double.Parse(Run("state.score"));
        Is("a right answer gives points, a fast one more", fast > 180 && fast <= 200, true);
        Is("the star for it", Things().Count(t => t.look == "star"), 1);
        Frames(80);
        Is("the next question comes by itself", Run("state.at"), 1);
        Frames(300);
        Choose(0);
        double slow = double.Parse(Run("state.score")) - fast;
        Is("a slow one gives less, and the second in a row 50 more", slow > 150 + 30 && slow < 150 + 60, true);
        Has("the row is told", Seen(), "2 in a row");
        Frames(80);
        Choose(1);
        Is(
            "a wrong one ends the row and gives nothing",
            Run("[state.score, state.streak]"),
            "[" + (fast + slow) + ",0]"
        );
        string right = Run("stage.place(buttons[0])[1]"),
            wrong = Run("stage.place(buttons[1])[1]");
        string Color(string y) =>
            Things().First(t => t.high > 9 && t.look == "box" && Math.Abs(t.y - double.Parse(y)) < 0.1).color;
        Is("the right one is green, and the chosen one red", Color(right) + Color(wrong), "#4cc26b#e5484d");
        Choose(0);
        Is("there is no second try", Run("state.results.length"), 3);
        Frames(140);
        Is("the time runs", Run("clock.length"), "10");
        Frames(200);
        Is("a part goes with each second", Run("clock.length"), Run("Math.ceil(SECONDS - state.used)"));
        Frames(420);
        Is(
            "nobody answered in time",
            Run("[state.results.length, state.results[3], state.wait > 0]"),
            "[4,false,true]"
        );
        Frames(140);

        // Its text and its time, changed while it asks.
        string score = Run("state.score");
        Run("state.at = 0; show()");
        Frames(120);
        string used = Run("state.used");
        Do(
            "script",
            "quiz.js",
            Text("quiz.js")
                .Replace("Who has three hearts?", "Who has my heart?")
                .Replace("SECONDS = 10", "SECONDS = 20")
        );
        Frames(1);
        Has("a question of my own at once", Seen().Replace("\n", " "), "Who has my heart?");
        Is(
            "the points stay, and the time that is gone",
            Run("state.score") + (Math.Abs(double.Parse(Run("state.used")) - double.Parse(used)) < 0.1),
            score + "True"
        );
        Is("and there is more of it", int.Parse(Run("clock.length")) > 15, true);
        Do("script", "quiz.js", Text("quiz.js").Replace("ROUND = 8", "ROUND = 3"));
        Frames(100);
        Has("a shorter round is over", Seen(), "2 of 4 are right");

        // A whole round without a mistake, and one more.
        Do("script", "quiz.js", Text("quiz.js"), true);
        for (int i = 0; i < 8; i++)
        {
            Frames(20);
            Choose(0);
            Frames(80);
        }
        Frames(100);
        score = Run("state.score");
        Has("the end", Seen(), "8 of 8 are right");
        Is(
            "the points are kept as the best",
            Seen().Contains("Your best round") + PlayerPrefs.All["script-games/quiz.js"],
            "True{\"names\":[\"best\"],\"texts\":[\"" + score + "\"]}"
        );
        Tap(0, -51);
        Is("the next round goes on in the list", Run("[state.at, state.score, state.results.length]"), "[8,0,0]");
        Run("state.results = Array(8).fill(false); show()");
        Frames(30);
        Has("the best stays", Seen(), "Your best: " + score);

        // Each question with many numbers that it can get: the answers differ, and the right one is right.
        int questions = int.Parse(Run("QUESTIONS.length"));
        for (int i = 0; i < questions; i++)
        {
            bool isText = Run("Array.isArray(QUESTIONS[" + i + "])") == "true";
            for (int n = 0; n < (isText ? 1 : 42); n++)
            {
                Run(
                    "state.n = "
                        + n
                        + "; drawn.forEach(old => stage.remove(old)); drawn = []; one = QUESTIONS["
                        + i
                        + "]; if (typeof one === 'function') one = one(state.n)"
                );
                string question = Run("one[0]");
                Is("three answers that differ: " + question, Run("one.length + ' ' + new Set(one).size"), "\"4 4\"");
                if (question.Contains("birds fly by"))
                    Is("as many birds as the answer says", Run("one[1]"), Run("drawn.length"));
                if (question.Contains("×"))
                    Is("the sum " + question, Run("eval(one[0].replace('×', '*').replace(' = ?', '')) - one[1]"), 0);
                Run("say(one[0])");
                string[] lines = Things().Last(t => t.color == "#3b3a6d").words.Split('\n');
                Is("it fits on the card: " + question, lines.Length < 4 && lines.All(l => l.Length <= 20), true);
            }
        }
        for (int n = 0; n < 3; n++)
        {
            Run(
                "state = { at: QUESTIONS.indexOf(stars), n: "
                    + n
                    + ", used: 0, wait: 0, results: [], score: 0, streak: 0 }; show()"
            );
            Frames(30);
            string look = Do("look").text;
            var angles = System
                .Text.Json.JsonDocument.Parse(look)
                .RootElement.GetProperty("screen")
                .GetProperty("things")
                .EnumerateArray()
                .Where(t => t.GetProperty("look").GetString() == "star" && t.TryGetProperty("angle", out _))
                .OrderBy(t => t.GetProperty("x").GetDouble())
                .Select(t => Math.Sign(t.GetProperty("angle").GetDouble()))
                .ToList();
            int other = angles.FindIndex(a => angles.Count(b => b == a) == 1);
            Is(
                "the star that turns the other way",
                Run("stars(" + n + ")[1]"),
                "\"The " + new[] { "left", "middle", "right" }[other] + " one\""
            );
        }
        Is(
            "no word of an error of the quiz",
            Said()
                .Replace("note: quiz.js begins from the front.", "")
                .Replace("note: quiz.js has changed, and its state is still there.", "")
                .Replace(" | ", ""),
            ""
        );
    }

    // The highest edge of all that is on the screen.
    static double Highest()
    {
        return Things().Max(t => t.y + t.high / 2);
    }

    static double[] PlacesOf(string look)
    {
        return Things().Where(t => t.look == look).SelectMany(t => new[] { t.x, t.y }).ToArray();
    }

    static List<(string look, double x, double y, double high, string color, string words)> Things()
    {
        using var all = System.Text.Json.JsonDocument.Parse(Do("look").text);
        return all
            .RootElement.GetProperty("screen")
            .GetProperty("things")
            .EnumerateArray()
            .Select(t =>
                (
                    t.GetProperty("look").GetString(),
                    t.GetProperty("x").GetDouble(),
                    t.GetProperty("y").GetDouble(),
                    t.GetProperty("height").GetDouble(),
                    t.GetProperty("color").GetString(),
                    t.TryGetProperty("words", out var words) ? words.GetString() : ""
                )
            )
            .ToList();
    }

    // ---- the numbers

    static readonly System.Reflection.FieldInfo hidden = typeof(ScriptGames).GetField(
        "game",
        System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic
    );

    static void Cost()
    {
        foreach (string name in games)
        {
            New(name);
            if (name == "arena.js")
                // A full screen: the tenth wave.
                Run("state.wave = 9; state.hp = 999; nextWave()");
            if (name == "towers.js")
                Run("state.gold = 999; for (const i in spots) buildAt(Number(i)); state.wave = 5");
            if (name == "sand.lua")
                Run("begin(20)");
            Frames(300);
            long calls = Calls(out _, out _),
                most = 0,
                all = 0,
                steps = 0,
                mostSteps = 0;
            long bytes = 0;
            var script = new List<double>();
            var times = new List<double>();
            for (int i = 0; i < 600; i++)
            {
                // These two do nothing until somebody plays: a pull or an answer in each second.
                string finger =
                    i % 60 != 0 ? ""
                    : name == "weather.lua"
                        ? "(function() local m = "
                            + AnyMove
                            + " local x, y = placeOf(m[1]) local a, b = placeOf(m[2]) return { x, y, a, b } end)()"
                    : name == "topple.js"
                        ? "(() => { if (state.balls < 1 || state.end) { start(2 + state.level % 7); build() } const ids = Object.keys(state.blocks), [x, y, z] = world.place(Number(ids[ids.length >> 1])), at = world.seen(x, y, z); return [...at, ...at] })()"
                    : name == "sand.lua"
                        ? "(function() if state.isOver or #state.undo > 12 then begin(20) end for a = 1, #jars do for b = 1, #jars do if not isBusy(a) and not isBusy(b) and fits(a, b) > 0 then choose(a) return { jars[b].x, jars[b].y, jars[b].x, jars[b].y } end end end end)()"
                    : name == "quiz.js" ? "[...stage.place(buttons[0]), ...stage.place(buttons[0])]"
                    : "";
                if (finger.Length > 0 && Run(finger) is string at && at[0] == '[' && at.Length > 2)
                    game.Do(
                        new ScriptGames.Command
                        {
                            @do = "touch",
                            x = (float)Numbers(at)[0],
                            y = (float)Numbers(at)[1],
                            toX = (float)Numbers(at)[2],
                            toY = (float)Numbers(at)[3],
                            seconds = 0.1f,
                        }
                    );
                calls = Calls(out _, out _);
                long begin = Stopwatch.GetTimestamp(),
                    had = GC.GetAllocatedBytesForCurrentThread();
                Frames(1);
                script.Add(((ScriptGame)hidden.GetValue(game)).LastMilliseconds);
                bytes += GC.GetAllocatedBytesForCurrentThread() - had;
                times.Add((Stopwatch.GetTimestamp() - begin) * 1000.0 / Stopwatch.Frequency);
                long now = Calls(out long s, out int things);
                most = Math.Max(most, now - calls);
                all += now - calls;
                steps += s;
                mostSteps = Math.Max(mostSteps, s);
                calls = now;
            }
            times.Sort();
            script.Sort();
            Calls(out _, out int count);
            var changes = new List<double>();
            for (int i = 0; i < 9; i++)
            {
                var watch = Stopwatch.StartNew();
                Do("script", name, Text(name));
                changes.Add(watch.Elapsed.TotalMilliseconds);
            }
            changes.Sort();
            Console.WriteLine(
                name
                    + ": calls for each frame "
                    + (all / 600.0).ToString("0.0")
                    + ", most "
                    + most
                    + "; steps of frame() "
                    + steps / 600
                    + ", most "
                    + mostSteps
                    + "; the script "
                    + script[300].ToString("0.000")
                    + " ms in the middle, 99 of 100 below "
                    + script[593].ToString("0.000")
                    + ", worst "
                    + script[599].ToString("0.000")
                    + "; a whole frame "
                    + times[300].ToString("0.00")
                    + " ms in the middle; things "
                    + count
                    + "; garbage "
                    + bytes / 600
                    + " bytes; a changed script holds one frame for "
                    + changes[4].ToString("0.0")
                    + " ms"
            );
        }
    }

    static long Calls(out long steps, out int things)
    {
        string look = Do("look").text;
        steps = Field(look, "steps");
        things = look.Split("\"id\":").Length - 1;
        return Field(look, "calls");
    }

    static long Field(string json, string name)
    {
        int at = json.IndexOf("\"" + name + "\":", StringComparison.Ordinal) + name.Length + 3;
        return long.Parse(json.Substring(at, json.IndexOf(',', at) - at));
    }

    // ---- a game for tools/live

    static void Play(string address, string code, double seconds)
    {
        var web = new HttpClient();
        UnityWebRequest.Outside = async q =>
        {
            var m = new HttpRequestMessage(new HttpMethod(q.method), q.Url);
            if (q.Body != null)
                m.Content = new ByteArrayContent(q.Body);
            foreach (string one in q.Asks)
                m.Headers.TryAddWithoutValidation(
                    one.Substring(0, one.IndexOf(':')),
                    one.Substring(one.IndexOf(':') + 2)
                );
            HttpResponseMessage r = await web.SendAsync(m).ConfigureAwait(false);
            var headers = r.Headers.ToDictionary(h => h.Key, h => h.Value.First(), StringComparer.OrdinalIgnoreCase);
            return ((int)r.StatusCode, await r.Content.ReadAsByteArrayAsync().ConfigureAwait(false), headers);
        };
        New(null);
        game.gameObject.AddComponent<LiveLink>(l =>
        {
            l.Address = address;
            l.Code = code;
        });
        var watch = Stopwatch.StartNew();
        double last = 0;
        int shown = 0;
        while (watch.Elapsed.TotalSeconds < seconds)
        {
            Time.Step = (float)(watch.Elapsed.TotalSeconds - last);
            last = watch.Elapsed.TotalSeconds;
            Frames(1);
            // What Unity's Console would show.
            for (; shown < Debug.Lines.Count; shown++)
                Console.WriteLine(Debug.Lines[shown]);
            System.Threading.Thread.Sleep(15);
        }
    }

    static int Main(string[] a)
    {
        engines = a[0];
        string folder = Path.Combine(Path.GetTempPath(), "script-games-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(folder, "Assets"));
        engines = Path.GetFullPath(engines);
        foreach (string file in Directory.GetFiles(a[1]))
            File.Copy(file, Path.Combine(folder, "Assets", Path.GetFileName(file)));
        File.Copy(Path.Combine(a[1], "../../../script-games.md"), Path.Combine(folder, "Assets", "guide.txt"));
        Directory.SetCurrentDirectory(folder);
        try
        {
            if (a.Length > 2 && a[2] == "cost")
                Cost();
            else if (a.Length > 2)
                Play(a[3], a[4], a.Length > 5 ? double.Parse(a[5]) : 1e9);
            else
                foreach (
                    Action test in new Action[]
                    {
                        Names,
                        Stages,
                        Keeps,
                        Arrivals,
                        Hits,
                        Arena,
                        Steering,
                        Rates,
                        Board,
                        Change,
                        Errors,
                        Loops,
                        Towers,
                        Weather,
                        Quiz,
                        Corners,
                        Solids,
                        SolidsStay,
                        Guide,
                        Topple,
                        ToppleLevels,
                        Sand,
                        SandLevels,
                    }
                )
                    try
                    {
                        test();
                    }
                    catch (Exception e)
                    {
                        Is(test.Method.Name, e, "no exception");
                    }
        }
        finally
        {
            Directory.SetCurrentDirectory("/");
            Directory.Delete(folder, true);
        }
        if (a.Length == 2)
            Console.WriteLine((bad == 0 ? "PASS: " : "FAIL: ") + good + " good, " + bad + " bad");
        return bad == 0 ? 0 : 1;
    }
}
