#nullable enable
// Plugins that were made with other structs and enums than the game has: shapes.sh makes them, and their names say what the game has to say.
using System;
using System.IO;
using System.Linq;
using System.Text;
using PocketWasm;
using static Tests.Checks;

namespace Tests
{
#if !WASM_NO_GUEST_PLUGINS
    static class Shapes
    {
        static Exception? Start(byte[] file)
        {
            return Fails(() =>
            {
                var module = new Module(file);
                Imports imports = new Kinds().AddTo(new Scene().AddTo(new Imports()));
                var plugin = new Instance(module, imports);
                if (module.ExportNames.Any(n => n.StartsWith("guest:echo/echo#", StringComparison.Ordinal)))
                    new Echo(plugin, canLack: true);
            });
        }

        public static void All(string folder)
        {
            string[] files = Directory.GetFiles(folder, "*.wasm");
            Is(files.Length >= 20, "plugins with other structs: " + files.Length);
            foreach (string file in files)
            {
                string name = Path.GetFileNameWithoutExtension(file);
                Exception? e = Start(File.ReadAllBytes(file));
                if (name.StartsWith("good-", StringComparison.Ordinal))
                    Is(e == null, name + ": " + e?.Message);
                else
                    Is(
                        e is WasmTrap trap
                            && trap.Kind == TrapKind.Unlinkable
                            && e.Message.Contains("made for another version of the game: the ")
                            && name.StartsWith("bad-" + e.Message.Split(' ')[12], StringComparison.Ordinal),
                        name + ": " + (e == null ? "no error" : e.Message)
                    );
            }
            Same(
                Start(File.ReadAllBytes(Path.Combine(folder, "bad-blow-order.wasm")))?.Message,
                "the plugin was made for another version of the game: the struct blow has points:s32 who:foe there, and here who:foe points:s32. Make the plugin anew, or let the game keep the old one and give the new one another name",
                "what the game says of a struct that changed"
            );
            Damaged(files.Select(File.ReadAllBytes).ToArray());
            Deep();
        }

        // What it takes to compare the types when a plugin starts: with the section, and with its name spoiled so that nobody reads it.
        public static void Time(string name, byte[] file)
        {
            var spoiled = (byte[])file.Clone();
            for (int at; (at = Place(spoiled)) >= 0; )
                spoiled[at] = (byte)'x';
            double[] best = { double.MaxValue, double.MaxValue };
            Module[] both = { new Module(file), new Module(spoiled) };
            for (int i = 0; i < 400; i++)
            {
                Imports imports = new Kinds().AddTo(new Imports());
#if !WASM_NO_WASI
                new Wasi().AddTo(imports, both[i % 2]);
#endif
#if !WASM_NO_LOWERED && !WASM_NO_PIECES
                PocketWasm.Lowered.AddTo(imports);
#endif
                var clock = System.Diagnostics.Stopwatch.StartNew();
                new Instance(both[i % 2], imports);
                best[i % 2] = Math.Min(best[i % 2], clock.Elapsed.TotalMilliseconds);
            }
            Console.WriteLine(
                name
                    + ", a start: "
                    + (best[0] * 1000).ToString("F0")
                    + " us, and "
                    + (best[1] * 1000).ToString("F0")
                    + " us without a look at the types"
            );
        }

        // An instance makes a trap of each error, so one in the reader of the section would look like a refusal.
        static bool IsWord(Exception e)
        {
            return e is WasmTrap && e.Message.Contains("made for another version of the game: the ");
        }

        // Whatever stands in the section, a plugin starts or hears that a type has changed.
        static void Damaged(byte[][] files)
        {
            var random = new Random(11);
            int began = 0,
                refused = 0;
#if UNITY_WEBGL
            // What these leave behind has to fit into one page.
            const int rounds = 2000;
#else
            const int rounds = 20000;
#endif
            for (int i = 0; i < rounds; i++)
            {
                var file = (byte[])files[random.Next(files.Length)].Clone();
                int from = Place(file);
                if (from < 0)
                    continue;
                for (int k = random.Next(1, 4); k > 0; k--)
                    file[random.Next(from + 14, file.Length)] = (byte)(
                        random.Next(3) == 0 ? random.Next(256) : random.Next(0x60, 0x80)
                    );
                Exception? e = Start(file);
                if (e == null)
                    began++;
                else if (IsWord(e))
                    refused++;
                else
                    Is(false, "a damaged section: " + e);
            }
            Is(
                began > rounds / 10 && refused > rounds / 10,
                "damaged sections: " + began + " plugins began, " + refused + " did not"
            );
        }

        static int Place(byte[] file)
        {
            return Encoding.ASCII.GetString(file).IndexOf("component-type", StringComparison.Ordinal);
        }

        // ---- sections that nobody would make who means well

        static byte[] Text(string s)
        {
            return Number(s.Length).Concat(Encoding.ASCII.GetBytes(s)).ToArray();
        }

        static byte[] Number(int x)
        {
            return new[] { (byte)(x | 128), (byte)(x >> 7 | 128), (byte)(x >> 14 | 128), (byte)(x >> 21) };
        }

        // The number of a type, which has a sign.
        static byte[] Type(int x)
        {
            return Number(x);
        }

        static byte[] Join(params byte[][] all)
        {
            return all.SelectMany(one => one).ToArray();
        }

        static byte[] Sized(byte[] what)
        {
            return Join(Number(what.Length), what);
        }

        // A plugin that uses the function last of the scene, whose types are these declarations.
        static byte[] With(byte[] plugin, int count, byte[] declarations)
        {
            byte[] world = Join(
                new byte[] { 0x41, 2, 1, 0x42 },
                Number(count),
                declarations,
                new byte[] { 3, 0 },
                Text("guest:scene/scene"),
                new byte[] { 5, 0 }
            );
            byte[] component = Join(
                Text("component-type"),
                new byte[] { 0, (byte)'a', (byte)'s', (byte)'m', 13, 0, 1, 0, 7 },
                Sized(Join(Number(1), world))
            );
            return Join(plugin, new byte[] { 0 }, Sized(component));
        }

        static void Deep()
        {
            byte[] bare = new byte[]
            {
                0,
                (byte)'a',
                (byte)'s',
                (byte)'m',
                1,
                0,
                0,
                0,
                // A type from one number to nothing, the import, and a memory.
                1,
                5,
                1,
                0x60,
                1,
                0x7F,
                0,
            };
            byte[] import = Join(Number(1), Text("guest:scene/scene"), Text("last"), new byte[] { 0, 0 });
            byte[] plugin = Join(
                bare,
                new byte[] { 2 },
                Sized(import),
                new byte[] { 5, 3, 1, 0, 1, 7 },
                Sized(Join(Number(1), Text("memory"), new byte[] { 2, 0 }))
            );
            Is(Start(plugin) == null, "a plugin made by hand: " + Start(plugin)?.Message);
            // Four times in each other a list that says it is as long as the rest of the file, and zeros.
            byte[] says(byte[] inside) => Join(new byte[] { 0x41 }, Number(inside.Length), inside);
            byte[] long_ = Join(
                new byte[8],
                new byte[] { 7, 0, 0 },
                says(
                    Join(
                        new byte[] { 1 },
                        says(Join(new byte[] { 1 }, says(Join(new byte[] { 1 }, says(new byte[1000000])))))
                    )
                )
            );
            byte[] large = Join(plugin, new byte[] { 0 }, Sized(Join(Text("component-type:x"), long_)));
            Start(large);
            long before = GC.GetAllocatedBytesForCurrentThread();
            Is(Start(large) == null, "a plugin with a long list that is none");
            before = GC.GetAllocatedBytesForCurrentThread() - before;
            Is(before < 20L * large.Length, "a file of " + large.Length + " bytes makes C# ask for " + before);
            byte[] last(int type) =>
                Join(
                    new byte[] { 1, 0x40, 0, 0 },
                    Type(type),
                    new byte[] { 4, 0 },
                    Text("last"),
                    new byte[] { 1 },
                    Number(type + 1)
                );

            // The struct as the game has it, then one with another name for its field.
            byte[] blow(string field) =>
                Join(
                    new byte[] { 4, 0 },
                    Text("foe"),
                    new byte[] { 3, 1 },
                    new byte[] { 1, 0x69 },
                    Type(0),
                    new byte[] { 1, 0x72, 2 },
                    Text("who"),
                    Type(1),
                    Text(field),
                    new byte[] { 0x7A },
                    new byte[] { 4, 0 },
                    Text("blow"),
                    new byte[] { 3, 0 },
                    Number(2),
                    last(3)
                );
            Is(
                Start(With(plugin, 6, blow("points"))) == null,
                "a section made by hand: " + Start(With(plugin, 6, blow("points")))?.Message
            );
            Is(Start(With(plugin, 6, blow("hits"))) is WasmTrap, "a section made by hand, with another struct");

            // Lists of lists, structs in structs, each one that has the one before in it a hundred times, and a type that names itself.
            const int many = 30000;
            byte[] lists = Join(
                Enumerable
                    .Range(0, many)
                    .Select(i => Join(new byte[] { 1, 0x70 }, i == 0 ? new byte[] { 0x7A } : Type(i - 1)))
                    .Append(last(many - 1))
                    .ToArray()
            );
            byte[] structs = Join(
                Enumerable
                    .Range(0, many)
                    .Select(i =>
                        Join(
                            new byte[] { 1, 0x72, 1 },
                            Text("a"),
                            i == 0 ? new byte[] { 0x7A } : Type(i * 2 - 1),
                            new byte[] { 4, 0 },
                            Text("s" + i),
                            new byte[] { 3, 0 },
                            Number(i * 2)
                        )
                    )
                    .Append(last(many * 2 - 1))
                    .ToArray()
            );
            byte[] wide = Join(
                Enumerable
                    .Range(0, 300)
                    .Select(i =>
                        Join(
                            new byte[] { 1, 0x72, 100 },
                            Join(
                                Enumerable
                                    .Range(0, 100)
                                    .Select(k => Join(Text("f"), i == 0 ? new byte[] { 0x7A } : Type(i - 1)))
                                    .ToArray()
                            )
                        )
                    )
                    .Append(last(299))
                    .ToArray()
            );
            byte[] itself = Join(new byte[] { 1, 0x70 }, Type(0), last(0));
            byte[] fields = Join(
                new byte[] { 1, 0x72 },
                Number(200000),
                Join(Enumerable.Range(0, 200000).Select(k => Join(Text("field"), new byte[] { 0x7A })).ToArray()),
                new byte[] { 4, 0 },
                Text("blow"),
                new byte[] { 3, 0 },
                Number(0),
                last(1)
            );
            // One name of 30,000 letters, and lists of it in 6 bytes each.
            byte[] named = Join(
                new byte[] { 4, 0 },
                Text(new string('n', 30000)),
                new byte[] { 3, 1 },
                Join(Enumerable.Range(0, 200000).Select(k => Join(new byte[] { 1, 0x70 }, Type(0))).ToArray()),
                last(200000)
            );
            // A struct with 100,000 fields of the type with the long name: 3 GB of text, from a file of 1 MB.
            byte[] times = Join(
                new byte[] { 4, 0 },
                Text(new string('n', 30000)),
                new byte[] { 3, 1 },
                new byte[] { 1, 0x72 },
                Number(100000),
                Join(Enumerable.Range(0, 100000).Select(k => Join(Text("f"), Type(0))).ToArray()),
                last(1)
            );
            // Components in components, a hundred thousand deep.
            byte[] components = Join(Enumerable.Repeat(new byte[] { 1, 0x41, 1 }, 100000).ToArray());
            foreach (
                (string name, int count, byte[] what) in new[]
                {
                    ("lists", many + 2, lists),
                    ("structs", many * 2 + 2, structs),
                    ("wide", 302, wide),
                    ("itself", 3, itself),
                    ("named", 200003, named),
                    ("times", 4, times),
                    ("fields", 4, fields),
                    ("components", 1, components),
                }
            )
            {
                byte[] harm = With(plugin, count, what);
                var watch = System.Diagnostics.Stopwatch.StartNew();
                Exception? e = Start(harm);
                Is(
                    e == null || IsWord(e) && e.Message.Length < 1300,
                    "a section to do harm, " + name + ": " + (e == null ? "" : e.Message.Length + " " + e.Message)
                );
                Is(
                    watch.ElapsedMilliseconds < 1000,
                    "a section to do harm, " + name + ": " + watch.ElapsedMilliseconds + " ms"
                );
            }
        }
    }
#endif
}
