// The bytes of a file: read and checked; run without the check; and called, against V8 and against the same call in short runs.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using PocketWasm;
using Module = PocketWasm.Module;
using Type = PocketWasm.Type;

namespace Fuzz
{
    static class Modules
    {
        public static Limits Small()
        {
            return new Limits
            {
                Fuel = 300000,
                Bytes = 32 << 20,
                Depth = 200,
                Registers = 1 << 14,
            };
        }

        public static void Good(WasmTrap e)
        {
            if (e.Kind == TrapKind.Engine || e.Kind == TrapKind.Limit && e.InnerException is OutOfMemoryException)
                throw new Found("a fault of the core", e);
        }

        public static Module Made(byte[] b, bool check = true)
        {
            try
            {
                var m = new Module(b, check, 16 << 20);
                _ = m.ExportNames;
                _ = m.ImportNames;
                return m;
            }
            catch (WasmTrap e)
            {
                if (check)
                    Good(e);
                return null;
            }
        }

        public static void Read(byte[] b)
        {
            // Twice the same: nothing stays from one to the next.
            Module one = Made(b);
            if (one == null != (Made(b) == null))
                throw new Found("the second time it says something else");
        }

        // Each function that it wants gives 7.
        static Imports Any(Module m)
        {
            var imports = new Imports();
            foreach (Item one in m.Imports)
                if (one.Kind == ExternKind.Function)
                    imports.Add(one.Module, one.Name, null, c => 7);
            return imports;
        }

        static bool IsNumber(int t)
        {
            return t >= Type.F64 && t <= Type.I32;
        }

        static readonly long[] Given =
        {
            0,
            1,
            -1,
            7,
            int.MinValue,
            65535,
            0x3FF0000000000000,
            long.MinValue,
            0x40490FDB,
        };

        static long[] Arguments(FuncType t, int turn)
        {
            var r = new List<long>();
            for (int i = 0; i < t.Params.Length; i++)
            {
                long x = Given[(turn * 3 + i) % Given.Length];
                r.Add(
                    t.Params[i] == Type.I32 || t.Params[i] == Type.F32 ? (int)x
                    : IsNumber(t.Params[i]) || t.Params[i] == Type.V128 ? x
                    : 0
                );
                if (t.Params[i] == Type.V128)
                    r.Add(x);
            }
            return r.ToArray();
        }

        // Without the check it may do anything but reach C#: each end is a WasmTrap, and it comes.
        public static void Unchecked(byte[] b)
        {
            Module m = Made(b, false);
            if (m == null)
                return;
            try
            {
                var one = new Instance(m, Any(m), new Store(Small()));
                foreach (string name in m.ExportNames.Take(8))
                    if (one.Export(name) is Function f)
                        try
                        {
                            f.Call(Arguments(f.Type, 0));
                        }
                        catch (WasmTrap) { }
                one.Store.Collect();
            }
            catch (WasmTrap) { }
            catch (Exception e)
            {
                throw new Found("a module that was not checked reaches C#", e);
            }
        }

        // What all calls did, or null when a limit ended one: V8 has others. simple: whether V8 can be asked.
        static string Run(Module m, bool parts, out bool simple)
        {
            simple = true;
            var r = new StringBuilder();
            var store = new Store(Small());
            Instance one;
            try
            {
                one = new Instance(m, Any(m), store);
            }
            catch (WasmTrap e)
            {
                Good(e);
                simple &= e.Kind != TrapKind.Limit && e.Kind != TrapKind.Unlinkable;
                return e.Kind == TrapKind.Limit ? null : "start";
            }
            int turn = 0;
            foreach (string name in m.ExportNames)
            {
                if (!(one.Export(name) is Function f))
                    continue;
                if (f.Type.Params.Any(t => !IsNumber(t)) || f.Type.Results.Any(t => !IsNumber(t)))
                    simple = false;
                if (++turn > 12)
                    break;
                long[] with = Arguments(f.Type, turn),
                    results = new long[f.Type.Results.Length * (f.Type.Results.Any(t => t == Type.V128) ? 2 : 1)];
                try
                {
                    if (parts)
                    {
                        Execution x = f.Begin(with);
                        for (int n = 1; !x.Run(n % 50 + 1); n++)
                            if (n > 20000)
                            {
                                x.Stop();
                                return null;
                            }
                        results = x.Results;
                    }
                    else
                        f.Call(with, results);
                    r.Append(name.Length).Append(':');
                    for (int i = 0; i < f.Type.Results.Length && simple; i++)
                        r.Append(Show(f.Type.Results[i], results[i])).Append(' ');
                    r.Append('\n');
                }
                catch (WasmTrap e)
                {
                    Good(e);
                    if (e.Kind == TrapKind.Limit || store.Refused)
                        return null;
                    r.Append(name.Length).Append(":trap\n");
                }
                if (store.Refused)
                    return null;
            }
            if (one.Items[2].Length > 0)
            {
                var memory = (Memory)one.Items[2][0];
                if (memory.Size < 1 << 22)
                    r.Append(memory.Pages).Append(' ').Append(Sum(memory.Read(0, (int)memory.Size)));
            }
            return r.ToString();
        }

        // Without the memory: V8 shows only one that is exported.
        static string Calls(string said)
        {
            return said == "start" ? said : said.Substring(0, said.LastIndexOf('\n') + 1);
        }

        static uint Sum(ReadOnlySpan<byte> bytes)
        {
            uint h = 17;
            foreach (byte b in bytes)
                h = unchecked((h ^ b) * 0x01000193);
            return h;
        }

        static string Show(int t, long x)
        {
            return t == Type.F32 && float.IsNaN(Bits.Float(x)) || t == Type.F64 && double.IsNaN(Bits.Double(x)) ? "nan"
                : t == Type.I32 || t == Type.F32 ? ((int)x).ToString()
                : x.ToString();
        }

        static Process v8;

        static string Ask(byte[] b, bool only)
        {
            if (v8 == null)
            {
                string script = Environment.GetEnvironmentVariable("V8") ?? throw new Found("V8: the path of v8.mjs");
                v8 = Process.Start(
                    new ProcessStartInfo("node", "--experimental-wasm-exnref --stack-size=2000 \"" + script + "\"")
                    {
                        RedirectStandardInput = true,
                        RedirectStandardOutput = true,
                    }
                );
            }
            v8.StandardInput.WriteLine((only ? "?" : "") + Convert.ToBase64String(b));
            v8.StandardInput.Flush();
            string line = v8.StandardOutput.ReadLine();
            if (line == null)
            {
                v8 = null;
                return "gone";
            }
            return line.Replace("\\n", "\n");
        }

        // A third opinion, for a module that only one of the two takes.
        static bool ToolsTake(byte[] b)
        {
            string file = Path.GetTempFileName();
            File.WriteAllBytes(file, b);
            try
            {
                using Process p = Process.Start(
                    new ProcessStartInfo(
                        "wasm-tools",
                        "validate -f=wasm3,custom-page-sizes,memory-control,-custom-descriptors,-threads " + file
                    )
                    {
                        RedirectStandardError = true,
                    }
                );
                p.StandardError.ReadToEnd();
                p.WaitForExit();
                return p.ExitCode == 0;
            }
            finally
            {
                File.Delete(file);
            }
        }

        public static void Against(byte[] b)
        {
            Module m = Made(b);
            if (m == null)
            {
                if (b.Length > 8 && Ask(b, true) != "refused" && ToolsTake(b))
                    throw new Found("V8 and wasm-tools take it");
                return;
            }
            string whole = Run(m, false, out bool simple),
                parts = Run(m, true, out _);
            if (whole != null && parts != null && whole != parts)
                throw new Found("in parts it gives something else:\n" + whole + "\n---\n" + parts);
            // Asked whether it may be run at all, where running it says nothing.
            string said = Ask(b, whole == null || !simple);
            if (said == "refused")
            {
                if (!ToolsTake(b))
                    throw new Found("V8 and wasm-tools refuse it");
            }
            else if (whole != null && simple && said != "gone" && said != "other" && said != Calls(whole))
                throw new Found("V8 gives something else:\n" + said + "\n--- here\n" + whole);
        }
    }
}
