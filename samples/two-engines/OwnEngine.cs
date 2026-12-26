// The list of the game for the JavaScript engine in C#: scripts run at once, without a module.
using System;
using JsEngine;
using WasmCore.Samples;

sealed class OwnEngine : IScripts
{
    readonly Engine engine = new Engine(new EngineOptions { TimeLimitMs = 300 });

    public void Give(string name, Func<object[], object> function)
    {
        engine.Global.Set(name, engine.NewFunction(name, arguments =>
            {
                var a = new object[arguments.Count];
                for (int i = 0; i < a.Length; i++)
                    a[i] = Plain(arguments[i]);
                object r = function(a);
                return r is double x ? x
                    : r is string s ? s
                    : r is bool b ? b
                    : JsValue.Null;
            }));
    }

    public object Run(string code)
    {
        try
        {
            return Plain(engine.Run(code));
        }
        catch (JsException e)
        {
            throw new ScriptError(e.IsLimit ? "too much time" : e.ErrorText);
        }
    }

    static object Plain(JsValue v)
    {
        switch (v.Type)
        {
            case JsType.Number:
                return v.AsNumber();
            case JsType.String:
                return v.AsString();
            case JsType.Boolean:
                return v.AsBoolean();
            default:
                return null;
        }
    }
}
