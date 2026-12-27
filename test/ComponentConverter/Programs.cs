// Runs programs for WASI 0.2 after the converter made modules of them: one program with a folder, or those of test/ComponentPrograms.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using WasmCore;
using WasmCore.Converted;
// The app that tries everything on a phone has the loader too, with the same names.
using Case = WasmCore.Converted.Case;
using ComponentCall = WasmCore.Converted.ComponentCall;
using ComponentInstance = WasmCore.Converted.ComponentInstance;

static class Programs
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
        return s.Length == 0
            ? new string[0]
            : s.Split(',').Select(x => Encoding.UTF8.GetString(Convert.FromBase64String(x))).ToArray();
    }

    static string One(string from, byte[] joined, string folder, string[] p)
    {
        var said = new StringBuilder();
        byte[] reads = Encoding.UTF8.GetBytes(p[6].Length == 0 ? "" : Texts(p[6])[0]);
        int read = 0;
        var sleepers = new List<(DateTime, Pending)>();
        var services = new Services
        {
            Files = FileSystem(),
            Arguments = Texts(p[4]),
            Environment = Texts(p[5]),
            Write = (stream, bytes) => said.Append(stream == 1 ? "" : "2:").Append(Encoding.UTF8.GetString(bytes)),
            Read = most =>
            {
                byte[] r = reads.Skip(read).Take(most).ToArray();
                read += r.Length;
                return r;
            },
            Sleep = (call, time) => sleepers.Add((DateTime.UtcNow.AddTicks(time / 100 + 1), call.Wait())),
        };
        if (p[1].Length > 0)
        {
            Directory.CreateDirectory(folder);
            services.Folder = folder;
            string start = Path.Combine(from, p[1]);
            foreach (string one in Directory.GetFiles(start, "*", SearchOption.AllDirectories))
                services.WriteFile(one.Substring(start.Length + 1), File.ReadAllBytes(one));
        }
        int code;
        try
        {
            Func<long, bool> run;
            Func<int> gives;
#if !WASM_NO_ASYNC
            // The official ones for 0.3 run without ConvertedComponent.cs.
            if (p[0].StartsWith("3-"))
            {
                Imports imports = services.AddTo(new Imports());
                var store = new Store();
                var tasks = new ComponentTasks(imports, store);
                tasks.Instance = new Instance(new Module(joined), imports, store);
                TaskCall task = tasks.Begin("wasi:cli/run@0.3.0#run");
                run = task.Run;
                gives = () => (int)task.Result;
            }
            else
#endif
            {
                var one = new ComponentInstance(new ComponentModule(joined), null, services);
                ComponentCall call = one.Begin(one.RunName);
                run = call.Run;
                gives = () => call.Result is Case end && end.Index == 1 ? 1 : 0;
            }
            while (!run(1000000))
                foreach (var sleeper in sleepers.Where(x => x.Item1 <= DateTime.UtcNow).ToArray())
                {
                    sleeper.Item2.Done();
                    sleepers.Remove(sleeper);
                }
            code = gives();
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
        }
        string want = p[3].Length == 0 ? "" : Texts(p[3])[0];
        return code != int.Parse(p[2]) ? "ends with " + code + ": " + said
            : want.Length > 0 && said.ToString() != want ? "says " + said
            : null;
    }

    public static int One(byte[] tool, byte[] wasi, byte[] program, string folder)
    {
        var services = new Services
        {
            Files = FileSystem(),
            Folder = folder,
            Write = (stream, bytes) => Console.Write(Encoding.UTF8.GetString(bytes)),
        };
        return new ComponentInstance(
            new ComponentModule(Program.Convert(tool, program, wasi)),
            null,
            services
        ).RunProgram();
    }

    // FOLDER is what test/ComponentPrograms/prepare.py prints, EMPTY is a folder that this may fill, KNOWN names those that fail with the loader too.
    public static int All(byte[] tool, byte[][] wasi, string from, string empty, string knownFile)
    {
        string[] known = File.ReadAllLines(knownFile).Select(x => x.Split(' ')[0]).ToArray();
        int passed = 0,
            expected = 0,
            wrong = 0;
        foreach (string line in File.ReadAllLines(Path.Combine(from, "list.txt")))
        {
            string[] p = line.Split('\t');
#if WASM_NO_ASYNC
            // Those for 0.3 are async.
            if (!p[0].StartsWith("1-") && !p[0].StartsWith("rust-hello-2"))
                continue;
#endif
            string problem;
            try
            {
                // The official tests of 0.3 want the plugin that names their folder so: the last one.
                byte[][] files = wasi.Where((x, i) => i == 0 || i == 2 == p[0].StartsWith("3-"))
                    .Prepend(File.ReadAllBytes(Path.Combine(from, p[0])))
                    .ToArray();
                byte[] made = Program.Convert(tool, p[0].StartsWith("3-"), files);
                problem = One(from, made, Path.Combine(empty, p[0]), p);
            }
            catch (WasmTrap e)
            {
                problem = e.Message;
            }
            if (problem == null)
                passed++;
            else if (known.Contains(p[0]))
                expected++;
            else
            {
                wrong++;
                Console.WriteLine("WRONG " + p[0] + ": " + problem);
            }
        }
        Console.WriteLine(
            passed + " converted programs pass, " + wrong + " fail, " + expected + " fail with the loader too"
        );
        return wrong;
    }
}
