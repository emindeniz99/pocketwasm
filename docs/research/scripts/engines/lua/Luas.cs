// luas NAME games.lua: the nine games in Lua, as Engines.cs times them, and what a call costs between C# and Lua.
// NAME begins with "native": Lua in C from liblua.so, through the calls that the code of xLua makes for a static function with numbers and texts. Else MoonSharp.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
#if MOONSHARP
using MoonSharp.Interpreter;
#endif

sealed class MonoPInvokeCallbackAttribute : Attribute
{
    public MonoPInvokeCallbackAttribute(Type t) { }
}

#if MOONSHARP
[MoonSharpUserData]
sealed class Border
{
    public double hp = 5;

    public double add(double a, double b)
    {
        return a + b;
    }

    public string say(string x)
    {
        return x;
    }
}
#endif

static class Luas
{
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    delegate int Called(IntPtr l);

    [DllImport("lua")]
    static extern IntPtr lua_begin();

    [DllImport("lua")]
    static extern void lua_give(IntPtr l, string name, Called f);

    [DllImport("lua")]
    static extern IntPtr lua_run(IntPtr l, byte[] code, int length);

    [DllImport("lua")]
    static extern void lua_find(IntPtr l, string name);

    [DllImport("lua")]
    static extern int lua_go(IntPtr l, int arguments, int results);

    [DllImport("lua")]
    static extern int lua_whole(IntPtr l, int i);

    [DllImport("lua")]
    static extern void lua_put(IntPtr l, int x);

    [DllImport("lua")]
    static extern IntPtr lua_text(IntPtr l, int i, out int length);

    [DllImport("lua")]
    static extern void lua_put_text(IntPtr l, byte[] s, int length);

    [DllImport("lua")]
    static extern void lua_drop(IntPtr l, int count);

    [DllImport("lua")]
    static extern int lua_held(IntPtr l);

    static readonly Stopwatch watch = new Stopwatch();
    static readonly List<string> order = new List<string>();
    static readonly Dictionary<string, double> best = new Dictionary<string, double>();
    static double first = -1;

    static void Say(string line)
    {
        double now = watch.Elapsed.TotalMilliseconds;
        if (first < 0)
            first = now;
        if (line != "go")
        {
            if (!best.TryGetValue(line, out double old))
                order.Add(line);
            best[line] = old == 0 ? now : Math.Min(old, now);
        }
        watch.Restart();
    }

    static string Text(IntPtr l, int i)
    {
        IntPtr at = lua_text(l, i, out int length);
        if (at == IntPtr.Zero)
            return null;
        var bytes = new byte[length];
        Marshal.Copy(at, bytes, 0, length);
        return Encoding.UTF8.GetString(bytes);
    }

    [MonoPInvokeCallback(typeof(Called))]
    static int Print(IntPtr l)
    {
        Say(Text(l, 1));
        return 0;
    }

    [MonoPInvokeCallback(typeof(Called))]
    static int Add(IntPtr l)
    {
        lua_put(l, lua_whole(l, 1) + lua_whole(l, 2));
        return 1;
    }

    [MonoPInvokeCallback(typeof(Called))]
    static int Echo(IntPtr l)
    {
        byte[] s = Encoding.UTF8.GetBytes(Text(l, 1));
        lua_put_text(l, s, s.Length);
        return 1;
    }

    static readonly Called print = Print,
        add = Add,
        echo = Echo;

    const string Calls =
        "function empty(n) for i = 1, n do end end function number(n) local add = add for i = 1, n do add(i, 2) end end "
        + "function text(n) local say, line = say, 'hello world' for i = 1, n do say(line) end end function called(x) return x end";

    static void Measure(string name, Action<int> f)
    {
        const int count = 500;
        double least = double.MaxValue;
        for (int i = 0; i < 60; i++)
        {
            var w = Stopwatch.StartNew();
            f(count);
            least = Math.Min(least, w.Elapsed.TotalMilliseconds);
        }
        string bytes = "";
#if !ENABLE_IL2CPP
        long before = GC.GetAllocatedBytesForCurrentThread();
        f(count);
        bytes = ", " + (GC.GetAllocatedBytesForCurrentThread() - before) / count + " bytes";
#endif
        Console.WriteLine("  " + name + " " + (least * 1e6 / count).ToString("0") + " ns" + bytes);
    }

    static void End(string name, string more)
    {
        double sum = 0;
        var all = new StringBuilder();
        foreach (string one in order)
        {
            sum += Math.Log(best[one]);
            all.Append(one.Split(' ')[0]).Append(' ').Append(best[one].ToString("0.0")).Append("  ");
        }
        Console.WriteLine(name + ": to the first line " + first.ToString("0.0") + " ms, " + more + "\n  " + all + " mean " + Math.Exp(sum / Math.Max(1, order.Count)).ToString("0.0"));
        Console.WriteLine("  " + string.Join(";", order));
    }

    static int Main(string[] a)
    {
        System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.InvariantCulture;
        byte[] games = File.ReadAllBytes(a[1]);
        if (a[0].StartsWith("native"))
        {
            watch.Start();
            IntPtr l = lua_begin();
            lua_give(l, "print", print);
            double started = watch.Elapsed.TotalMilliseconds;
            // What an iPhone allows: LuaJIT without the machine code that it makes.
            if (a[0].IndexOf("nojit") >= 0)
                Run(l, "jit.off() jit.flush()");
            IntPtr bad = lua_run(l, games, games.Length);
            if (bad != IntPtr.Zero)
                Console.WriteLine(Marshal.PtrToStringAnsi(bad));
            End(a[0], "started after " + started.ToString("0.00") + ", Lua holds " + lua_held(l) + " KB");
            l = lua_begin();
            lua_give(l, "add", add);
            lua_give(l, "say", echo);
            Run(l, Calls);
            foreach (string name in new[] { "empty", "number", "text" })
                Measure(name, n =>
                {
                    lua_find(l, name);
                    lua_put(l, n);
                    lua_go(l, 1, 0);
                });
            Measure("called", n =>
            {
                for (int i = 0; i < n; i++)
                {
                    lua_find(l, "called");
                    lua_put(l, i);
                    lua_go(l, 1, 1);
                    lua_whole(l, -1);
                    lua_drop(l, 1);
                }
            });
            return 0;
        }
#if MOONSHARP
        watch.Start();
        var script = new Script(CoreModules.Preset_SoftSandbox);
        script.Options.DebugPrint = Say;
        double ready = watch.Elapsed.TotalMilliseconds;
#if !ENABLE_IL2CPP
        long garbage = GC.GetAllocatedBytesForCurrentThread();
#endif
        script.DoString(Encoding.UTF8.GetString(games));
        string made = "";
#if !ENABLE_IL2CPP
        made = ", " + (GC.GetAllocatedBytesForCurrentThread() - garbage) / 1048576 + " MB of garbage in the games, three times each";
#endif
        End(a[0], "started after " + ready.ToString("0.0") + made);
        script = new Script(CoreModules.Preset_SoftSandbox);
        // The quick way of MoonSharp, by hand for each function.
#if FORK
        script.Globals["add"] = DynValue.NewCallback((c, x) => x.TryGetDouble(0, out double p) && x.TryGetDouble(1, out double q) ? c.Return(p + q) : throw new ScriptRuntimeException("two numbers"));
        script.Globals["say"] = DynValue.NewCallback((c, x) => c.Return(x[0].String));
#else
        script.Globals["add"] = DynValue.NewCallback((c, x) => DynValue.NewNumber(x[0].Number + x[1].Number));
        script.Globals["say"] = DynValue.NewCallback((c, x) => DynValue.NewString(x[0].String));
#endif
        script.DoString(Calls);
        foreach (string name in new[] { "empty", "number", "text" })
        {
            DynValue f = script.Globals.Get(name);
            Measure(name, n => script.Call(f, DynValue.NewNumber(n)));
        }
        DynValue called = script.Globals.Get("called");
        Measure("called", n =>
        {
            for (int i = 0; i < n; i++)
                script.Call(called, DynValue.NewNumber(i));
        });
#if FORK
        // What its page docs/frame-garbage.md calls the fastest.
        var quick = called.Function.ToDelegate<Func<double, double>>();
        Measure("called.delegate", n =>
        {
            for (int i = 0; i < n; i++)
                quick(i);
        });
#endif
        // The easy way: an object of a class. The fork has a generator for that.
#if FORK
        MoonSharp.Generated.GeneratedUserData.RegisterAll();
#else
        UserData.RegisterType<Border>();
#endif
        script.Globals["b"] = UserData.Create(new Border());
        script.DoString("function number(n) local b = b for i = 1, n do b.add(i, 2) end end function text(n) local b, line = b, 'hello world' for i = 1, n do b.say(line) end end function property(n) local b, s = b for i = 1, n do s = b.hp end end");
        foreach (string name in new[] { "number", "text", "property" })
        {
            DynValue f = script.Globals.Get(name);
            Measure("object." + name, n => script.Call(f, DynValue.NewNumber(n)));
        }
#endif
        return 0;
    }

    static void Run(IntPtr l, string code)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(code);
        IntPtr bad = lua_run(l, bytes, bytes.Length);
        if (bad != IntPtr.Zero)
            Console.WriteLine(Marshal.PtrToStringAnsi(bad));
    }
}
