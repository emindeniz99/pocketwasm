// The same game for the JavaScript engine in C#: scripts run at once, without a module.
using System;
using JsEngine;

sealed class OwnEngine
{
    readonly Engine engine = new Engine(new EngineOptions { TimeLimitMs = 300 });

    public OwnEngine(Game game)
    {
        JsValue all = engine.NewObject();
        engine.Global.Set("game", all);
        Give(all, "log", a =>
        {
            game.Log(a.AsString());
            return null;
        });
        Give(all, "pay", a => game.Pay(a.AsNumber()));
        Give(all, "random", a => game.Random(a.AsNumber()));
        // Gold can only be read.
        Give(all, "read", a => game.Gold);
        engine.Run("Object.defineProperty(game, 'gold', { get: game.read }); delete game.read");
    }

    void Give(JsValue to, string name, Func<JsValue, double?> function)
    {
        to.Set(name, engine.NewFunction(name, a => function(a[0]) is double r ? r : JsValue.Null));
    }

    public object Run(string code)
    {
        try
        {
            JsValue r = engine.Run(code);
            return r.Type == JsType.Number ? r.AsNumber()
                : r.Type == JsType.String ? r.AsString()
                : (object)null;
        }
        catch (JsException e)
        {
            throw new PocketWasm.ScriptError(e.IsLimit ? "the script was stopped" : e.ErrorText);
        }
    }
}
