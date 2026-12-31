#if INSIDE && WASM_PROPOSALS && !WASM_NO_GC
// Only with .NET, where the core and this program are one: attack inside FILE. func.new makes each function of a module of smith/ anew from its own bytes, with an environment that lists everything. It has to do what V8 says of the first one.
// Then with damaged bytes: func.new takes them when the validator takes the module that has them in the place of the function.
using System;
using System.Collections.Generic;
using System.IO;
using PocketWasm;
using static Build;

static class Inside
{
    public static int NewFunctions(string file)
    {
        int modules = 0,
            made = 0,
            wrong = 0,
            segments = 0,
            damaged = 0,
            taken = 0,
            differ = 0;
        var random = new Random(3);
        foreach (string line in File.ReadLines(file))
        {
            string[] p = line.Split('\t');
            byte[] bytes = Convert.FromBase64String(p[0]);
            Module plain;
            try
            {
                plain = new Module(bytes);
            }
            catch (WasmTrap)
            {
                continue;
            }
            if (plain.Items[2].Length == 0)
                continue;
            modules++;
            var list = new List<byte>();
            int count = 0;
            for (int kind = 0; kind < 6; kind++)
            for (int i = 0; i < (kind == 5 ? plain.Types.Length : plain.Items[kind].Length); i++)
            {
                list.Add((byte)kind);
                list.AddRange(U(i));
                count++;
            }
            byte[] environment = Join(0, U(count), list.ToArray());
            byte[] all = Join(bytes, 14, U(environment.Length), environment);
            // Where the numbers of func.new stand, as if they were code: a memory, a type, an environment.
            var at = new int[plain.Types.Length];
            var tail = new List<byte> { 1, (byte)'n' };
            for (int i = 0; i < at.Length; i++)
            {
                at[i] = tail.Count;
                tail.Add(0);
                tail.AddRange(U(i));
                tail.Add(0);
            }
            byte[] behind = tail.ToArray();
            int start = all.Length + 1 + U(behind.Length).Length;
            all = Join(all, 0, U(behind.Length), behind);
            var module = new Module(all);
            var world = new Smith.World(p, new Limits { Fuel = 40000000000, Registers = 1 << 18 }, module, null);
            var o = new List<string> { world.Start };
            if (world.One == null)
                continue;
            Func<Function, byte[], int> make = (f, code) =>
            {
                Instance one = world.One;
                int type = Array.IndexOf(one.Types, f.Type);
                byte[] old = one.Memory.Read(0, code.Length).ToArray();
                one.Memory.Write(0, code);
                try
                {
                    one.Store.Refuel();
                    return one.NewFunction(start + at[type], 0, code.Length);
                }
                finally
                {
                    one.Memory.Write(0, old);
                }
            };
            world.Swap = f =>
            {
                if (f.Home != world.One || f.Type.Form != 0x70)
                    return f;
                byte[] code = new ReadOnlySpan<byte>(all, f.Start, f.End - f.Start).ToArray();
                if (code.Length > world.One.Memory.Size)
                    return f;
                for (int k = 0; k < 3; k++)
                {
                    // Not after the calls before have changed what the module can do: the verdict says nothing about that.
                    var bad = (byte[])code.Clone();
                    for (int j = random.Next(1, 3); j > 0; j--)
                        bad[random.Next(bad.Length)] = (byte)random.Next(random.Next(2) == 0 ? 256 : 32);
                    var whole = (byte[])all.Clone();
                    bad.CopyTo(whole, f.Start);
                    string want = Verdict(() => new Module(whole)),
                        got = Verdict(() => make(f, bad));
                    damaged++;
                    if (want == "taken")
                        taken++;
                    if (
                        got != "Limit"
                        && (want.StartsWith("refused") ? "refused" : want)
                            != (got.StartsWith("refused") ? "refused" : got)
                        && got.IndexOf("data") < 0
                        && got.IndexOf("elem") < 0
                    )
                        if (++differ <= 6)
                            Console.WriteLine(
                                "DIFFERS module " + modules + ": the validator says " + want + ", func.new " + got
                            );
                }
                try
                {
                    int address = make(f, code);
                    made++;
                    return world.Store.Functions[address];
                }
                catch (WasmTrap e)
                {
                    if (e.Kind == TrapKind.Limit || e.Message.IndexOf("data") >= 0 || e.Message.IndexOf("elem") >= 0)
                        segments++;
                    else
                    {
                        if (++wrong <= 6)
                            Console.WriteLine("WRONG module " + modules + ": " + e.Message);
                    }
                    return f;
                }
            };
            world.Call(o);
            string state = world.State(o);
            if (
                state != p[3]
                && state.IndexOf("Limit") < 0
                && state.IndexOf("stack") < 0
                && p[3].IndexOf("stack") < 0
                && p[3].IndexOf("refused") < 0
            )
                if (++wrong <= 6)
                    Console.WriteLine(
                        "WRONG module " + modules + "\n   V8   " + Smith.Cut(p[3]) + "\n   core " + Smith.Cut(state)
                    );
        }
        Console.WriteLine(
            modules
                + " modules, "
                + made
                + " functions made anew, "
                + segments
                + " not, because of segments, "
                + wrong
                + " wrong; "
                + damaged
                + " damaged ones, "
                + taken
                + " taken, "
                + differ
                + " verdicts differ"
        );
        return wrong + differ > 0 || made == 0 ? 1 : 0;
    }

    static string Verdict(Action f)
    {
        try
        {
            f();
            return "taken";
        }
        catch (WasmTrap e)
        {
            return e.Kind == TrapKind.Limit ? "Limit" : "refused: " + e.Message;
        }
        catch (Exception e)
        {
            return e.GetType().Name;
        }
    }
}
#endif
