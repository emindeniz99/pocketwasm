// What keeps files on the device, while the n-th array fails: the loader, a saved start, and the files of programs. What was there before stays, or the new one is there whole.
using System;
using System.IO;
using System.Linq;
using System.Text;
using PocketWasm;

static class Files
{
    static int wrong,
        failures;
    static Action<string, string> say;

    static void Each(string name, Func<string, Action> prepare, Func<string, string> look)
    {
        for (int n = 1; ; n++)
        {
            string folder = Path.Combine(Path.GetTempPath(), "nomemory-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                Action what = prepare(folder);
                Exception e = null;
                Gate.Left = n;
                try
                {
                    what();
                }
                catch (Exception x)
                {
                    e = x;
                }
                bool over = Gate.Left > 0;
                Gate.Left = 0;
                if (over)
                {
                    string end = e == null ? look(folder) : e.ToString();
                    if (end != null)
                        say(name + " without a failure", end);
                    break;
                }
                failures++;
                // The game asked for it, so the exception of .NET may pass as it is, but nothing else that says of a fault.
                if (
                    e != null
                    && !(e is OutOfMemoryException)
                    && !(e is WasmTrap t && t.Kind != TrapKind.Engine)
                    && !(e is IOException)
                )
                    say(name + " ends in something else", "array " + n + ": " + e);
                // Without memory for a file that is there, the start goes on without the file.
                if (name == "a saved start again" && e != null && e.ToString().Contains("KeptFile.Read("))
                    say(name + " needs its file", "array " + n + ": " + e);
                string said;
                try
                {
                    said = look(folder);
                }
                catch (Exception x)
                {
                    said = x.ToString();
                }
                if (said != null)
                    say(name + " is damaged", "array " + n + ": " + said + "\n" + e);
            }
            finally
            {
                Directory.Delete(folder, true);
            }
        }
    }

    static byte[] Numbered(int number)
    {
        return new Build().Type("", "i").Function(0, null, 0x41, Build.S(number)).Export("f", 0, 0).Bytes();
    }

    public static void Run(string files, Action<string, string> report)
    {
        say = report;
        Each(
            "the loader",
            folder =>
            {
                new Loader(folder, (a, b, c) => true).Keep("m", 1, Numbered(1));
                return () => new Loader(folder, (a, b, c) => true).Keep("m", 2, Numbered(2));
            },
            folder =>
            {
                Module m = new Loader(folder, (a, b, c) => true).Find("m", 1);
                long got = m == null ? 0 : new Instance(m).Call("f");
                return got == 1 || got == 2 ? null : "neither version is there";
            }
        );
        var counting = new Module(
            new Build()
                .Type("", "i")
                .Add(6, 0x7F, 1, 0x41, 0, 0x0B)
                .Function(0, null, 0x23, 0, 0x41, 1, 0x6A, 0x24, 0, 0x23, 0)
                .Export("f", 0, 0)
                .Bytes()
        );
        Func<string, Instance> starts = folder =>
            new SavedStart(Path.Combine(folder, "s"), 5).Start(counting, null, () => new Store(), x => x.Call("f"));
        Each(
            "a saved start",
            folder => () => starts(folder),
            folder => starts(folder).Call("f") == 2 ? null : "it starts wrong"
        );
        Each(
            "a saved start again",
            folder =>
            {
                starts(folder);
                return () => starts(folder);
            },
            folder => starts(folder).Call("f") == 2 ? null : "it starts wrong"
        );
#if !WASM_NO_SERVICES && !WASM_NO_FILES
        if (files != null)
        {
            var module = new Module(File.ReadAllBytes(files));
            Func<string, Services> open = folder => new Services { Files = module, Folder = folder };
            byte[] old = Encoding.UTF8.GetBytes(new string('a', 3000)),
                now = Encoding.UTF8.GetBytes(new string('b', 5000));
            Func<string, string> look = folder =>
            {
                Services s = open(folder);
                byte[] a = s.ReadFile("save"),
                    b = s.ReadFile("other");
                s.Close();
                return b == null || !b.SequenceEqual(old) ? "the other file is not what it was"
                    : a == null || !a.SequenceEqual(old) && !a.SequenceEqual(now) ? "neither the old nor the new save"
                    : null;
            };
            Action<string> before = folder =>
            {
                Services s = open(folder);
                s.WriteFile("save", old);
                s.WriteFile("other", old);
                s.Close();
            };
            Each(
                "a file that is written",
                folder =>
                {
                    before(folder);
                    return () =>
                    {
                        Services s = open(folder);
                        try
                        {
                            s.WriteFile("save", now);
                        }
                        finally
                        {
                            // The game goes on with the same Services after the failure.
                            int left = Gate.Left;
                            Gate.Left = 0;
                            byte[] a = s.ReadFile("save");
                            if (a == null || !a.SequenceEqual(old) && !a.SequenceEqual(now))
                                say("the same Services after a failure", "neither the old nor the new save");
                            s.WriteFile("save", now);
                            if (!s.ReadFile("save").SequenceEqual(now))
                                say("the same Services after a failure", "it writes no more");
                            Gate.Left = left;
                            s.Close();
                        }
                    };
                },
                look
            );
            Each(
                "a file that is read",
                folder =>
                {
                    before(folder);
                    return () =>
                    {
                        Services s = open(folder);
                        try
                        {
                            s.ReadFile("save");
                            s.FileNames();
                        }
                        finally
                        {
                            s.Close();
                        }
                    };
                },
                look
            );
        }
#endif
        Console.WriteLine("files: " + failures + " arrays failed");
    }
}
