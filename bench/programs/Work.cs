// What this report runs: small C programs, scripts in QuickJS and in Lua, and the five events of tools/scripts, each as steps with a name. FOLDER is what modules.sh made. C# 9, so that it also runs as an IL2CPP program and in unity/Trial.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using PocketWasm;
using PocketWasm.Scripts;

public sealed class Step
{
    public string Group,
        Name;

    // Makes what the step needs, which does not count, and gives what is measured.
    public Func<Func<string>> Ready;
}

public static class Work
{
    public static Func<string, byte[]> File_;
    public static readonly string[] Events = { "offer", "daily", "wheel", "questions", "hunt" };
    // The places that hunt asks for: a wrong one, again, the right one, and those of the next days.
    static readonly int[] hunt = { 2, 0, 0, 0, 1, 0, 2, 0 };
    static readonly string[] games = { "entities", "vectors", "particles", "path", "events", "inventory", "results", "behaviour", "parse" };

    // How a module is read. Whoever measures it puts its own here.
    public static Func<string, Module> Read = name => new Module(File_(name + ".wasm"));

    static string Text(string name)
    {
        return Encoding.UTF8.GetString(File_(name));
    }

    // ---- QuickJS

    public const string Small =
        "class Item { constructor(n, p) { this.n = n; this.p = p; } toString() { return `${this.n} for ${this.p}`; } } const all = ['sword', 'shield', 'potion'].map((n, i) => new Item(n, 10 * i)); JSON.stringify({ all: all.map(String), sum: all.reduce((s, x) => s + x.p, 0), m: /sh(.*)d/.exec('a shield')[1] }).length";
    const string js =
        "function fib(n){return n<2?n:fib(n-1)+fib(n-2)} function obj(n){let a=[];for(let i=0;i<n;i++)a.push({x:i,y:i*2});let s=0;for(const o of a)s+=o.x+o.y;return s} 0";

    public static Instance QuickJs()
    {
        var q = new Instance(Read("quickjs-alone"), new Imports { MissingFunctionsTrap = true });
        q.Call("_initialize");
        q.Call("qjs_init");
        return q;
    }

    public static string Eval(Instance q, string s)
    {
        byte[] u = Encoding.UTF8.GetBytes(s + "\0");
        long m = q.Call("wasm_malloc", u.Length);
        q.Memory.Write((int)m, u);
        return Bits.Double(q.Call("qjs_get_float64", q.Call("qjs_eval", m, u.Length - 1, m + u.Length - 1, 0))).ToString("R");
    }

    static string Games()
    {
        string s = Text("games.js").TrimEnd().TrimEnd(';');
        return "var G=(" + s.Substring(s.IndexOf("(function", StringComparison.Ordinal)) + ");0";
    }

    // ---- Lua

    sealed class LongJump : Exception { }

    public const string LuaSmall =
        "local t = {} for i = 1, 100 do t[i] = { n = 'x' .. i, p = i * 3 } end table.sort(t, function(a, b) return a.p > b.p end) return #t .. string.format('%5.2f', t[1].p) .. (string.match('a shield', 'sh(.*)d'))";
    const string luaFib = "local function fib(n) if n < 2 then return n end return fib(n - 1) + fib(n - 2) end return fib(20)";
    const string luaTable =
        "local a = {} for i = 1, 20000 do a[#a + 1] = { x = i, y = i * 2 } end local s = 0 for _, o in ipairs(a) do s = s + o.x + o.y end return s";
    const string luaText =
        "local t = {} for i = 1, 2000 do t[#t + 1] = 'item' .. i .. ';' end local s, n = table.concat(t), 0 for w in s:gmatch('%w+') do n = n + #w end return n";

    public static Instance Lua(out long state)
    {
        Module module = Read("lua");
        Instance lua = null;
        var imports = new Imports { MissingFunctionsTrap = true };
        imports.Add("env", "_emscripten_throw_longjmp", null, c => throw new LongJump());
        imports.Add("env", "invoke_vii", null, c =>
        {
            long stack = lua.Call("stackSave");
            try
            {
                ((Table)lua.Export("__indirect_function_table"))[c.Int(0)].Call(c.Int(1), c.Int(2));
            }
            catch (LongJump)
            {
                lua.Call("stackRestore", stack);
                lua.Call("setThrew", 1, 0);
            }
            return 0;
        });
        new Wasi().AddTo(imports, module);
        foreach (string name in module.ImportNames)
            if (name == "emscripten_date_now")
                imports.Add("env", name, null, c => Bits.Of(0.0));
        lua = new Instance(module, imports);
        lua.Call("__wasm_call_ctors");
        state = lua.Call("luaL_newstate");
        lua.Call("luaL_openlibs", state);
        return lua;
    }

    public static string Do(Instance lua, long state, string script)
    {
        byte[] b = Encoding.UTF8.GetBytes(script + "\0");
        int at = (int)lua.Call("malloc", b.Length);
        lua.Memory.Write(at, b);
        if (lua.Call("luaL_loadstring", state, at) != 0 || lua.Call("lua_pcallk", state, 0, 1, 0, 0, 0) != 0)
            throw new Exception("the script failed");
        long text = lua.Call("lua_tolstring", state, -1, 0);
        var r = new StringBuilder();
        for (byte[] one = new byte[1]; ; text++)
        {
            one[0] = lua.Memory.Read((int)text, 1)[0];
            if (one[0] == 0)
                break;
            r.Append((char)one[0]);
        }
        lua.Call("lua_settop", state, 0);
        return r.ToString();
    }

    // ---- an event of tools/scripts, in a game that answers at once: windows with their first button, and hunt as a player would

    public static string Event(string name)
    {
        return Event(Read(name), name);
    }

    public static string Event(Module module, string name)
    {
        var waits = new Queue<object[]>();
        var said = new StringBuilder();
        string kept = null;
        int coins = 1000,
            windows = 0;
        Func<object[], object> none = a => null;
        var game = new Dictionary<string, Func<object[], object>>();
        foreach (string f in new[] { "showOffer", "hideOffer", "showBadge", "hideBadge", "playSound", "playEffect", "giveItems" })
            game[f] = none;
        game["playerName"] = a => "Ann";
        game["level"] = a => 12.0;
        game["coins"] = a => (double)coins;
        game["has"] = a => true;
        game["facts"] = a => "{\"language\":\"en\",\"country\":\"\",\"platform\":\"android\",\"app\":\"1.0.0\",\"days\":40}";
        game["bought"] = a => "[]";
        game["nameOf"] = a => "50 gems, 1 skin";
        game["saved"] = a => kept;
        game["save"] = a => kept = (string)a[0];
        game["pay"] = a =>
        {
            coins -= (int)(double)a[0];
            return null;
        };
        game["giveReward"] = a =>
        {
            said.Append(a[0]).Append(' ');
            return true;
        };
        game["giveDrawn"] = a => 2.0;
        game["loadPicture"] = a =>
        {
            waits.Enqueue(new[] { a[a.Length - 1], true });
            return null;
        };
        game["request"] = a =>
        {
            waits.Enqueue(new[] { a[a.Length - 1], "{\"status\":0,\"text\":\"\"}" });
            return null;
        };
        game["showWindow"] = a =>
        {
            waits.Enqueue(new[] { a[a.Length - 1], (object)(double)(name == "hunt" ? hunt[windows % hunt.Length] : 0) });
            windows++;
            return null;
        };
        double now = 1798286400000;
        var script = new JzScript(module, game);
        script.Clock = () => now + script.Time;
        script.Call("start", Text(name + ".json"));
        for (int day = 0; day < 3; day++)
        {
            if (script.Has("touched"))
                script.Call("touched");
            for (int i = 0; i < 40 && waits.Count > 0; i++)
            {
                object[] one = waits.Dequeue();
                script.Answer(one[0], one[1]);
            }
            for (int hour = 0; hour < 24; hour++)
                script.Advance(3600000);
        }
        return said + "" + coins + " " + windows + " " + kept;
    }

    // ---- all of it

    // Without rounds: each number is one call, as small as speed.sh has it.
    public static List<Step> All()
    {
        var all = new List<Step>();
        Action<string, string, Func<Func<string>>> add = (group, name, ready) => all.Add(new Step { Group = group, Name = name, Ready = ready });
        foreach (string one in new[] { "loop 3000000", "fib 24", "sieve 3", "planets 3000", "matrix 2", "checksum 1", "sort 5000", "particles 50" })
        {
            string[] p = one.Split(' ');
            add("C", p[0], () =>
            {
                var i = new Instance(Read("plain"), new Imports { MissingFunctionsTrap = true });
                return () => i.Function(p[0]).Call(int.Parse(p[1])).ToString();
            });
        }
        add("QuickJS", "start", () => () => QuickJs() == null ? "" : "ready");
        Action<string, string, string> script = (name, before, s) => add("QuickJS", name, () =>
        {
            Instance q = QuickJs();
            if (before != null)
                Eval(q, before == "" ? Games() : before);
            return () => Eval(q, s);
        });
        script("small script", null, Small);
        script("fib", js, "fib(20)");
        script("objects", js, "obj(20000)");
        foreach (string n in games)
            script(n, "", "Number(G.game_" + n + "(Math.ceil(G.game_" + n + ".steps/20)))");
        add("Lua", "start", () => () =>
        {
            Lua(out long s);
            return "ready";
        });
        foreach (var (name, text) in new[] { ("small script", LuaSmall), ("fib", luaFib), ("objects", luaTable), ("texts", luaText) })
            add("Lua", name, () =>
            {
                Instance l = Lua(out long s);
                return () => Do(l, s, text);
            });
        foreach (string n in Events)
            add("Event", n, () => () => Event(n));
        return all;
    }
}
