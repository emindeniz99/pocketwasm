// game MODULES compare | edge | costs: what a game does with modules, in the browser's own engine and in the interpreter. For browsers: web.sh.
//      or MODULES attacks: the modules of test/Browser/attacks. The counter has to stop each of them, and in time.
//      or MODULES damaged SEED COUNT: damaged ones of random.txt, which test/Random/make.js wrote, without the validator. Each ends in a WasmTrap or in a result, and the page goes on.
//      or MODULES cut: ends the page.
//   compare: each thing twice, and both have to say the same; then what only the browser's engine has. edge: C# is never cut off where the stack ends. costs: milliseconds and nanoseconds.
using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using PocketWasm;

static class Game
{
    static string folder;

    static Module Read(string name, bool far)
    {
        var m = new Module(File.ReadAllBytes(Path.Combine(folder, name)));
        if (far && !Browser.TryUse(m, out string why))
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

    static int right,
        wrong;

    static void Is(string what, string want, string got)
    {
        if (want == got)
            right++;
        else
        {
            wrong++;
            Console.WriteLine("WRONG " + what + ": " + got + ", and not " + want);
        }
    }

    // What a game does, once below the browser and once below the interpreter: the same lines have to come.
    static void Same(string what, Func<bool, object> f)
    {
        string near = End(() => f(false)),
            far = End(() => f(true));
        // Firefox does not say of what.
        foreach (string words in new[] { "undefined element", "out of bounds memory access" })
            if (far.Replace("index out of bounds", words) == near)
                far = near;
        Is(what, near, far);
    }

    static Instance Quick(bool far, Limits limits = null)
    {
        var i = new Instance(
            Read("quickjs-alone.wasm", far),
            new Imports { MissingFunctionsTrap = true },
            new Store(limits)
        );
        i.Call("_initialize");
        i.Call("qjs_init");
        return i;
    }

    static string Eval(Instance i, string s)
    {
        byte[] u = Encoding.UTF8.GetBytes(s + "\0");
        int m = (int)i.Call("wasm_malloc", u.Length);
        i.Memory.Write(m, u);
        return Bits.Double(i.Call("qjs_get_float64", i.Call("qjs_eval", m, u.Length - 1, m + u.Length - 1, 0)))
            .ToString("R");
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
            imports.Add("e", "say", "ii:", c =>
            {
                said += c.Text(0);
                return 0;
            });
            imports.Add("e", "add", "ilfd:d", c => Bits.Of(c.Int(0) + c.Long(1) + c.Float(2) + c.Double(3)));
            imports.Add("e", "again", "i:i", c => c.Int(0) == 0 ? 0 : 1 + i.Call("turn", c.Int(0) - 1));
            imports.Add("e", "throws", ":", c => throw new InvalidOperationException("of the game"));
            imports.Add("e", "catches", ":i", c =>
            {
                try
                {
                    return i.Call("trap");
                }
                catch (WasmTrap e)
                {
                    return e.Message.Length;
                }
            });
            imports.Add("e", "spends", ":", c =>
            {
                c.Spend(1L << 40);
                return 0;
            });
            i = new Instance(Read("game.wasm", far), imports, new Store(limits));
            long r = i.Call(name, a);
            return r + " " + said;
        };
        Same("a number", far => run(far, "add", new long[] { 2, 3 }));
        Same("a number of 32 bits where one of 64 stood", far => run(far, "wrap", new long[] { 0x500000007 }));
        Same("64 bits", far => run(far, "long", new long[] { long.MinValue, 7 }));
        Same("floating point", far =>
            Bits.Double((long)Convert.ToInt64(((string)run(far, "half", new[] { Bits.Of(2.5) })).Trim()))
        );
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
        Same("a place in memory that is not there", far =>
        {
            var i = new Instance(Read("game.wasm", far), new Imports { MissingFunctionsTrap = true });
            return i.Memory.Text(1 << 30, 5);
        });
        Same("bytes and numbers in memory", far =>
        {
            var i = new Instance(Read("game.wasm", far), new Imports { MissingFunctionsTrap = true });
            i.Memory.WriteInt(100, -5);
            i.Memory[65535] = 7;
            return i.Memory.ReadInt(100) + " " + i.Memory[65535] + " " + i.Memory.Size + " " + i.Memory.Text(0, 5);
        });
        Same("a function that nobody gives", far =>
            new Instance(Read("game.wasm", far), new Imports { MissingFunctionsTrap = true }).Call("hello")
        );
        Same("a wrong import", far => new Instance(
            Read("game.wasm", far),
            new Imports().Add("e", "say", "i:", c => 0)
        ));
        Same("WASI", far =>
        {
            string said = "";
            Module m = Read("wasi.wasm", far);
            byte[] text = Encoding.UTF8.GetBytes("from C#");
            var wasi = new Wasi
            {
                Arguments = new[] { "game", "--level=3" },
                Environment = new[] { "GAME=orbit" },
                Write = (to, b) => said += to + ":" + Encoding.UTF8.GetString(b).Trim() + " ",
            };
            wasi.Read = most =>
            {
                byte[] b = text;
                text = new byte[0];
                return b;
            };
            return said + "ended with " + Wasi.Run(new Instance(m, wasi.AddTo(new Imports(), m))) + " " + said;
        });
        Same("variables with a name", far =>
        {
            string said = "";
            Instance i = null;
            i = new Instance(
                Read("game.wasm", far),
                new Imports { MissingFunctionsTrap = true }.Add("e", "say", "ii:", c =>
                {
                    var score = (Global)i.Export("score");
                    said += score.Value + " ";
                    score.Value *= 2;
                    return 0;
                })
            );
            Func<string, long> of = name => ((Global)i.Export(name)).Value;
            said += of("score") + " " + of("far") + " " + Bits.Double(of("part")) + " " + of("same") + "; ";
            ((Global)i.Export("part")).Value = Bits.Of(0.25);
            said += i.Call("scores", 21) + "; ";
            return said + of("score") + " " + of("far") + " " + Bits.Double(of("part"));
        });
        Same("four results", far =>
        {
            var i = new Instance(Read("game.wasm", far), new Imports { MissingFunctionsTrap = true });
            var r = new long[4];
            i.Function("two").Call(new long[] { 9 }, r);
            return r[0] + " " + r[1] + " " + Bits.Float(r[2]) + " " + Bits.Double(r[3]);
        });
        Same("sixteen arguments", far =>
            run(far, "sixteen", new long[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16 })
        );
        Same("C# makes the memory larger", far =>
        {
            var i = new Instance(
                Read("game.wasm", far),
                new Imports { MissingFunctionsTrap = true },
                new Store(limits)
            );
            string r = i.Memory.Grow(2) + " " + i.Memory.Size;
            i.Memory[3 * 65536 - 1] = 200;
            return r
                + " "
                + i.Call("read", 3 * 65536 - 1)
                + " "
                + i.Memory.Grow(1000)
                + " "
                + i.Memory.Grow(-1)
                + " "
                + i.Call("grow", 1)
                + " "
                + i.Memory.Pages;
        });
        Same("what a store counts", far =>
        {
            var s = new Store(limits);
            var i = new Instance(Read("game.wasm", far), new Imports { MissingFunctionsTrap = true }, s);
            i.Call("grow", 0);
            long before = s.BytesUsed;
            i.Call("grow", 3);
            return s.BytesUsed - before;
        });
        Same("a table larger than the store may be", far => run(far, "longer", new long[] { 9000000 }));
        Same("modules that call each other", far =>
        {
            var s = new Store();
            var one = new Instance(Read("game.wasm", far), new Imports { MissingFunctionsTrap = true }, s);
            var two = new Instance(
                Read("game.wasm", !far),
                new Imports { MissingFunctionsTrap = true }.Add("e", "again", one.Function("read")),
                s
            );
            var three = new Instance(
                Read("game.wasm", far),
                new Imports { MissingFunctionsTrap = true }.Add("e", "again", two.Function("turn")),
                s
            );
            return three.Call("turn", 1) + " " + End(() => three.Call("turn", 1 << 30));
        });
        // An interpreted module of the same store calls itself so often that the store takes another array for the registers. The browser knew the address of the first one: between two calls, while a call waits in C#, and at that depth.
        Same("a store that needs more registers", far =>
        {
            var s = new Store();
            var near = new Instance(Read("game.wasm", false), new Imports { MissingFunctionsTrap = true }, s);
            int depth = 300;
            string said = "";
            Instance one = null;
            var imports = new Imports { MissingFunctionsTrap = true }
                .Add("e", "again", "i:i", c =>
                {
                    int x = c.Int(0);
                    near.Call("deep", depth *= 2);
                    // Another call of the same instance, which begins with the new array, above the one that waits.
                    said += one.Call("add", x, 1) + " ";
                    return x * 2;
                })
                .Add("e", "add", "ilfd:d", c =>
                {
                    near.Call("deep", depth *= 2);
                    return Bits.Of(c.Int(0) + c.Long(1) + c.Float(2) + c.Double(3));
                });
            one = new Instance(Read("game.wasm", far), imports, s);
            said += one.Call("add", 20, 1) + " " + one.Call("turn", 21) + " ";
            said += Bits.Double(one.Call("mixed")) + " ";
            var results = new long[4];
            one.Function("two").Call(new long[] { 5 }, results);
            said += string.Join(" ", results) + " ";
            int calls = 0;
            var deep = new Instance(
                Read("game.wasm", false),
                new Imports { MissingFunctionsTrap = true }.Add("e", "say", "ii:", c =>
                {
                    if (++calls % 4000 == 0)
                        said += one.Call("sixteen", calls, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16) + " ";
                    if (calls == 8000)
                        throw new WasmTrap(TrapKind.Trap, "deep enough");
                    return 0;
                }),
                s
            );
            return said + End(() => deep.Call("deepsay", 1)) + " " + said + one.Call("add", 2, 3);
        });
        Same("a frame's steps", far =>
        {
            var i = new Instance(
                Read("game.wasm", far),
                new Imports { MissingFunctionsTrap = true }.Add("e", "nothing", "i:i", c => 1)
            );
            Execution x = i.Begin("many", 1000);
            for (int k = 0; k < 100000 && !x.Run(10); k++) { }
            return x.IsDone + " " + x.Result;
        });
        Same("QuickJS", far => Eval(Quick(far), "let s=0;for(let i=0;i<1000;i++)s+=i*1.5;s"));
        Same("QuickJS, a script without end", far => Eval(Quick(far, new Limits { Fuel = 50000000 }), "for(;;){}"));
    }

    // What only the browser's engine has.
    static void Only()
    {
        var free = new Imports { MissingFunctionsTrap = true };
        Module m = Read("game.wasm", true);
        var i = new Instance(m, free);
        Is("Runs", "True False", Browser.Runs(i) + " " + Browser.Runs(new Instance(Read("game.wasm", false), free)));
        Is(
            "a table of it",
            "Unlinkable: nobody else can see a table that is in the browser",
            End(() => ((Table)i.Export("names"))[0])
        );
        Is(
            "its memory for another module",
            "Unlinkable: another module cannot take a memory that is in the browser",
            End(() =>
                new Instance(
                    new Module(new byte[] { 0, 97, 115, 109, 1, 0, 0, 0, 2, 8, 1, 1, 97, 1, 109, 2, 0, 0 }),
                    new Imports().Add("a", "m", i.Memory),
                    i.Store
                )
            )
        );
        Is(
            "a saved state",
            "InvalidOperationException: an instance in the browser cannot be saved",
            End(() => i.Save().Length)
        );
        // One that goes on from a state is interpreted.
        byte[] state = new Instance(Read("game.wasm", false), free).Save();
        Instance goesOn = Instance.FromState(state, m, free);
        Is("on from a saved state", "False 3", Browser.Runs(goesOn) + " " + goesOn.Call("add", 1, 2));
        long used = i.Store.BytesUsed;
        i.Dispose();
        i.Dispose();
        Is("disposed", "Trap: the instance was disposed", End(() => i.Call("add", 1, 2)));
        Is(
            "disposed, its memory",
            "0 Trap: out of bounds memory access 65536",
            i.Memory.Size + " " + End(() => i.Memory[0]) + " " + (used - i.Store.BytesUsed)
        );
        Instance inside = null;
        inside = new Instance(m, new Imports { MissingFunctionsTrap = true }.Add("e", "nothing", "i:i", c =>
            {
                inside.Dispose();
                return 0;
            }));
        Is(
            "disposed while it runs",
            "InvalidOperationException: a module of the store is running",
            End(() => inside.Call("many", 1))
        );
        Is("and it still runs", "3", End(() => inside.Call("add", 1, 2)));
        // A function that waits, in a call that could stop if the interpreter ran it.
        var waits = new Instance(m, new Imports { MissingFunctionsTrap = true }.Add("e", "nothing", "i:i", c =>
            {
                c.Later();
                return 0;
            }));
        Is("a function that waits", "Trap", End(() => waits.Begin("many", 1).Run(1000)).Split(':')[0]);
        // More instances than a browser has room for. None of these is forgotten: this program never collects.
        var all = new System.Collections.Generic.List<Instance>();
        string end = "";
        for (int k = 0; k < 300 && end == ""; k++)
            end = End(() =>
            {
                all.Add(new Instance(m, free));
                return "";
            });
        Module late = new Module(File.ReadAllBytes(Path.Combine(folder, "game.wasm")));
        bool takes = Browser.TryUse(late, out string why);
        Is(
            "too many",
            "True False True",
            (all.Count >= 50) + " " + takes + " " + why.Contains("Dispose those that are over")
        );
        Console.WriteLine("instances at once: " + all.Count + (end == "" ? " and more" : "; then " + end));
        foreach (Instance one in all)
            one.Dispose();
        Is("room again", "3", End(() => new Instance(m, free).Call("add", 1, 2)));
        Is("no module", "Malformed", End(() => new Module(new byte[] { 0, 97, 115, 109, 1, 0, 0, 1 })).Split(':')[0]);
    }

    static void Attacks()
    {
        const long steps = 3000000;
        double slowest = 0;
        string which = "";
        foreach (string file in Directory.GetFiles(Path.Combine(folder, "attacks"), "*.wasm"))
        {
            string name = Path.GetFileNameWithoutExtension(file);
            var m = new Module(File.ReadAllBytes(file));
            bool takes = Browser.TryUse(m, out string why);
            Is(name, name.StartsWith("refused") ? "False" : "True", takes.ToString());
            if (Array.IndexOf(m.ExportNames, "attack") < 0)
                continue;
            // The first time an engine gets its code ready.
            double best = 1e9;
            for (int round = 0; round < 3; round++)
            {
                Instance i = null;
                var w = Stopwatch.StartNew();
                string end = End(() =>
                {
                    i = new Instance(m, null, new Store(new Limits { Fuel = steps }));
                    return i.Call("attack");
                });
                best = Math.Min(best, w.Elapsed.TotalMilliseconds);
                Is(name, "Limit: out of fuel", end.Split(new[] { ": more" }, StringSplitOptions.None)[0]);
                i?.Dispose();
            }
            if (best > slowest)
            {
                slowest = best;
                which = name;
            }
            // Up to 5 was measured, and some 3 are what a step of the interpreter takes. One that somebody forgot to pay for takes thousands.
            Is(name + ", 50 ns for a step at most", "True", (best * 1e6 / steps < 50).ToString());
            Console.WriteLine("  " + name + "\t" + (best * 1e6 / steps).ToString("F2") + " ns for a step");
        }
        Console.WriteLine("the slowest: " + which);
    }

    static void Damaged(int seed, int count, bool loud)
    {
        var random = new Random(seed);
        var good = new System.Collections.Generic.List<byte[]>();
        foreach (string line in File.ReadAllLines(Path.Combine(folder, "random.txt")))
            if (line[0] == 'M')
                good.Add(Convert.FromBase64String(line.Split('\t')[2]));
        int ran = 0,
            calls = 0;
        for (int n = 0; n < count; n++)
        {
            var b = (byte[])good[random.Next(good.Count)].Clone();
            // Few registers: this program never collects, and has 4 GB for all of them.
            for (int k = random.Next(1, 4); k > 0; k--)
                b[random.Next(8, b.Length)] = (byte)random.Next(256);
            Instance i = null;
            try
            {
                var m = new Module(b, false);
                // With another word behind COUNT: which one it is, for a page that does not come back.
                if (loud)
                    Console.WriteLine(n + " " + Convert.ToBase64String(b));
                if (!Browser.TryUse(m, out string why))
                    continue;
                if (loud)
                    Console.WriteLine("runs");
                i = new Instance(
                    m,
                    new Imports { MissingFunctionsTrap = true },
                    new Store(
                        new Limits
                        {
                            Fuel = 100000,
                            Bytes = 32 << 20,
                            Registers = 1 << 12,
                            Depth = 64,
                        }
                    )
                );
                ran++;
                foreach (string name in m.ExportNames)
                    if (i.Export(name) is Function f)
                    {
                        calls++;
                        if (loud)
                            Console.WriteLine("calls " + name);
                        try
                        {
                            f.Call(new long[f.Signature.IndexOf(':')]);
                        }
                        catch (WasmTrap) { }
                    }
            }
            catch (WasmTrap) { }
            catch (Exception e)
            {
                Is("damaged " + n, "a WasmTrap", e.ToString());
            }
            i?.Dispose();
        }
        Is("some of them ran", "True", (ran > count / 100).ToString());
        Console.WriteLine(count + " damaged modules, " + ran + " ran in the browser, " + calls + " calls");
    }

    // A function of C# that calls itself without end. The page has to end, as it does without a module: C# that was cut off in its middle may not go on, whatever the module catches.
    static int Endless(int x)
    {
        return x < 0 ? 0 : Endless(x + 1) + Endless(x - 1) + new int[x & 3].Length;
    }

    static void Cut()
    {
        var i = new Instance(
            Read("game.wasm", true),
            new Imports { MissingFunctionsTrap = true }.Add("e", "throws", ":", c => Endless(5))
        );
        Console.WriteLine("C# goes on: " + End(() => i.Call("holds")));
    }

    // Tells that a page would end: a function of C# right before the end of the stack.
    static void Edge()
    {
        Instance i = null;
        var imports = new Imports { MissingFunctionsTrap = true };
        int calls = 0,
            whole = 0;
        imports.Add("e", "say", "ii:", c =>
        {
            calls++;
            new string('x', 100).Split('y');
            whole++;
            return 0;
        });
        i = new Instance(Read("game.wasm", true), imports);
        for (int round = 0; round < 3; round++)
            Is(
                "the end of the stack",
                "Limit: call stack exhausted, 0 calls of C# cut off",
                End(() => i.Call("deepsay", int.MaxValue)) + ", " + (calls - whole) + " calls of C# cut off"
            );
        Is("it goes on", "3", i.Call("add", 1, 2).ToString());
        Console.WriteLine(calls + " calls of C# before the stack ended three times");
        foreach (bool far in new[] { false, true })
        {
            var store = new Store();
            var stacks = new Instance(Read("stacks.wasm", false), new Stacks(store).AddTo(new Imports()), store);
            var through = new Instance(
                Read("through.wasm", far),
                new Imports().Add("stacks", "go", (Extern)stacks.Export("go")),
                store
            );
            Is(
                "a stack that ended in a trap below the module is gone",
                "Trap: unreachable, Trap: no such stack",
                End(() => through.Call("go")) + ", " + End(() => stacks.Call("again"))
            );
        }
    }

    static void Costs()
    {
        const int n = 200000;
        foreach (bool far in new[] { false, true })
        {
            Module quick = null;
            string who = far ? "browser\t" : "interpreter\t";
            Console.WriteLine(
                who + "read QuickJS\t" + Time(3, () => quick = Read("quickjs-alone.wasm", far)).ToString("F2")
            );
            Console.WriteLine(who + "QuickJS starts\t" + Time(5, () => Quick(far)).ToString("F2"));
            Instance js = Quick(far);
            Console.WriteLine(
                who + "first script\t" + Time(1, () => Eval(js, "let a=[1,2,3].map(x=>x*2);a.length")).ToString("F2")
            );
            var i = new Instance(
                Read("game.wasm", far),
                new Imports { MissingFunctionsTrap = true }.Add("e", "nothing", "i:i", c => c.Int(0))
            );
            Function add = i.Function("add");
            var two = new long[] { 2, 3 };
            var one = new long[1];
            Console.WriteLine(who + "a call from C#, ns\t" + (Time(5, () =>
                        {
                            for (int k = 0; k < n; k++)
                                add.Call(two, one);
                        }) * 1e6 / n).ToString("F0"));
            Console.WriteLine(who + "a call of C#, ns\t" + (Time(5, () => i.Call("many", n)) * 1e6 / n).ToString("F0"));
            Console.WriteLine(who + "ReadInt, ns\t" + (Time(5, () =>
                        {
                            for (int k = 0; k < n; k++)
                                i.Memory.ReadInt(k & 1023);
                        }) * 1e6 / n).ToString("F0"));
            Console.WriteLine(who + "Read of 1 KB, ns\t" + (Time(5, () =>
                        {
                            for (int k = 0; k < n / 10; k++)
                                i.Memory.Read(0, 1024);
                        }) * 1e7 / n).ToString("F0"));
            var kilo = new byte[1024];
            Console.WriteLine(who + "Write of 1 KB, ns\t" + (Time(5, () =>
                        {
                            for (int k = 0; k < n / 10; k++)
                                i.Memory.Write(0, kilo);
                        }) * 1e7 / n).ToString("F0"));
        }
    }

    static int Main(string[] a)
    {
        folder = a[0];
        if (a[1] == "compare")
        {
            Compare();
            Only();
        }
        if (a[1] == "edge")
            Edge();
        if (a[1] == "cut")
            Cut();
        if (a[1] == "attacks")
            Attacks();
        if (a[1] == "damaged")
            Damaged(int.Parse(a[2]), int.Parse(a[3]), a.Length > 4);
        if (a[1] == "costs")
            Costs();
        else
            Console.WriteLine(a[1] + ": " + right + " right, " + wrong + " wrong");
        return wrong > 0 ? 1 : 0;
    }
}
