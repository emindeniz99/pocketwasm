// Runs programs for WASI and writes what they did, for a comparison with v8.mjs: attack programs LIST OUT [PART OF V8].
// V8: what v8.mjs wrote. A program that it calls endless gets little fuel.
// LIST: a file with one program in each line, then its arguments, separated by tabs; "<FILE" is its standard input. OUT gets a line for each: name, end, bytes and hash of what it wrote. The output itself: OUT.N, N the number of the line.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using PocketWasm;

static class Programs
{
    // Rust's tests print "finished in 0.12s".
    static byte[] WithoutTimes(byte[] said)
    {
        const string words = "finished in ";
        var r = new MemoryStream();
        for (int i = 0; i < said.Length; i++)
        {
            r.WriteByte(said[i]);
            int k = 0;
            while (k < words.Length && i >= words.Length - 1 && said[i - words.Length + 1 + k] == words[k])
                k++;
            if (k == words.Length)
                while (i + 1 < said.Length && said[i + 1] != (byte)'s')
                    i++;
        }
        return r.ToArray();
    }

    public static int Run(string[] a)
    {
#if !WASM_NO_WASI
        string[] lines = File.ReadAllLines(a[1]);
        int part = a.Length > 3 ? int.Parse(a[3]) : 0,
            of = a.Length > 4 ? int.Parse(a[4]) : 1;
        var endless = new HashSet<string>();
        if (a.Length > 5)
            foreach (string line in File.ReadAllLines(a[5]))
                if (line.IndexOf("\tendless\t") > 0)
                    endless.Add(line.Substring(0, line.IndexOf('\t')));
        using (var o = new StreamWriter(a[2]))
            for (int i = part; i < lines.Length; i += of)
            {
                string[] p = lines[i].Split('\t');
                byte[] input = new byte[0];
                string[] arguments = p;
                if (p[p.Length - 1].StartsWith("<"))
                {
                    input = File.ReadAllBytes(p[p.Length - 1].Substring(1));
                    Array.Resize(ref arguments, p.Length - 1);
                }
                arguments = (string[])arguments.Clone();
                arguments[0] = "main";
                var all = new MemoryStream();
                int at = 0;
                var w = Stopwatch.StartNew();
                string end;
                long steps = 0,
                    fuel = endless.Contains(i.ToString()) ? 300000000 : 40000000000;
                Store store = null;
                try
                {
                    var module = new Module(File.ReadAllBytes(p[0]));
                    var wasi = new Wasi
                    {
                        Arguments = arguments,
                        Now = () => 1700000000000000000,
                        Random = b =>
                        {
                            for (int k = 0; k < b.Length; k++)
                                b[k] = (byte)(k * 7 + 1);
                        },
                        Write = (s, b) =>
                        {
                            if (all.Length < 50000000)
                                all.Write(b, 0, b.Length);
                        },
                        Read = most =>
                        {
                            var r = new byte[Math.Min(most, input.Length - at)];
                            Array.Copy(input, at, r, 0, r.Length);
                            at += r.Length;
                            return r;
                        },
                    };
                    store = new Store(
                        new Limits
                        {
                            Fuel = fuel,
                            Bytes = 1 << 30,
                            Registers = 1 << 20,
                            Depth = 1 << 16,
                        }
                    );
                    Function main = new Instance(module, wasi.AddTo(new Imports(), module), store).Function("_start");
                    Paused.Of(main, store);
                    try
                    {
                        Paused.Call(main, new long[0], null, fuel);
                        end = "exit 0";
                    }
                    catch (WasmTrap e) when (e.Kind == TrapKind.Exit)
                    {
                        end = "exit " + e.Code;
                    }
                }
                catch (WasmTrap e)
                {
                    end =
                        (e.Kind == TrapKind.Trap ? "trap " : e.Kind + " ")
                        + e.Message
                        + (
                            e.InnerException == null || e.InnerException is IndexOutOfRangeException
                                ? ""
                                : " BY " + e.InnerException
                        );
                }
                catch (Exception e)
                {
                    end = "EXCEPTION " + e.ToString().Replace("\n", " ");
                }
                if (store != null)
                    steps = fuel - store.Fuel;
                byte[] said = all.ToArray();
                said = WithoutTimes(said);
                uint h = 2166136261;
                foreach (byte b in said)
                    h = unchecked((h ^ b) * 16777619);
                File.WriteAllBytes(a[2] + "." + i, said);
                o.Write(
                    i
                        + "\t"
                        + lines[i]
                        + "\t"
                        + end
                        + "\t"
                        + said.Length
                        + "\t"
                        + h.ToString("x8")
                        + "\t"
                        + w.ElapsedMilliseconds
                        + "\t"
                        + steps
                        + "\n"
                );
                o.Flush();
            }
        return 0;
#else
        return 2;
#endif
    }
}
