using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using PocketWasm;

// plugins/components/join, and the loader beside it.
static class Convert
{
    // As a game runs it. A WasmTrap whose message is what the tool said, or the file it made.
    public static byte[] Run(string tool, params byte[][] files)
    {
        try
        {
            var converter = new PocketWasm.Converted.ComponentConverter(
                s_Tool = s_Tool ?? File.ReadAllBytes(tool),
                files
            );
            while (!converter.Run(1000)) { }
            return converter.Result;
        }
        catch (WasmTrap e)
        {
            throw new WasmTrap(
                e.Kind,
                (e.Kind == TrapKind.Unlinkable || e.Kind == TrapKind.Limit ? "refused: " : "no word: ") + e.Message
            );
        }
    }

    static byte[] s_Tool;

    public static string End(Func<string> act)
    {
        try
        {
            return act();
        }
        catch (WasmTrap e)
        {
            return (
                    e.Message.StartsWith("refused", StringComparison.Ordinal)
                    || e.Message.StartsWith("no word", StringComparison.Ordinal)
                        ? ""
                        : "trap: "
                )
                + (e.Kind == TrapKind.Limit ? "limit " : "")
                + e.Message.Replace('\n', ' ');
        }
        catch (Exception e)
        {
            return "WRONG " + e.GetType().Name + ": " + e.Message.Replace('\n', ' ');
        }
    }

    static Store New()
    {
        return new Store(new Limits { Fuel = 100000000, Bytes = 256 << 20 });
    }

    // What the game gives to each: a function "log" and "name", which few ask for.
    static string Go(byte[] module)
    {
        var made = new PocketWasm.Converted.ComponentModule(module);
        return new PocketWasm.Converted.ComponentInstance(made, null, (Services)null, New()).Call("go") + "";
    }

    static string Loader(byte[] component)
    {
        return new ComponentInstance(new ComponentFile(component), null, New()).Call("go") + "";
    }

    static int Main(string[] a)
    {
        // values TOOL FOLDER: go() of each component, after the converter and with the loader.
        if (a[0] == "values")
        {
            foreach (string f in Directory.GetFiles(a[2], "*.wasm").OrderBy(f => f, StringComparer.Ordinal))
            {
                byte[] file = File.ReadAllBytes(f),
                    made = null;
                string joined = End(() =>
                    {
                        made = Run(a[1], file);
                        return Go(made);
                    }),
                    loader = End(() => Loader(file));
                Console.WriteLine(Path.GetFileName(f) + "\t" + joined + "\t" + loader);
            }

            return 0;
        }

        // game MODULE [TEXT]: run(), or run(TEXT), of a converted component that asks the game for a name.
        if (a[0] == "game")
        {
            Console.WriteLine(
                End(() =>
                {
                    var game = new PocketWasm.Converted.ComponentImports()
                        .Add("t:t/host", "name", c => "lamp")
                        .Add("h", c => c.Stream(-1, out _));
                    var one = new PocketWasm.Converted.ComponentInstance(
                        new PocketWasm.Converted.ComponentModule(File.ReadAllBytes(a[1])),
                        game,
                        (Services)null,
                        New()
                    );
                    return one.Call(one.Has("go") ? "go" : "run", a.Skip(2).ToArray<object>()) + "";
                })
            );
            return 0;
        }

        // work TOOL FILE..: how many steps of the engine each one takes, as far as the converter lets it, and how it ends.
        if (a[0] == "work")
        {
            foreach (string f in a.Skip(2))
            {
                byte[] file = File.ReadAllBytes(f);
                var converter = new PocketWasm.Converted.ComponentConverter(File.ReadAllBytes(a[1]), file);
                long steps = 20000;
                string end = End(() =>
                {
                    // Each call of Run goes on for one slice of 20,000 steps.
                    while (!converter.Run(0))
                        steps += 20000;
                    return converter.Result.Length + " bytes";
                });
                Console.WriteLine(Path.GetFileName(f) + ", " + file.Length + " bytes: " + steps + " steps, " + end);
            }

            return 0;
        }

        // damage TOOL FOLDER SEED COUNT: files with changed bytes. Nothing but a WasmTrap comes out, nothing takes long, and what the loader takes gives the same after the converter.
        if (a[0] == "damage")
        {
            var random = new Random(int.Parse(a[3]));
            byte[][] files = Directory
                .GetFiles(a[2], "*.wasm")
                .OrderBy(f => f, StringComparer.Ordinal)
                .Select(File.ReadAllBytes)
                .Where(b => b.Length < 40000)
                .ToArray();
            int refused = 0,
                wrongModule = 0,
                both = 0,
                more = 0,
                wrong = 0,
                noWord = 0;
            long slowest = 0;
            var kinds = new Dictionary<string, int>();
            var reasons = new Dictionary<string, int>();

            for (int k = 0; k < int.Parse(a[4]); k++)
            {
                byte[] b = (byte[])files[random.Next(files.Length)].Clone(),
                    made = null;

                for (int n = random.Next(1, 4); n > 0; n--)
                {
                    int at = random.Next(8, b.Length);

                    if (random.Next(4) == 0)
                        b[at] ^= (byte)(1 << random.Next(8));
                    else if (random.Next(3) == 0)
                        b[at] = b[random.Next(b.Length)];
                    else
                        b[at] = (byte)(random.Next(3) == 0 ? random.Next(256) : b[at] + random.Next(-2, 3));
                }

                var clock = Stopwatch.StartNew();
                string end = End(() =>
                {
                    made = Run(a[1], b);
                    return "good";
                });
                slowest = Math.Max(slowest, clock.ElapsedMilliseconds);
                string joined = made != null
                        ? End(() =>
                        {
                            new Module(made);
                            return "good";
                        })
                        : "",
                    loader = made != null || k % 10 == 0
                        ? End(() =>
                        {
                            new ComponentFile(b);
                            return "good";
                        })
                        : "";
                refused += made == null ? 1 : 0;
                noWord += end.Contains("no word") ? 1 : 0;

                if (joined == "good")
                    joined = End(() => Go(made));
                else if (made != null)
                    wrongModule++;

                if (loader == "good")
                    loader = End(() => Loader(b));
                else if (loader != "" && made != null && !joined.StartsWith("trap", StringComparison.Ordinal))
                {
                    more++;
                    string why = System.Text.RegularExpressions.Regex.Replace(loader, "[0-9]+|`.*?`", "N");
                    int seen;
                    reasons.TryGetValue(why, out seen);
                    reasons[why] = seen + 1;
                }

                string kind = null;

                if (joined.StartsWith("WRONG ArgumentException: the component wants", StringComparison.Ordinal))
                    continue; // go() has parameters now

                if (
                    end.StartsWith("WRONG", StringComparison.Ordinal)
                    || joined.StartsWith("WRONG", StringComparison.Ordinal)
                )
                    kind = end + joined;
                else if (clock.ElapsedMilliseconds > 20000)
                    kind = "takes long";
                else if (
                    made != null
                    && !loader.StartsWith("trap", StringComparison.Ordinal)
                    && !loader.StartsWith("WRONG", StringComparison.Ordinal)
                )
                {
                    both++;

                    if (loader != joined)
                        kind =
                            "the loader gives a number and this "
                            + (joined.StartsWith("trap", StringComparison.Ordinal) ? joined : "another");
                }
                else if (made == null && loader != "" && !loader.StartsWith("trap", StringComparison.Ordinal))
                    kind = "the loader takes it and this says " + end;

                if (kind == null)
                    continue;

                wrong++;
                int was;
                kinds.TryGetValue(kind, out was);
                kinds[kind] = was + 1;

                if (was < 2)
                    File.WriteAllBytes("damaged-" + a[3] + "-" + k + ".wasm", b);

                if (was == 0)
                    Console.WriteLine("damaged-" + a[3] + "-" + k + ".wasm: " + kind);
            }

            Console.WriteLine(
                a[4]
                    + " damaged files: "
                    + refused
                    + " refused, "
                    + noWord
                    + " of them without a word, "
                    + wrongModule
                    + " give a module that the engine refuses, "
                    + both
                    + " run in both, "
                    + more
                    + " run here and the loader refuses them, "
                    + wrong
                    + " wrong, the slowest "
                    + slowest
                    + " ms"
            );

            foreach (KeyValuePair<string, int> one in kinds.OrderByDescending(x => x.Value))
                Console.WriteLine("  " + one.Value + " times: " + one.Key);

            foreach (KeyValuePair<string, int> one in reasons.OrderByDescending(x => x.Value).Take(12))
                Console.WriteLine("  the loader refuses " + one.Value + ": " + one.Key);

            return wrong > 0 ? 1 : 0;
        }

        // make TOOL OUT FILE..: the converted module.
        if (a[0] == "make")
        {
            string end = End(() =>
            {
                File.WriteAllBytes(a[2], Run(a[1], a.Skip(3).Select(File.ReadAllBytes).ToArray()));
                return "";
            });
            Console.WriteLine(end);
            return end == "" ? 0 : 1;
        }

        throw new ArgumentException(a[0]);
    }
}
