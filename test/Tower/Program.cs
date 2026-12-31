// tower QUICKJS.wasm FENGARI.js LISP.lua: languages on top of each other, and each calls the same function of C#: JavaScript in QuickJS, Lua written in JavaScript, a Lisp written in Lua. No floor knows more than the one below it.
using System;
using System.Collections.Generic;
using System.IO;
using PocketWasm;

[Guest("game")]
public sealed partial class Game
{
    [GuestHidden]
    public readonly List<string> Said = new List<string>();

    public double Gold { get; private set; } = 100;

    public void Log(string text)
    {
        Said.Add(text);
    }

    public double Pay(double price)
    {
        if (!(price >= 0 && price <= Gold))
            throw new InvalidOperationException("not enough gold: " + Gold);
        return Gold -= price;
    }
}

static class Tower
{
    static readonly Game game = new Game();
    static int wrong;

    static void Want(string floor, ScriptHost js, string code, string text, double left)
    {
        game.Said.Clear();
        js.Run(code);
        string got = string.Join(" / ", game.Said);
        if (got == text && game.Gold == left)
            return;
        wrong++;
        Console.WriteLine(
            "WRONG " + floor + ": " + got + ", gold " + game.Gold + "; wanted " + text + ", gold " + left
        );
    }

    static string Quoted(string text)
    {
        return System.Text.Json.JsonSerializer.Serialize(text);
    }

    static int Main(string[] a)
    {
        ScriptHost js = new ScriptHost().Add(game);
        var module = new Module(File.ReadAllBytes(a[0]));
        Imports imports = new Wasi().AddTo(js.AddTo(new Imports()), module);
        var instance = new Instance(module, imports);
        instance.Call("_initialize");
        js.Start(instance);
        Want("JavaScript", js, "game.log('left ' + game.pay(1))", "left 99", 99);

        // Fengari looks for the names of a browser.
        js.Run("var window = globalThis, self = globalThis, module = { exports: {} }, exports = module.exports;");
        js.Run(File.ReadAllText(a[1]));
        js.Run("var lua = text => module.exports.load(text)();");
        Want(
            "Lua in JavaScript",
            js,
            "lua(`local js = require 'js'; js.global.game:log('left ' .. js.global.game:pay(2))`)",
            "left 97.0",
            97
        );

        js.Run("lua(" + Quoted(File.ReadAllText(a[2])) + ")");
        Want("Lisp in Lua", js, "lua(`lisp('(log (join \"left \" (pay (+ 1 2))))')`)", "left 94.0", 94);
        Want(
            "an error of C# in Lisp, caught in Lua",
            js,
            "lua(`local good, e = pcall(lisp, '(pay 1000)'); require('js').global.game:log(tostring(good) .. ' ' .. tostring(e))`)",
            "false Error: not enough gold: 94",
            94
        );
        string late = null;
        try
        {
            js.Run("lua(`lisp('(pay 1000)')`)");
        }
        catch (ScriptError e)
        {
            late = e.Message;
        }
        if (late == null || !late.Contains("not enough gold: 94"))
        {
            wrong++;
            Console.WriteLine("WRONG an error that nobody catches on the way: " + (late ?? "none"));
        }
        Want("the engine goes on after it", js, "game.log('left ' + game.pay(4))", "left 90", 90);
        Console.WriteLine("6 floors and errors, " + wrong + " wrong");
        return wrong == 0 ? 0 : 1;
    }
}
