// PART FILES...: what scripts of a whole game cost through ScriptHost, in steps of the engine. Steps are the same on each device and under any load; run.sh says what each part needs.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using PocketWasm;

[Guest]
public sealed partial class Hero
{
    public int Hp { get; private set; } = 40;

    public int Heal(int points) => Hp += points;
}

[Guest]
public partial struct Row
{
    public string Text;
    public int Count;
    public bool On;
}

// One part of a window.
[Guest]
public sealed partial class Part
{
    public string Text { get; set; } = "";
    public string Picture { get; set; } = "";
    public bool Visible { get; set; } = true;
    [GuestHidden] public double X, Y;
    [GuestHidden] public int Pressed;

    public void Place(double x, double y) => (X, Y) = (x, y);

    // The number under which the script keeps its function.
    public void OnPress(int number) => Pressed = number;
}

[Guest("game")]
public sealed partial class Game
{
    [GuestHidden] public ScriptHost Scripts;
    [GuestHidden] public string Text = "";
    [GuestHidden] public readonly Part[] Parts = Enumerable.Range(0, 100).Select(i => new Part()).ToArray();
    [GuestHidden] public TaskCompletionSource<bool> Next = new TaskCompletionSource<bool>();
    [GuestHidden] public double Sum;

    public Hero Hero { get; } = new Hero();

    public double Add(double a, double b) => a + b;

    public Part Part(int i) => Parts[i];

    public void SetTexts(string[] texts)
    {
        for (int i = 0; i < texts.Length; i++)
            Parts[i].Text = texts[i];
    }

    public void Fill(Row[] rows) => Sum += rows.Length;

    public void Move(byte[] places)
    {
        foreach (float x in System.Runtime.InteropServices.MemoryMarshal.Cast<byte, float>(places))
            Sum += x;
    }

    public void MoveList(double[] places) => Sum += places.Length;

    // A list asks the script for the rows that come into sight.
    public void Refresh(int from, int to)
    {
        for (int i = from; i < to; i++)
            Sum += ((Dictionary<string, object>)Scripts.Call("row", i)).Count;
    }

    // The table, or one row of it, as JSON.
    public string Table() => Text;

    public string Row(int i) => Tables.Json(i, i + 1).Trim('[', ']');

    public Task NextFrame() => Next.Task;
}

sealed class One
{
    public readonly Game Game = new Game();
    public readonly ScriptHost Scripts;
    public readonly Store Store = new Store(new Limits { Bytes = 1L << 30, Fuel = long.MaxValue / 8 });
    public readonly Instance Engine;

    public One(string file)
    {
        Scripts = Game.Scripts = new ScriptHost().Add(Game);
        Engine = new Instance(new Module(File.ReadAllBytes(file)), Scripts.AddTo(new Imports()), Store);
        if (Engine.Export("_initialize") != null)
            Engine.Call("_initialize");
        Scripts.Start(Engine);
    }

    public long Run(string script)
    {
        Scripts.Run(script, "s");
        return Store.MaxSteps - Store.Fuel;
    }

    public long Call(string function, params object[] a)
    {
        Scripts.Call(function, a);
        return Store.MaxSteps - Store.Fuel;
    }
}

static class Tables
{
    public static string Json(int from, int to)
    {
        var s = new StringBuilder("[");
        for (int i = from; i < to; i++)
            s.Append(i == from ? "" : ",").Append($"{{\"id\":\"item_{i}\",\"chain\":{i / 12},\"level\":{i % 12},\"next\":\"item_{i + 1}\",\"price\":{i * 3},\"weight\":0.{i % 97 + 1},\"tags\":[\"a{i % 7}\",\"b{i % 5}\"],\"on\":true}}");
        return s.Append(']').ToString();
    }

    public static string Lua(string json) =>
        "return " + System.Text.RegularExpressions.Regex.Replace(json, "\"(\\w+)\":", "$1=").Replace('[', '{').Replace(']', '}');
}

static class Program
{
    // Nine small games take 15.8 million steps in the mean and 173 ms on a Moto G Play, and game.hero.heal(1) 1,563 steps and 20.6 µs.
    const double Least = 173e6 / 15816604,
        Most = 20600.0 / 1563;

    static string Moto(double steps)
    {
        double a = steps * Least / 1000,
            b = steps * Most / 1000;
        return b < 100 ? $"{a:0.0} to {b:0.0} µs" : b < 10000 ? $"{a / 1000:0.00} to {b / 1000:0.00} ms" : $"{a / 1000:0} to {b / 1000:0} ms";
    }

    static void Say(string what, double steps) => Console.WriteLine($"{what, -58} {steps, 12:0} steps  {Moto(steps)}");

    static void Main(string[] a)
    {
        string js = a[1];
        if (a[0] == "beginning")
            File.WriteAllBytes(a[1], new ScriptHost().Add(new Game()).Beginning());
        else if (a[0] == "calls")
            Calls(js);
        else if (a[0] == "window")
            Window(js);
        else if (a[0] == "scripts")
            Scripts(js, a[2], a[3], a.Skip(4).ToArray());
        else if (a[0] == "tables")
            Large(js, a[2]);
        else if (a[0] == "maps")
            Maps(a.Skip(1).ToArray());
    }

    static void Calls(string js)
    {
        var one = new One(js);
        one.Run(
            "var n = game.part(3), hero, rows = Array.from({ length: 100 }, (_, i) => ({ text: 'line ' + i, count: i, on: true })), texts = rows.map(r => r.text), f = new Float32Array(200), bytes = new Uint8Array(f.buffer), list = [...f];"
                + "globalThis.row = i => ({ text: 'line ' + i, count: i, on: true }); globalThis.tick = dt => {}; globalThis.drag = (x, y) => {};"
                + "const functions = new Map([[7, () => {}]]); globalThis.fire = (number, ...a) => functions.get(number)?.(...a)"
        );
        foreach (
            (string what, string body, int count) in new[]
            {
                ("game.add(2, 3)", "game.add(2, 3)", 200),
                ("game.hero.heal(1): reads hero, calls heal, lets hero go", "game.hero.heal(1)", 200),
                ("hero.heal(1), with hero in a variable", "(hero ??= game.hero).heal(1)", 200),
                ("n.text = 'line 12'", "n.text = 'line 12'", 200),
                ("n.visible = true", "n.visible = true", 200),
                ("n.place(1.5, 2)", "n.place(1.5, 2)", 200),
                ("game.part(5).text = 'line 12'", "game.part(5).text = 'line 12'", 200),
                ("100 texts in one call", "game.setTexts(texts)", 20),
                ("100 records of three fields in one call", "game.fill(rows)", 5),
                ("200 numbers as a list", "game.moveList(list)", 20),
                ("200 numbers as the bytes of a Float32Array", "game.move(bytes)", 50),
                ("a list asks for 12 rows", "game.refresh(0, 12)", 5),
                ("one row of a table that C# keeps, as JSON", "JSON.parse(game.row(5))", 20),
            }
        )
        {
            one.Run("globalThis.go = () => { for (let i = 0; i < " + count + "; i++) { " + body + " } }");
            // The first rounds make code of the engine's own functions, which costs time and no steps, and small rows larger.
            for (int i = 0; i < 4; i++)
                one.Call("go");
            Say(what, one.Call("go") / (double)count);
        }
        foreach ((string f, object[] x) in new[] { ("tick", new object[] { 0.016 }), ("drag", new object[] { 100.5, 20.25 }), ("fire", new object[] { 7, 1 }), ("row", new object[] { 5 }) })
        {
            for (int i = 0; i < 4; i++)
                one.Call(f, x);
            Say("C# calls " + f + "(" + string.Join(", ", x) + ")", one.Call(f, x));
        }
        one.Run("(async () => { for (;;) await game.nextFrame() })(); 0");
        for (int i = 0; i < 8; i++)
        {
            TaskCompletionSource<bool> now = one.Game.Next;
            one.Game.Next = new TaskCompletionSource<bool>();
            now.SetResult(true);
            one.Scripts.Update();
        }
        Say("await game.nextFrame()", one.Store.MaxSteps - one.Store.Fuel);
    }

    // A window with 100 parts that opens twelve times: each part has a text, a picture, a place, is on, and hears a press.
    static void Window(string js)
    {
        string keeps = "const functions = new Map(); let last = 0; const on = f => { functions.set(++last, f); return last };";
        foreach (
            (string what, string start, string open) in new[]
            {
                (
                    "parts and functions kept",
                    keeps + "const all = Array.from({ length: 100 }, (_, i) => { const p = game.part(i); p.onPress(on(() => i)); return p });",
                    "all.forEach((p, i) => { p.text = 'line ' + i; p.picture = 'icon' + i % 7; p.place(i, 2); p.visible = true })"
                ),
                (
                    "parts fetched anew, functions forgotten",
                    keeps + "let mine = [];",
                    "for (const n of mine) functions.delete(n); mine = []; for (let i = 0; i < 100; i++) { const p = game.part(i); p.text = 'line ' + i; p.picture = 'icon' + i % 7; p.place(i, 2); p.visible = true; const n = on(() => i); mine.push(n); p.onPress(n) }"
                ),
                (
                    "parts fetched anew, no function forgotten",
                    keeps,
                    "for (let i = 0; i < 100; i++) { const p = game.part(i); p.text = 'line ' + i; p.picture = 'icon' + i % 7; p.place(i, 2); p.visible = true; p.onPress(on(() => i)) }"
                ),
                ("100 texts in one call", "", "game.setTexts(Array.from({ length: 100 }, (_, i) => 'line ' + i))"),
                ("100 records in one call", "", "game.fill(Array.from({ length: 100 }, (_, i) => ({ text: 'line ' + i, count: i, on: true })))"),
            }
        )
        {
            var one = new One(js);
            one.Run(start + "globalThis.open = () => { " + open + " }");
            long first = one.Call("open"),
                last = 0;
            for (int i = 1; i < 12; i++)
                last = one.Call("open");
            Say(what + ", first", first);
            Say(what + ", the twelfth time", last);
        }
    }

    // Many scripts as text, and the same in a file of tools/started.
    static void Scripts(string js, string luaFile, string started, string[] files)
    {
        var one = new One(js);
        long bytes = 0,
            steps = 0;
        var texts = files.Select(File.ReadAllText).ToArray();
        foreach (string text in texts)
        {
            bytes += Encoding.UTF8.GetByteCount(text);
            steps += one.Run(text);
        }
        Say($"{files.Length} scripts as text, {bytes / 1000} KB, {steps / (double)bytes:0} steps a byte", steps);
        var began = new One(started);
        // One in Lua that somebody could write, for none lies here, and the same in JavaScript.
        var luaText = new StringBuilder("M = {}\n");
        var jsText = new StringBuilder("globalThis.M = {};\n");
        for (int i = 0; i < 400; i++)
        {
            luaText.Append($"-- opens window {i}\nfunction M.open{i}(self, name, args)\n  local view = self.views[name]\n  if view == nil or view.state ~= STATE_CACHED then\n    self.count = (self.count or 0) + {i}\n    for k, v in pairs(args) do self.items[k] = v .. \" x\" .. {i} end\n  end\n  return view and view.level * 2 + 1 or 0\nend\n");
            jsText.Append($"// opens window {i}\nM.open{i} = function (name, args) {{\n  const view = this.views[name];\n  if (view == null || view.state !== STATE_CACHED) {{\n    this.count = (this.count ?? 0) + {i};\n    for (const k in args) this.items[k] = args[k] + ' x' + {i};\n  }}\n  return view ? view.level * 2 + 1 : 0;\n}};\n");
        }
        foreach ((string what, string file_, string text) in new[] { ("Lua", luaFile, luaText.ToString()), ("JavaScript", js, jsText.ToString()) })
        {
            long all = new One(file_).Run(text);
            Say($"  400 made functions in {what}, {text.Length / 1000} KB, {all / (double)text.Length:0} steps a byte", all);
        }
        // As a script does it that asks the game for a text and makes a function of it.
        steps = 0;
        foreach (string text in texts)
        {
            var maker = new One(js);
            maker.Game.Text = text;
            steps += maker.Run("new Function(game.table()); 1");
        }
        Say($"  the same by new Function(text), {steps / (double)bytes:0} steps a byte", steps);
        Say("Start with the file of tools/started", began.Store.MaxSteps - began.Store.Fuel);
        Console.WriteLine($"  its first script gives {began.Scripts.Run("typeof part0 + ' ' + typeof part" + (files.Length - 1))}, memory {began.Engine.Memory.Size / 1048576.0:0.0} MB, as text {one.Engine.Memory.Size / 1048576.0:0.0} MB");
        double read = 1e9,
            start = 1e9,
            text_ = 1e9,
            engine_ = 1e9;
        byte[] file = File.ReadAllBytes(started),
            plain = File.ReadAllBytes(js);
        for (int i = 0; i < 15; i++)
        {
            var watch = Stopwatch.StartNew();
            var module = new Module(file);
            read = Math.Min(read, watch.Elapsed.TotalMilliseconds);
            watch.Restart();
            var scripts = new ScriptHost().Add(new Game());
            scripts.Start(new Instance(module, scripts.AddTo(new Imports()), new Store(new Limits { Bytes = 1L << 30, Fuel = long.MaxValue / 8 })));
            start = Math.Min(start, watch.Elapsed.TotalMilliseconds);
            watch.Restart();
            var other = new Module(plain);
            engine_ = Math.Min(engine_, watch.Elapsed.TotalMilliseconds);
            watch.Restart();
            scripts = new ScriptHost().Add(new Game());
            var engine = new Instance(other, scripts.AddTo(new Imports()), new Store(new Limits { Bytes = 1L << 30, Fuel = long.MaxValue / 8 }));
            engine.Call("_initialize");
            scripts.Start(engine);
            foreach (string text in texts)
                scripts.Run(text);
            text_ = Math.Min(text_, watch.Elapsed.TotalMilliseconds);
        }
        Console.WriteLine($"  the best of 15, .NET: read the started file {read:0.0} ms, start it {start:0.0} ms; read the engine {engine_:0.0} ms, start it and read the scripts {text_:0} ms");
    }

    const string Circles = "const a = []; for (let i = 0; i < 40; i++) { const o = { x: i }; o.self = o; a.push(o) } return a.length";

    static void Large(string js, string luaFile)
    {
        foreach (int rows in new[] { 1000, 5000, 25000 })
        {
            string json = Tables.Json(0, rows);
            var one = new One(js);
            one.Game.Text = json;
            int before = (int)(one.Engine.Memory.Size / 1024);
            Say($"{rows} rows, {json.Length / 1000} KB: JSON.parse", one.Run("var table = JSON.parse(game.table()); 1"));
            Console.WriteLine($"  memory {before / 1024.0:0.0} -> {one.Engine.Memory.Size / 1048576.0:0.0} MB");
            one.Scripts.Collect();
            Say("  one Collect()", one.Store.MaxSteps - one.Store.Fuel);
            one.Run("globalThis.frame = () => { " + Circles + " }; globalThis.plain = i => { const a = []; for (let k = 0; k < 40; k++) a.push({ x: k, f: () => k, s: 'n' + k }); return a.length }");
            long Worst(string f, int every)
            {
                long worst = 0;
                for (int i = 0; i < 20000; i++)
                {
                    worst = Math.Max(worst, one.Call(f, i));
                    if (every > 0 && i % every == every - 1)
                        one.Scripts.Collect();
                }
                return worst;
            }
            Say("  worst of 20,000 frames that make 40 circles", Worst("frame", 0));
            one.Scripts.Collect();
            Say("  the same, with Collect() every 1,500 frames", Worst("frame", 1500));
            Say("  worst of 20,000 frames without circles", Worst("plain", 0));
            var lua = new One(luaFile);
            lua.Game.Text = Tables.Lua(json);
            Say("  Lua: load the same as a table", lua.Run("rows = load(game.table())() assert(#rows == " + rows + ")"));
            lua.Run("function frame() local a = {} for i = 1, 40 do local o = { x = i } o.self = o a[#a + 1] = o end return #a end");
            long most = 0;
            for (int i = 0; i < 20000; i++)
                most = Math.Max(most, lua.Call("frame"));
            Say("  Lua: worst of 20,000 frames that make 40 circles", most);
        }
    }

    // One look into a Map with so many keys, for each file of an engine.
    static void Maps(string[] files)
    {
        Console.WriteLine("steps for one look into a Map with 100, 1,000 and 10,000 keys, for each file");
        foreach ((string what, string key) in new[] { ("0, 1, 2", "i"), ("from a million", "1e6 + i"), ("times, a second apart", "1767200000000 + i * 1000"), ("halves", "i + 0.5"), ("BigInt", "BigInt(i)"), ("texts", "'k' + i"), ("objects", "({ i })") })
            Console.WriteLine($"{what, -24}" + string.Join(" | ", files.Select(file => string.Join(" ", new[] { 100, 1000, 10000 }.Select(n =>
            {
                var one = new One(file);
                one.Run($"var keys = Array.from({{ length: {n} }}, (_, i) => {key}), m = new Map(keys.map(k => [k, 1])); globalThis.none = () => {{ for (const k of keys) keys[0] }}; globalThis.look = () => {{ for (const k of keys) m.get(k) }}");
                return $"{(one.Call("look") - one.Call("none")) / n, 7}";
            })))));
    }
}
