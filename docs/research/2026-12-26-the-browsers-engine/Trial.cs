// trial HOW MODULES ...: the core with the browser's engine below it, against the interpreter. HOW: compare, one of the programs of Main, or a file of official tests.
using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using WasmCore;

static class Trial
{
    static string folder;

    static Module Read(string name, bool far)
    {
        var m = new Module(File.ReadAllBytes(Path.Combine(folder, name)));
        if (far && !Browser.Use(m, out string why))
            throw new Exception(name + ": " + why);
        return m;
    }

    static string End(Func<object> f)
    {
        try
        {
            return Convert.ToString(f());
        }
        catch (WasmTrap e)
        {
            return e.Kind + ": " + e.Message;
        }
        catch (Exception e)
        {
            return e.GetType().Name + ": " + e.Message;
        }
    }

    // What a game does, once below the browser and once below the interpreter: the same lines have to come.
    static void Same(string what, Func<bool, object> f)
    {
        string near = End(() => f(false)),
            far = End(() => f(true));
        Console.WriteLine((near == far ? "same       " : "DIFFERENT  ") + what + ": " + far + (near == far ? "" : " | interpreter: " + near));
    }

    static Instance Quick(bool far, Limits limits = null)
    {
        var i = new Instance(Read("quickjs-alone.wasm", far), new Imports { MissingFunctionsTrap = true }, new Store(limits));
        i.Call("_initialize");
        i.Call("qjs_init");
        return i;
    }

    static string Eval(Instance i, string s)
    {
        byte[] u = Encoding.UTF8.GetBytes(s + "\0");
        int m = (int)i.Call("wasm_malloc", u.Length);
        i.Memory.Write(m, u);
        return Bits.Double(i.Call("qjs_get_float64", i.Call("qjs_eval", m, u.Length - 1, m + u.Length - 1, 0))).ToString("R");
    }

    static double Time(int rounds, Action f)
    {
        double best = 1e9;
        for (int k = 0; k < rounds; k++)
        {
            var w = Stopwatch.StartNew();
            f();
            best = Math.Min(best, w.Elapsed.TotalMilliseconds);
        }
        return best;
    }

    static void Compare()
    {
        var limits = new Limits { Fuel = 3000000, Bytes = 32 << 20 };
        Func<bool, string, long[], object> run = (far, name, a) =>
        {
            string said = "";
            Instance i = null;
            var imports = new Imports { MissingFunctionsTrap = true };
            imports.Add("e", "say", "ii:", c => { said += c.Text(0); return 0; });
            imports.Add("e", "add", "ilfd:d", c => Bits.Of(c.Int(0) + c.Long(1) + c.Float(2) + c.Double(3)));
            imports.Add("e", "again", "i:i", c => c.Int(0) == 0 ? 0 : 1 + i.Call("turn", c.Int(0) - 1));
            imports.Add("e", "throws", ":", c => throw new InvalidOperationException("of the game"));
            imports.Add("e", "catches", ":i", c => { try { return i.Call("trap"); } catch (WasmTrap e) { return e.Message.Length; } });
            imports.Add("e", "spends", ":", c => { c.Spend(1L << 40); return 0; });
            i = new Instance(Read("trial.wasm", far), imports, new Store(limits));
            long r = i.Call(name, a);
            return r + " " + said;
        };
        Same("a number", far => run(far, "add", new long[] { 2, 3 }));
        Same("64 bits", far => run(far, "long", new long[] { long.MinValue, 7 }));
        Same("floating point", far => Bits.Double((long)Convert.ToInt64(((string)run(far, "half", new[] { Bits.Of(2.5) })).Trim())));
        Same("a text for C#", far => run(far, "hello", new long[0]));
        Same("four types for C#", far => Bits.Double(Convert.ToInt64(((string)run(far, "mixed", new long[0])).Trim())));
        Same("a trap", far => run(far, "trap", new long[0]));
        Same("outside of the memory", far => run(far, "outside", new long[] { 1 << 30 }));
        Same("division by 0", far => run(far, "divide", new long[] { 1, 0 }));
        Same("the smallest number by -1", far => run(far, "divide", new long[] { int.MinValue, -1 }));
        Same("a wrong function in the table", far => run(far, "table", new long[] { 1 }));
        Same("behind the table", far => run(far, "table", new long[] { 99 }));
        Same("an endless loop", far => run(far, "endless", new long[0]));
        Same("an endless loop without an instruction", far => run(far, "empty", new long[0]));
        Same("a call that calls itself without end", far => run(far, "deep", new long[] { int.MaxValue }));
        Same("much memory", far => run(far, "grow", new long[] { 65536 }));
        Same("some memory", far => run(far, "grow", new long[] { 10 }));
        Same("an exception of a C# function", far => run(far, "throws", new long[0]));
        Same("the same, and the module catches all", far => run(far, "holds", new long[0]));
        Same("C# catches a trap of the module and the module goes on", far => run(far, "catches", new long[0]));
        Same("C# and the module 50 times in turns", far => run(far, "turn", new long[] { 50 }));
        Same("too often in turns", far => run(far, "turn", new long[] { 5000 }));
        Same("C# takes the fuel", far => run(far, "spends", new long[0]));
        Same("a place in memory that is not there", far => { var i = new Instance(Read("trial.wasm", far), new Imports { MissingFunctionsTrap = true }); return i.Memory.Text(1 << 30, 5); });
        Same("bytes and numbers in memory", far =>
        {
            var i = new Instance(Read("trial.wasm", far), new Imports { MissingFunctionsTrap = true });
            i.Memory.WriteInt(100, -5);
            i.Memory[65535] = 7;
            return i.Memory.ReadInt(100) + " " + i.Memory[65535] + " " + i.Memory.Size + " " + i.Memory.Text(0, 5);
        });
        Same("a function that nobody gives", far => new Instance(Read("trial.wasm", far), new Imports { MissingFunctionsTrap = true }).Call("hello"));
        Same("a wrong import", far => new Instance(Read("trial.wasm", far), new Imports().Add("e", "say", "i:", c => 0)));
        Same("WASI", far =>
        {
            string said = "";
            Module m = Read("wasi.wasm", far);
            byte[] text = Encoding.UTF8.GetBytes("from C#");
            var wasi = new Wasi { Arguments = new[] { "game", "--level=3" }, Environment = new[] { "GAME=orbit" }, Write = (to, b) => said += to + ":" + Encoding.UTF8.GetString(b).Trim() + " " };
            wasi.Read = most => { byte[] b = text; text = new byte[0]; return b; };
            return said + "ended with " + Wasi.Run(new Instance(m, wasi.AddTo(new Imports(), m))) + " " + said;
        });
        Same("QuickJS", far => Eval(Quick(far), "let s=0;for(let i=0;i<1000;i++)s+=i*1.5;s"));
        Same("QuickJS, a script without end", far => Eval(Quick(far, new Limits { Fuel = 50000000 }), "for(;;){}"));
    }

    // Tells that a page would end: a function of C# right before the end of the stack.
    static void Edge()
    {
        Instance i = null;
        var imports = new Imports { MissingFunctionsTrap = true };
        int calls = 0,
            whole = 0;
        imports.Add("e", "say", "ii:", c => { calls++; new string('x', 100).Split('y'); whole++; return 0; });
        i = new Instance(Read("trial.wasm", true), imports);
        for (int round = 0; round < 3; round++)
            Console.WriteLine(End(() => i.Call("deepsay", int.MaxValue)) + ", after " + calls + " calls of C#, " + (calls - whole) + " of them cut off in the middle");
        Console.WriteLine("goes on: " + i.Call("add", 1, 2));
    }

    static void Costs()
    {
        const int n = 200000;
        foreach (bool far in new[] { false, true })
        {
            Module quick = null;
            string who = far ? "browser\t" : "interpreter\t";
            Console.WriteLine(who + "read QuickJS\t" + Time(3, () => quick = Read("quickjs-alone.wasm", far)).ToString("F2"));
            Console.WriteLine(who + "QuickJS starts\t" + Time(5, () => Quick(far)).ToString("F2"));
            if (far)
                Console.WriteLine(who + "of it counter + read + instance\t" + Browser.Times(Quick(true)));
            Instance js = Quick(far);
            Console.WriteLine(who + "first script\t" + Time(1, () => Eval(js, "let a=[1,2,3].map(x=>x*2);a.length")).ToString("F2"));
            var i = new Instance(Read("trial.wasm", far), new Imports { MissingFunctionsTrap = true }.Add("e", "nothing", "i:i", c => c.Int(0)));
            Function add = i.Function("add");
            var two = new long[] { 2, 3 };
            var one = new long[1];
            Console.WriteLine(who + "a call from C#, ns\t" + (Time(5, () => { for (int k = 0; k < n; k++) add.Call(two, one); }) * 1e6 / n).ToString("F0"));
            Console.WriteLine(who + "a call of C#, ns\t" + (Time(5, () => i.Call("many", n)) * 1e6 / n).ToString("F0"));
            Console.WriteLine(who + "ReadInt, ns\t" + (Time(5, () => { for (int k = 0; k < n; k++) i.Memory.ReadInt(k & 1023); }) * 1e6 / n).ToString("F0"));
            Console.WriteLine(who + "Read of 1 KB, ns\t" + (Time(5, () => { for (int k = 0; k < n / 10; k++) i.Memory.Read(0, 1024); }) * 1e7 / n).ToString("F0"));
            var kilo = new byte[1024];
            Console.WriteLine(who + "Write of 1 KB, ns\t" + (Time(5, () => { for (int k = 0; k < n / 10; k++) i.Memory.Write(0, kilo); }) * 1e7 / n).ToString("F0"));
        }
    }

    static int Main(string[] a)
    {
        folder = a[1];
        Browser.Counts = a.Length < 3 || !a[2].Contains("nocount");
        Browser.Looks = a.Length < 3 || !a[2].Contains("nolook");
        if (a[0] == "compare")
            Compare();
        if (a[0] == "edge")
            Edge();
        if (a[0] == "costs")
            Costs();
        return 0;
    }
}
