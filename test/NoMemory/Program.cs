// nomemory FILE [MODULES]: lets the n-th array fail, for n from 1 on, while a store reads modules, starts them, calls them, pauses them, saves and restores them, in the way of SQLite's tests. The modules are those that test/Random writes, with the calls to make.
// After each failure: only the trap that says so came out of it; what was made before goes on without a fault of the core; another module of the store has its state; and all of it done again in the same store gives what it gives where nothing fails.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using PocketWasm;

static class Program
{
    static int wrong,
        failures,
        lived,
        plain;
    static readonly Dictionary<string, int> seen = new Dictionary<string, int>();

    sealed class Work
    {
        public string Name;
        public byte[][] Modules;
        public List<(int, string, long[])> Calls = new List<(int, string, long[])>();
        public Store Store;
        public Imports Imports;
        public Instance[] Made;
        public byte[] Saved;
        public Stacks Stacks;
        public object Known = new object();
    }

    static void Wrong(string what, string more)
    {
        // The same fault comes from many modules: the first one is enough.
        string key = what + "|" + string.Join("", more.Split('\n').Where(l => l.Contains("   at PocketWasm")).Take(4));
        seen.TryGetValue(key, out int times);
        seen[key] = times + 1;
        wrong++;
        if (times == 0 && seen.Count <= 40)
            Console.WriteLine("WRONG " + what + "\n  " + more.Replace("\n", "\n  "));
    }

    static Imports Hosts(Work w)
    {
        return new Imports()
            .Add("h", "i", "i:i", c => unchecked(c.Int(0) * 3 + 1))
            .Add("h", "l", "l:l", c => unchecked(c.Long(0) * 3 + 1))
            .Add("h", "f", "f:f", c => Bits.Of(c.Float(0) / 2))
            .Add("h", "d", "d:d", c => Bits.Of(c.Double(0) / 2))
            .Add("h", "c", ":", c =>
            {
                w.Store.Collect();
                return 0;
            })
            .Add("h", "e", "e:e", c => c.Long(0) == 0 ? w.Store.Reference(w.Known) : c.Long(0));
    }

    static string State(Work w)
    {
        // What the test asks for may not fail.
        int left = Gate.Left;
        Gate.Left = 0;
        var r = new StringBuilder();
        foreach (Instance one in w.Made)
        {
            if (one == null)
                continue;
            foreach (string name in one.Module.ExportNames)
            {
                Extern x = one.Export(name);
                if (x is Memory m)
                {
                    uint h = 17;
                    foreach (int word in MemoryMarshal.Cast<byte, int>(m.Read(0, (int)m.Size)))
                        h = unchecked((h ^ (uint)word) * 0x01000193 + (h >> 15));
                    r.Append(m.Pages).Append(':').Append(h).Append(' ');
                }
                else if (x is Global g && "ilfd".IndexOf(g.TypeName) >= 0)
                    r.Append(g.Value).Append(' ');
                else if (x is Table t)
                    r.Append(t.Length).Append(' ');
            }
        }
        Gate.Left = left;
        return r.ToString();
    }

    // What the work does, step by step. Each gives a line, or an exception.
    static IEnumerable<(string, Func<string>)> Steps(Work w)
    {
        w.Made = new Instance[w.Modules.Length];
        Quiet(() =>
        {
            w.Imports = Hosts(w);
            w.Stacks = new Stacks(w.Store);
            w.Stacks.AddTo(w.Imports);
            new Joiner().AddTo(w.Imports);
        });
        for (int i = 0; i < w.Modules.Length; i++)
        {
            int k = i;
            yield return ("module " + k, () =>
            {
                var module = new Module(w.Modules[k]);
                w.Made[k] = new Instance(module, w.Imports, w.Store);
                Quiet(() => w.Imports.Add("a", w.Made[k]));
                return "made";
            });
        }
        int number = 0;
        foreach ((int of, string name, long[] with) in w.Calls)
        {
            bool parts = ++number % 3 == 0;
            yield return ("call " + number + (parts ? " in parts" : "") + ", " + name, () =>
            {
                if (w.Made[of] == null)
                    return "not there";
                if (w.Made[of].Export("g0") is Global fuel && fuel.TypeName == 'i')
                    fuel.Value = 300;
                Function f = w.Made[of].Function(name);
                string gives = "";
                Quiet(() => gives = f.Signature.Substring(f.Signature.IndexOf(':') + 1));
                long[] results;
                if (parts)
                {
                    Execution x = f.Begin(with);
                    try
                    {
                        while (!x.Run(50)) { }
                        results = x.Results;
                    }
                    catch
                    {
                        x.Stop();
                        throw;
                    }
                }
                else
                {
                    results = new long[gives.Length];
                    f.Call(with, results);
                }
                // The number of an object is no result.
                return string.Join(
                    " ",
                    results.Select(
                        (x, i) =>
                            "ilfdv".IndexOf(gives[i]) >= 0 ? x.ToString()
                            : x == 0 ? "null"
                            : "ref"
                    )
                );
            });
        }
        yield return ("collect", () =>
        {
            w.Store.Collect();
            return "";
        });
        yield return ("save", () =>
        {
            w.Saved = null;
            if (w.Made[0] == null)
                return "not there";
            try
            {
                w.Saved = w.Made[0].Save();
            }
            catch (InvalidOperationException)
            {
                return "refused";
            }
            return "saved " + w.Saved.Length;
        });
        yield return ("restore", () =>
        {
            if (w.Saved != null)
                w.Made[0].Restore(w.Saved);
            return "";
        });
        yield return ("continue", () =>
        {
            if (w.Saved != null)
                Instance.FromState(w.Saved, w.Made[0].Module, w.Imports, w.Store);
            return "";
        });
    }

    // Imports.Add and the like are C# that the game calls, not a module: there the game gets the exception of .NET as it is.
    static void Quiet(Action what)
    {
        int left = Gate.Left;
        Gate.Left = 0;
        what();
        Gate.Left = left;
    }

    static string Do(Func<string> step, out Exception with)
    {
        with = null;
        try
        {
            return step();
        }
        catch (Exception e)
        {
            with = e;
            return e is WasmTrap t ? t.Kind + " " + t.Message.Split(',')[0] : e.GetType().Name;
        }
    }

    // What the game asks for itself passes on what .NET says: a state, and the first small lists of a module or an instance, before anything of the module was read.
    static bool Asked(Exception e)
    {
        string first = e.StackTrace.Split('\n').First(l => !l.Contains(" Gate.") && !l.Contains(".Writer."));
        return first.Contains(".Save()")
            || first.Contains(".FromState(")
            || first.Contains(".Module..ctor(")
            || first.Contains(".TypeList..ctor(")
            || first.Contains(".Instance..ctor(")
            || first.Contains("Program.");
    }

    static bool Failed(Exception e)
    {
        for (; e != null; e = e.InnerException)
            if (e is OutOfMemoryException)
                return true;
        return false;
    }

    static List<string> All(Work w)
    {
        var r = new List<string>();
        foreach ((string name, Func<string> step) in Steps(w))
        {
            string said = Do(step, out Exception e);
            if (e != null && !(e is WasmTrap t && t.Kind != TrapKind.Engine))
                Wrong(w.Name + ", " + name + " after a failure", e.ToString());
            r.Add(name + ": " + said + " | " + State(w));
        }
        return r;
    }

    // Another module of the store, with a memory, a table and a function that adds. A game's plugin that has nothing to do with it.
    static byte[] neighbour;

    sealed class Next
    {
        readonly Instance one;
        long sum;

        public Next(Store store)
        {
            one = new Instance(new Module(neighbour), null, store);
        }

        public string Look()
        {
            sum += 7;
            string said = Do(() => one.Call("add", 7).ToString(), out Exception e);
            return said == sum.ToString() ? null : "it should say " + sum + " and says " + said + "\n" + e;
        }
    }

    static byte[] Neighbour()
    {
        // (memory 1) (func (export "add") (param i32) (result i32) mem[8] += p; return mem[8])
        return new Build()
            .Type("i", "i")
            .Add(5, 0, 1)
            .Export("add", 0, 0)
            .Function(0, null, 0x41, 8, 0x41, 8, 0x28, 2, 0, 0x20, 0, 0x6A, 0x36, 2, 0, 0x41, 8, 0x28, 2, 0)
            .Bytes();
    }

    // What the random modules have not: lists of the store that grow, stacks, and modules that join a running one.
    static IEnumerable<Work> Own()
    {
        var many = new Build().Type("", "i");
        for (int i = 0; i < 50; i++)
            many.Add(6, 0x7B, 1, 0xFD, 12, new byte[16], 0x0B).Add(4, 0x70, 0, 2).Function(0, null, 0x41, Build.S(i));
        yield return new Work
        {
            Name = "many",
            Modules = new[] { many.Export("f", 0, 49).Bytes() },
            Calls = { (0, "f", new long[0]), (0, "f", new long[0]) },
        };

        // f(n) calls itself n times, with a vector that lives across the call: the registers and what stands beside them for vectors grow.
        yield return new Work
        {
            Name = "deep",
            Modules = new[]
            {
                new Build()
                    .Type("i", "i")
                    .Function(
                        0,
                        Build.Join(1, 1, 0x7B),
                        0x20,
                        0,
                        0xFD,
                        17,
                        0x21,
                        1,
                        0x20,
                        0,
                        0x04,
                        0x40,
                        0x20,
                        0,
                        0x41,
                        1,
                        0x6B,
                        0x10,
                        0,
                        0x1A,
                        0x0B,
                        0x20,
                        1,
                        0xFD,
                        27,
                        3
                    )
                    .Export("f", 0, 0)
                    .Bytes(),
            },
            Calls = { (0, "f", new long[] { 5 }), (0, "f", new long[] { 3000 }), (0, "f", new long[] { 3000 }) },
        };

        // Keeps an object of C#, and a collection goes through the list of them.
        yield return new Work
        {
            Name = "outside",
            Modules = new[]
            {
                new Build()
                    .Type("e", "e")
                    .Type("", "")
                    .Type("", "i")
                    .Add(2, "h", "e", 0, 0)
                    .Add(2, "h", "c", 0, 1)
                    .Add(6, 0x6F, 1, 0xD0, 0x6F, 0x0B)
                    .Function(2, null, 0xD0, 0x6F, 0x10, 0, 0x24, 0, 0x10, 1, 0x23, 0, 0xD1)
                    .Export("f", 0, 2)
                    .Bytes(),
            },
            Calls = { (0, "f", new long[0]), (0, "f", new long[0]) },
        };

        // body(n): stands still, calls itself with n - 1, stands still. run(k): begins a stack, lets run(k - 1) begin the others, and goes on with it to its end. Gives k.
        byte[] stacks = new Build()
            .Type("i", "")
            .Type("i", "i")
            .Type("", "")
            .Type("ii", "i")
            .Add(2, "stacks-1", "new", 0, 3)
            .Add(2, "stacks-1", "resume", 0, 1)
            .Add(2, "stacks-1", "suspend", 0, 2)
            .Add(4, 0x70, 0, 1)
            .Function(0, null, 0x20, 0, 0x04, 0x40, 0x10, 2, 0x20, 0, 0x41, 1, 0x6B, 0x10, 3, 0x10, 2, 0x0B)
            .Function(
                1,
                Build.Join(1, 2, Build.I32),
                0x20,
                0,
                0x45,
                0x04,
                0x40,
                0x41,
                0,
                0x0F,
                0x0B,
                0x41,
                0,
                0x20,
                0,
                0x10,
                0,
                0x22,
                1,
                0x10,
                1,
                0x1A,
                0x20,
                0,
                0x41,
                1,
                0x6B,
                0x10,
                4,
                0x21,
                2,
                0x03,
                0x40,
                0x20,
                1,
                0x10,
                1,
                0x41,
                2,
                0x46,
                0x0D,
                0,
                0x0B,
                0x20,
                2,
                0x41,
                1,
                0x6A
            )
            .Export("run", 0, 4)
            .Add(9, 0, 0x41, 0, 0x0B, 1, 3)
            .Bytes();
        yield return new Work
        {
            Name = "stacks",
            Modules = new[] { stacks },
            Calls = { (0, "run", new long[] { 7 }), (0, "run", new long[] { 40 }), (0, "run", new long[] { 7 }) },
        };

        // A function that adds 5, for the third place of the table.
        byte[] joined = new Build()
            .Type("ii", "i")
            .Type("i", "i")
            .Add(2, "env", "table", 1, 0x70, 0, 1)
            .Add(2, "env", "add", 0, 0)
            .Function(1, null, 0x20, 0, 0x41, 5, 0x10, 0)
            .Add(9, 0, 0x41, 3, 0x0B, 1, 1)
            .Bytes();
        byte[] host = new Build()
            .Type("ii", "i")
            .Type("i", "i")
            .Type("i", "")
            .Add(2, "wasm", "join", 0, 0)
            .Add(2, "wasm", "leave", 0, 1)
            .Add(4, 0x70, 0, 10)
            .Add(5, 0, 1)
            .Function(0, null, 0x20, 0, 0x20, 1, 0x6A)
            .Function(
                1,
                null,
                0x41,
                Build.S(1000),
                0x41,
                Build.S(joined.Length),
                0x10,
                0,
                0x41,
                0,
                0x48,
                0x04,
                0x40,
                0x41,
                0x7F,
                0x0F,
                0x0B,
                0x20,
                0,
                0x41,
                3,
                0x11,
                1,
                0
            )
            .Function(2, null, 0x20, 0, 0x10, 1, 0x1A)
            .Export("table", 1, 0)
            .Export("add", 0, 2)
            .Export("go", 0, 3)
            .Export("leave", 0, 4)
            .Add(11, 0, 0x41, Build.S(1000), 0x0B, Build.U(joined.Length), joined)
            .Bytes();
        var join = new Work { Name = "join", Modules = new[] { host } };
        for (int i = 0; i < 9; i++)
            join.Calls.Add((0, i == 6 ? "leave" : "go", new long[] { i == 6 ? 1 : i }));
        yield return join;
    }

    static Store Fresh()
    {
        return new Store(new Limits { Registers = 1 << 18, Fuel = 100000000 });
    }

    static void Try(Work w)
    {
        w.Store = Fresh();
        List<string> want = All(w);
        for (int n = 1; ; n++)
        {
            w.Store = Fresh();
            var next = new Next(w.Store);
            next.Look();
            bool over = true;
            string where = "";
            Gate.Left = n;
            int i = 0;
            foreach ((string name, Func<string> step) in Steps(w))
            {
                Gate.Asked = 0;
                string said = Do(step, out Exception e);
                bool here = Gate.Left == -1 && over;
                if (here)
                {
                    over = false;
                    where = w.Name + ", " + name;
                    failures++;
                    Gate.Left = 0;
                    if (
                        e == null
                        || said == want[i].Substring(name.Length + 2, want[i].LastIndexOf(" | ") - name.Length - 2)
                    )
                    {
                        // memory.grow may say -1, and a trap for another reason may say less about its place.
                        lived++;
                    }
                    else if (e is OutOfMemoryException && Asked(e))
                        plain++;
                    else if (!(e is WasmTrap t && t.Kind == TrapKind.Limit && Failed(e)))
                        Wrong(name.Split(' ')[0] + " ends in something else", where + ", array " + n + ": " + e);
                    long used = w.Store.BytesUsed;
                    string other = next.Look();
                    if (other != null)
                        Wrong("another module of the store", where + ", array " + n + ": " + other + "\n" + e);
                    // The same place again and again: what the store counts must not grow with it.
                    // What the step got before that place is there now, so the place can be the first one. That comes first: the other can let the call end well, and then all is there.
                    foreach (int nth in Gate.Asked == 1 ? new[] { 1 } : new[] { 1, Gate.Asked })
                    {
                        if (e == null || !name.StartsWith("call"))
                            break;
                        {
                            long before = 0;
                            bool all = true;
                            for (int k = 0; k < 6; k++)
                            {
                                Gate.Left = nth;
                                Exception again;
                                Do(step, out again);
                                Gate.Left = 0;
                                // One that stands still stays until somebody stops it.
                                w.Stacks.Stop();
                                // A module that joined and whose function then failed is there, and counts.
                                all &=
                                    k < 3
                                    || again != null
                                        && Failed(again)
                                        && (w.Name != "join" || again.ToString().Contains("Joiner.Join("));
                                if (k == 2)
                                    before = w.Store.BytesUsed;
                                if (k == 5 && w.Store.BytesUsed > before && all)
                                    Wrong(
                                        "counts for good what it did not get",
                                        where + ": " + (w.Store.BytesUsed - before) + " bytes in 3 tries\n" + again
                                    );
                            }
                        }
                    }
                }
                else if (e != null && !(e is WasmTrap t2 && t2.Kind != TrapKind.Engine))
                    Wrong("what goes on after a failure", where + ", then " + name + ", array " + n + ": " + e);
                else if (over && name + ": " + said + " | " + State(w) != want[i])
                    Wrong("differs before anything failed", w.Name + ", " + name);
                i++;
            }
            Gate.Left = 0;
            if (over)
                break;
            List<string> got = All(w);
            for (int k = 0; k < want.Count; k++)
                if (got[k] != want[k])
                {
                    Wrong("done again it differs", where + ", array " + n + "\nwants " + want[k] + "\ngives " + got[k]);
                    break;
                }
            string last = next.Look();
            if (last != null)
                Wrong("another module of the store at the end", where + ", array " + n + ": " + last);
        }
    }

    static int Main(string[] a)
    {
        neighbour = Neighbour();
        int most = a.Length > 1 ? int.Parse(a[1]) : int.MaxValue;
        var all = new List<Work>();
        foreach (string line in File.ReadLines(a[0]))
        {
            string[] p = line.Split('\t');
            if (p[0] == "M" || p[0] == "G")
            {
                if (all.Count == most)
                    break;
                all.Add(
                    new Work
                    {
                        Name = "seed " + p[1],
                        Modules = p.Skip(2).Take(p[0] == "M" ? 2 : 1).Select(Convert.FromBase64String).ToArray(),
                    }
                );
            }
            else if ((p[0] == "C" || p[0] == "H") && all.Count > 0 && all[all.Count - 1].Calls.Count < 12)
            {
                bool c = p[0] == "C";
                all[all.Count - 1]
                    .Calls.Add(
                        (
                            c ? p[1][0] - 'a' : 0,
                            c ? "f" + p[1].Substring(1) : p[1],
                            p[2] == "" ? new long[0] : p[2].Split(' ').Select(long.Parse).ToArray()
                        )
                    );
            }
        }
        all.AddRange(Own());
        foreach (Work w in all)
            Try(w);
        Guests.Run(Wrong);
        Files.Run(a.Length > 2 ? a[2] : null, Wrong);
        foreach (var one in seen)
            Console.WriteLine(one.Value + " times: " + one.Key.Split('|')[0]);
        Console.WriteLine(
            all.Count
                + " modules, "
                + failures
                + " arrays failed, "
                + lived
                + " of them without a trap, "
                + plain
                + " asked for by the game, "
                + wrong
                + " wrong"
        );
        return wrong > 0 || failures == 0 ? 1 : 0;
    }
}
