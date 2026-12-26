// Runs programs for WASI 0.2 after join-component: programs FILE.wasm FOLDER, or those of test/ComponentPrograms: programs FOLDER JOINED EMPTY KNOWN. FOLDER is what test/ComponentPrograms/prepare.py prints, JOINED has a joined module for each, EMPTY is a folder that this may fill, KNOWN names those that fail with the loader too.
using System;
using System.IO;
using System.Linq;
using System.Text;
using WasmCore;

static class Programs
{
    static string[] Texts(string s)
    {
        return s.Length == 0
            ? new string[0]
            : s.Split(',').Select(x => Encoding.UTF8.GetString(Convert.FromBase64String(x))).ToArray();
    }

    static string One(string from, string joined, string folder, string[] p)
    {
        var said = new StringBuilder();
        byte[] reads = Encoding.UTF8.GetBytes(p[6].Length == 0 ? "" : Texts(p[6])[0]);
        int read = 0;
        var services = new Services
        {
            Arguments = Texts(p[4]),
            Environment = Texts(p[5]),
            Write = (stream, bytes) => said.Append(stream == 1 ? "" : "2:").Append(Encoding.UTF8.GetString(bytes)),
            Read = most =>
            {
                byte[] r = reads.Skip(read).Take(most).ToArray();
                read += r.Length;
                return r;
            },
            Sleep = (call, time) => System.Threading.Thread.Sleep((int)(time / 1000000) + 1),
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
            var module = new Module(File.ReadAllBytes(joined));
            string run = module.Exports.First(x => x.Name.StartsWith("wasi:cli/run@")).Name;
            code = (int)new Instance(module, services.AddTo(new Imports())).Call(run);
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

    static int Main(string[] a)
    {
        if (a.Length == 2)
        {
            var services = new Services
            {
                Folder = a[1],
                Write = (stream, bytes) => Console.Write(Encoding.UTF8.GetString(bytes)),
            };
            var module = new Module(File.ReadAllBytes(a[0]));
            string run = module.Exports.First(x => x.Name.StartsWith("wasi:cli/run@")).Name;
            try
            {
                return (int)new Instance(module, services.AddTo(new Imports())).Call(run);
            }
            catch (WasmTrap e) when (e.Kind == TrapKind.Exit)
            {
                return e.Code;
            }
        }
        string[] known = File.ReadAllLines(a[3]).Select(x => x.Split(' ')[0]).ToArray();
        int passed = 0,
            expected = 0,
            wrong = 0;
        foreach (string line in File.ReadAllLines(Path.Combine(a[0], "list.txt")))
        {
            string[] p = line.Split('\t');
            string joined = Path.Combine(a[1], p[0]);
            if (!File.Exists(joined))
                continue;
            string problem = One(a[0], joined, Path.Combine(a[2], p[0]), p);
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
            passed + " joined programs pass, " + wrong + " fail, " + expected + " fail with the loader too"
        );
        return wrong == 0 ? 0 : 1;
    }
}
