// Deep ENGINE.wasm KB: endless recursions of many kinds, each three times, on a thread with so much stack. What should come is an error of the script, or "call stack exhausted".
using System;
using System.IO;
using System.Threading;
using PocketWasm;

[Guest("game")]
public sealed partial class Game
{
    public ScriptHost H;
    public int Depth;

    public double Add(double a, double b)
    {
        return a + b;
    }

    public double Again(double n)
    {
        Depth++;
        return Convert.ToDouble(H.Call("back", n + 1));
    }
}

static class P
{
    static void Main(string[] a)
    {
        int kb = int.Parse(a[1]);
        bool lua = Path.GetFileName(a[0]).StartsWith("lua");
        string[] js =
        {
            "function f(n) { deep = n; return f(n + 1) + 1 } f(0)",
            "function g(n) { deep = n; return [1].map(() => g(n + 1))[0] } g(0)",
            "function s(n) { deep = n; return [2, 1].sort((x, y) => s(n + 1)) } s(0)",
            "function r(n) { deep = n; return 'abc'.replace(/b/g, () => r(n + 1)) } r(0)",
            "let o = {}; o.toJSON = function () { deep++; return JSON.stringify([o]) }; JSON.stringify(o)",
            "let q = []; for (let i = 0; i < 100000; i++) q = [q]; deep = 1; JSON.stringify(q)",
            "deep = 2; JSON.parse('['.repeat(100000))",
            "deep = 3; /(a|b)*c/.test('ab'.repeat(200000))",
            "deep = 4; eval('('.repeat(50000))",
            "globalThis.back = n => { deep = n; return game.again(n) }; back(0)",
            "class A { get x() { deep++; return this.x } } new A().x",
            "deep = 5; let p = new Proxy({}, { get(t, k, r) { deep++; return r[k] } }); p.z",
        };
        string[] l =
        {
            "function f(n) deep = n return f(n + 1) + 1 end f(0)",
            "function g(n) deep = n return (string.gsub('a', 'a', function() return g(n + 1) end)) end g(0)",
            "function s(n) deep = n local t = {2, 1, 3} table.sort(t, function(x, y) s(n + 1) return x < y end) end s(0)",
            "local t = setmetatable({}, { __index = function(t, k) deep = deep + 1 return t[k .. 'a'] end }) return t.x",
            "function c(n) deep = n return coroutine.wrap(function() return c(n + 1) end)() end c(0)",
            "deep = 1 return load(string.rep('(', 50000))",
            "deep = 2 return string.find(string.rep('a', 300000), string.rep('a?', 5000))",
            "function back(n) deep = n return game.again(n) end back(0)",
            "function p(n) deep = n return pcall(p, n + 1) end p(0)",
            "function e(n) deep = n return xpcall(error, function() return e(n + 1) end) end e(0)",
        };
        foreach (string code in lua ? l : js)
        {
            string end = "";
            var t = new Thread(
                () =>
                {
                    var module = new Module(File.ReadAllBytes(a[0]));
                    var game = new Game();
                    var h = game.H = new ScriptHost().Give(game);
                    var i = new Instance(
                        module,
                        new Wasi().AddTo(h.AddTo(new Imports()), module),
                        new Store(new Limits { Fuel = 400000000 })
                    );
                    if (i.Export("_initialize") != null)
                        i.Call("_initialize");
                    h.First(i);
                    h.Run(lua ? "deep = 0" : "globalThis.deep = 0");
                    h.Remember();
                    for (int k = 0; k < 3; k++)
                        try
                        {
                            h.Run(code);
                            end += "ends";
                        }
                        catch (Exception e)
                        {
                            end += e.GetType().Name + " " + e.Message.Split('\n')[0];
                            if (e.InnerException != null)
                                end +=
                                    " <- "
                                    + e.InnerException.GetType().Name
                                    + " "
                                    + e.InnerException.Message.Split('\n')[0];
                            end += "; ";
                        }
                },
                kb * 1024
            );
            t.Start();
            t.Join();
            Console.WriteLine(
                code.Substring(0, Math.Min(50, code.Length)) + " | " + end.Substring(0, Math.Min(end.Length, 230))
            );
        }
    }
}
