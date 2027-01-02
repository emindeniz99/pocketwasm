// Runs components of programs for WASI with the plugins of plugins/components: programs FOLDER WASI2.wasm WASI3.wasm WASI3-FOR-TESTS.wasm EMPTY [-known LIST] [START...] or [damage COUNT SEED]. FOLDER is what prepare.py prints. The tests of 0.3 have a plugin of their own, whose folder has another name. Those of sockets have sockets3.wasm too, which lies beside WASI3.wasm. EMPTY is a folder that this may fill. START: only programs whose names begin so.
// Also a program for il2cpp, so C# 9 and .NET Standard 2.1 only.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using PocketWasm;

static class Program
{
    static Module system;

    // plugins/files/files.wasm, or the file that FILES_WASM names.
    public static Module FileSystem([System.Runtime.CompilerServices.CallerFilePath] string here = "")
    {
        return system = system
            ?? new Module(
                File.ReadAllBytes(
                    System.Environment.GetEnvironmentVariable("FILES_WASM")
                        ?? Path.Combine(Path.GetDirectoryName(here), "../../plugins/files/files.wasm")
                )
            );
    }

    static string[] Texts(string s)
    {
        if (s.Length == 0)
            return new string[0];
        string[] r = s.Split(',');
        for (int i = 0; i < r.Length; i++)
            r[i] = Encoding.UTF8.GetString(Convert.FromBase64String(r[i]));
        return r;
    }

    // Whether this build can run a program: those for 0.3 need async. They are 3-NAME, and ours rust-NAME-3-HASH.
    static bool Runs(string name)
    {
#if WASM_NO_ASYNC
        return !name.StartsWith("3-", StringComparison.Ordinal)
            && !(
                name.StartsWith("rust-", StringComparison.Ordinal)
                && name.IndexOf("-3-", StringComparison.Ordinal) > 0
            );
#else
        return true;
#endif
    }

    static int Main(string[] a)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        var two = new ComponentFile(File.ReadAllBytes(a[1]));
#if WASM_NO_ASYNC
        ComponentFile[] usual =  { two },
            official = usual;
#else
        ComponentFile[] usual =  { two, new ComponentFile(File.ReadAllBytes(a[2])) },
            official =  { two, new ComponentFile(File.ReadAllBytes(a[3])) };
#endif
        if (a.Length > 5 && a[5] == "damage")
            return Damage(a, int.Parse(a[6]), int.Parse(a[7]));
        var known = new Dictionary<string, string>();
        var starts = new List<string>();
        for (int i = 5; i < a.Length; i++)
            if (a[i] != "-known")
                starts.Add(a[i]);
            else
                foreach (string line in File.ReadAllLines(a[++i]))
                    if (line.Length > 0 && line[0] != '#' && Runs(line))
                        known.Add(line.Split(' ')[0], line);
        int passed = 0,
            failed = 0,
            expected = 0;
        foreach (string line in File.ReadAllLines(Path.Combine(a[0], "list.txt")))
        {
            string[] p = line.Split('\t');
            if (!Runs(line))
                continue;
            if (starts.Count > 0 && !starts.Exists(x => p[0].StartsWith(x, StringComparison.Ordinal)))
                continue;
            string folder = Path.Combine(a[4], p[0]);
            Directory.CreateDirectory(folder);
            ComponentFile[] between = p[0].StartsWith("3-", StringComparison.Ordinal) ? official : usual;
            if (p[0].StartsWith("3-sockets-", StringComparison.Ordinal))
                between = new[]
                {
                    two,
                    official[1],
                    new ComponentFile(File.ReadAllBytes(Path.Combine(Path.GetDirectoryName(a[2]), "sockets3.wasm"))),
                };
            // Whole, and in small steps.
            string wrong = One(a[0], p, between, Path.Combine(folder, "whole"), 1000000),
                its = One(a[0], p, between, Path.Combine(folder, "steps"), 997);
            wrong = wrong ?? (its == null ? null : "in steps: " + its);
            if (p[0].StartsWith("rust-forgets", StringComparison.Ordinal))
                wrong = wrong ?? Forgets(Path.Combine(a[0], p[0]), between, Path.Combine(folder, "ends"));
            if (known.Remove(p[0]))
            {
                if (wrong != null)
                {
                    expected++;
                    continue;
                }
                wrong = "passes, but the list says it fails";
            }
            if (wrong == null)
                passed++;
            else
            {
                failed++;
                Console.WriteLine("WRONG " + p[0] + ": " + wrong);
            }
        }
        if (starts.Count == 0)
            foreach (var one in known)
            {
                failed++;
                Console.WriteLine("no such program: " + one.Key);
            }
        Console.WriteLine(passed + " programs pass, " + failed + " fail, " + expected + " fail for a known reason");
        return failed == 0 ? 0 : 1;
    }

    // Our program for both versions, with some bytes changed in it or in the plugin. Whatever it does with the functions of the game, it ends in a WasmTrap, soon.
    static int Damage(string[] a, int count, int seed)
    {
        var files = new List<byte[]>();
        foreach (string line in File.ReadAllLines(Path.Combine(a[0], "list.txt")))
            if (line.StartsWith("rust-hello", StringComparison.Ordinal))
                files.Add(File.ReadAllBytes(Path.Combine(a[0], line.Split('\t')[0])));
        if (files.Count == 0)
        {
            Console.WriteLine(
                "NOT TRIED: damaged programs, because rustc or its targets for WASI 0.2 and 0.3 are not there"
            );
            return 0;
        }
        byte[][] plugins = { File.ReadAllBytes(a[1]), File.ReadAllBytes(a[2]) };
        var random = new Random(seed);
        int wrong = 0,
            ends = 0,
            traps = 0,
            refused = 0;
        double slowest = 0;
        for (int i = 0; i < count; i++)
        {
            int which = i % files.Count;
            var program = (byte[])files[which].Clone();
            var plugin = (byte[])plugins[which].Clone();
            byte[] target = random.Next(3) == 0 ? plugin : program;
            for (int k = random.Next(1, 4); k > 0; k--)
                target[random.Next(8, target.Length)] = (byte)random.Next(256);
            string folder = Path.Combine(a[4], "damage" + i);
            Directory.CreateDirectory(folder);
            var watch = Stopwatch.StartNew();
            var services = new Services
            {
                Files = FileSystem(),
                Folder = folder,
                Sleep = (call, time) => System.Threading.Thread.Sleep((int)Math.Min(40, time / 1000000 + 1)),
                MaxBytes = 1 << 20,
            };
            try
            {
                var limits = new Limits { Fuel = 20000000, Bytes = 32 << 20 };
                bool check = random.Next(4) > 0;
                ComponentInstance one = ComponentInstance.Start(
                    services,
                    new ComponentFile(program, check),
                    new[] { new ComponentFile(plugin, check) },
                    new ComponentImports { MissingFunctionsTrap = true },
                    limits
                );
                one.RunProgram();
                ends++;
            }
            catch (WasmTrap e)
            {
                if (e.Kind >= TrapKind.Trap)
                    traps++;
                else
                    refused++;
            }
            catch (Exception e)
            {
                wrong++;
                Console.WriteLine("WRONG " + i + ": " + e);
            }
            services.Close();
            Directory.Delete(folder, true);
            slowest = Math.Max(slowest, watch.Elapsed.TotalSeconds);
        }
        Console.WriteLine(
            count
                + " damaged: "
                + refused
                + " refused, "
                + traps
                + " stopped, "
                + ends
                + " ran to an end, "
                + wrong
                + " wrong, the slowest took "
                + slowest.ToString("0.0")
                + " s"
        );
        return wrong == 0 ? 0 : 1;
    }

    sealed class Sleeper
    {
        public long Until;
        public Pending Call;
    }

    // The program leaves a file open. RunProgram ends when it is on the disk, and nobody has closed the services yet.
    static string Forgets(string file, ComponentFile[] between, string folder)
    {
        string copy = folder + "-copy";
        Directory.CreateDirectory(folder);
        Directory.CreateDirectory(copy);
        var services = new Services { Files = FileSystem(), Folder = folder };
        int code = ComponentInstance.Start(services, new ComponentFile(File.ReadAllBytes(file)), between).RunProgram();
        foreach (string one in Directory.GetFiles(folder))
            File.WriteAllBytes(Path.Combine(copy, Path.GetFileName(one)), Raw.Read(one));
        services.Close();
        var next = new Services { Files = FileSystem(), Folder = copy };
        byte[] kept = next.ReadFile("kept.txt");
        next.Close();
        string has = kept == null ? "nothing" : Encoding.UTF8.GetString(kept);
        return code == 0 && has == "until the end" ? null : "ends with " + code + " and the disk has " + has;
    }

    // A client of the program: sends this, says that there is no more, and gets all that comes.
    static string Talk(int port, string what)
    {
        using (var one = new System.Net.Sockets.TcpClient(System.Net.Sockets.AddressFamily.InterNetwork))
        {
            one.Connect("127.0.0.1", port);
            byte[] bytes = Encoding.UTF8.GetBytes(what);
            one.GetStream().Write(bytes, 0, bytes.Length);
            return new StreamReader(one.GetStream()).ReadToEnd();
        }
    }

    static string One(string from, string[] p, ComponentFile[] between, string folder, long steps)
    {
        var said = new StringBuilder();
        var sleepers = new List<Sleeper>();
        byte[] reads = Encoding.UTF8.GetBytes(p[6].Length == 0 ? "" : Texts(p[6])[0]);
        int read = 0;
        var services = new Services
        {
            Files = FileSystem(),
            Arguments = Texts(p[4]),
            Environment = Texts(p[5]),
            Write = (stream, bytes) => said.Append(stream == 1 ? "" : "2:").Append(Encoding.UTF8.GetString(bytes)),
            Read = most =>
            {
                var r = new byte[Math.Min(most, reads.Length - read)];
                Array.Copy(reads, read, r, 0, r.Length);
                read += r.Length;
                return r;
            },
            Sleep = (call, time) =>
                sleepers.Add(
                    new Sleeper
                    {
                        Until = Stopwatch.GetTimestamp() + (long)(time / 1e9 * Stopwatch.Frequency) + 1,
                        Call = call.Later(),
                    }
                ),
        };
        if (p[1].Length > 0)
        {
            Directory.CreateDirectory(folder);
            services.Folder = folder;
            string start = Path.Combine(from, p[1]);
            foreach (string one in Directory.GetFiles(start, "*", SearchOption.AllDirectories))
                services.WriteFile(one.Substring(start.Length + 1).Replace('\\', '/'), File.ReadAllBytes(one));
        }
        var sockets = new Sockets();
        services.More = (s, imports) => sockets.AddTo(imports);
        string[] talk = p.Length > 7 ? Texts(p[7]) : new string[0];
        System.Threading.Tasks.Task<string> client = null;
        var watch = Stopwatch.StartNew();
        int code;
        try
        {
            var program = new ComponentFile(File.ReadAllBytes(Path.Combine(from, p[0])));
            ComponentInstance instance = ComponentInstance.Start(services, program, between);
            ComponentCall call = instance.Begin(instance.RunName);
            while (!call.Run(steps))
            {
                if (watch.Elapsed.TotalSeconds > 60)
                    return "does not end: " + said;
                if (!call.IsWaiting)
                    continue;
                sockets.Update();
                if (talk.Length > 0 && client == null && said.ToString().EndsWith("\n", StringComparison.Ordinal))
                {
                    int port = int.Parse(said.ToString().Split(':')[1]);
                    client = System.Threading.Tasks.Task.Run(() => Talk(port, talk[0]));
                    said.Clear();
                }
                for (int i = sleepers.Count - 1; i >= 0; i--)
                    if (sleepers[i].Until <= Stopwatch.GetTimestamp())
                    {
                        sleepers[i].Call.Done();
                        sleepers.RemoveAt(i);
                    }
            }
            code = call.Result is Case one && one.Index == 1 ? 1 : 0;
        }
        catch (WasmTrap e) when (e.Kind == TrapKind.Exit)
        {
            code = e.Code;
        }
        catch (WasmTrap e)
        {
            return e.Kind + " " + e.Message + ": " + said;
        }
        finally
        {
            services.Close();
            sockets.Clear();
        }
        if (talk.Length > 0 && (client == null || client.Result != talk[1]))
            return "the client got " + (client != null ? client.Result : "no place");
        string want = p[3].Length == 0 ? "" : Texts(p[3])[0];
        return code != int.Parse(p[2]) ? "ends with " + code + ": " + said
            : want.Length > 0 && said.ToString() != want ? "says " + said
            : null;
    }
}
