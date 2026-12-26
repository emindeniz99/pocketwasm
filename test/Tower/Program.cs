// tower QUICKJS.wasm FENGARI.js LISP.lua: languages on top of each other, and each calls the same function of C#: JavaScript in QuickJS, Lua written in JavaScript, a Lisp written in Lua. No floor knows more than the one below it.
using System;
using System.Collections.Generic;
using System.IO;
using WasmCore;
using WasmCore.Samples;

static class Tower
{
    static double gold = 100;
    static readonly List<string> said = new List<string>();
    static int wrong;

    static void Want(string floor, QuickJs js, string code, string text, double left)
    {
        said.Clear();
        js.Run(code);
        string got = string.Join(" / ", said);
        if (got == text && gold == left)
            return;
        wrong++;
        Console.WriteLine("WRONG " + floor + ": " + got + ", gold " + gold + "; wanted " + text + ", gold " + left);
    }

    static string Quoted(string text)
    {
        return System.Text.Json.JsonSerializer.Serialize(text);
    }

    static int Main(string[] a)
    {
        var js = new QuickJs();
        js.Give("log", x =>
        {
            said.Add((string)x[0]);
            return null;
        });
        js.Give("pay", x =>
        {
            var price = (double)x[0];
            if (!(price >= 0 && price <= gold))
                throw new InvalidOperationException("not enough gold: " + gold);
            return gold -= price;
        });
        var module = new Module(File.ReadAllBytes(a[0]));
        Imports imports = new Wasi().AddTo(js.AddTo(new Imports { MissingFunctionsTrap = true }), module);
        var instance = new Instance(module, imports);
        instance.Call("_initialize");
        js.First(instance);
        Want("JavaScript", js, "log('left ' + pay(1))", "left 99", 99);

        // Fengari looks for the names of a browser.
        js.Run("var window = globalThis, self = globalThis, module = { exports: {} }, exports = module.exports;");
        js.Run(File.ReadAllText(a[1]));
        js.Run("var lua = text => module.exports.load(text)();");
        Want(
            "Lua in JavaScript",
            js,
            "lua(`local js = require 'js'; js.global:log('left ' .. js.global:pay(2))`)",
            "left 97.0",
            97
        );

        js.Run("lua(" + Quoted(File.ReadAllText(a[2])) + ")");
        Want("Lisp in Lua", js, "lua(`lisp('(log (join \"left \" (pay (+ 1 2))))')`)", "left 94.0", 94);
        Want(
            "an error of C# in Lisp, caught in Lua",
            js,
            "lua(`local good, e = pcall(lisp, '(pay 1000)'); require('js').global:log(tostring(good) .. ' ' .. tostring(e))`)",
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
        Want("the engine goes on after it", js, "log('left ' + pay(4))", "left 90", 90);
        Console.WriteLine("6 floors and errors, " + wrong + " wrong");
        return wrong == 0 ? 0 : 1;
    }
}
