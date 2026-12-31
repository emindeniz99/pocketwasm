#if OWN_ENGINE
// The same script as text on the JavaScript engine in C#, with the same functions of the game.
using System;
using System.Collections.Generic;
using System.Text.Json.Nodes;
using JsEngine;
using PocketWasm;
using PocketWasm.Scripts;

sealed class EngineScript : Script
{
    readonly Engine engine;
    readonly JsValue main;

    public EngineScript(JsonNode modules, string prelude, Dictionary<string, Func<object[], object>> game)
        : base(game)
    {
        engine = new Engine(
            new EngineOptions
            {
                TimeLimitMs = 10000,
                TimeZoneMinutes = -300,
                Libraries = { JsLibrary.TypedArrays, JsLibrary.BigIntegers },
                ModuleLoader = (name, from) => modules[name] == null ? null : new JsSource(name, (string)modules[name]),
                UnhandledError = e => Host("$fail", new object[] { "Error", e.Message }),
            }
        );
        engine.Global.Set("$now", engine.NewFunction("$now", c => Now()));
        engine.Global.Set("$host", engine.NewFunction("$host", c =>
            {
                var a = new object[c.Count - 1];
                for (int i = 0; i < a.Length; i++)
                    a[i] = Take(c[i + 1]);
                return Give(Host(c[0].AsString(), a));
            }));
        engine.Run(prelude);
        main = Guard(() => engine.Import("game:main"));
    }

    public override bool Has(string name)
    {
        return main.Get(name).Type != JsType.Undefined;
    }

    // This engine has nothing to make ahead.
    public override bool WarmUp(double milliseconds = double.MaxValue)
    {
        return true;
    }

    protected override object Run(string name, object[] arguments)
    {
        var a = new JsValue[arguments.Length];
        for (int i = 0; i < a.Length; i++)
            a[i] = Give(arguments[i]);
        object r = Take(Guard(() => main.Get(name).Call(a)));
        Guard(() =>
        {
            engine.Tick(0);
            return default;
        });
        return r;
    }

    static JsValue Guard(Func<JsValue> f)
    {
        try
        {
            return f();
        }
        catch (JsException e)
        {
            throw new WasmTrap(e.IsLimit ? TrapKind.Limit : TrapKind.Trap, e.Message, e);
        }
    }

    static object Take(JsValue v)
    {
        switch (v.Type)
        {
            case JsType.Number:
                return v.AsNumber();
            case JsType.String:
                return v.AsString();
            case JsType.Boolean:
                return v.AsBoolean();
            case JsType.Null:
                return null;
            case JsType.Undefined:
                return Undefined;
            default:
                return v.AsBytes().ToArray();
        }
    }

    JsValue Give(object v)
    {
        if (v == null)
            return JsValue.Null;
        if (v == Undefined)
            return default;
        return v is string s ? s
            : v is bool b ? b
            : v is byte[] bytes ? engine.NewBytes(bytes)
            : Number(v);
    }
}
#endif
