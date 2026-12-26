// app ROUNDS KIND=FILE...: the best time of a program of another language, in milliseconds. KIND: wasi, moonbit, dart, teavm, entry (an exported function without arguments).
using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using WasmCore;
using WasmCore.Languages;

static class Program
{
    static int Main(string[] a)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        for (int k = 1; k < a.Length; k++)
        {
            string[] p = a[k].Split('=');
            byte[] file = File.ReadAllBytes(p[1]);
            double read = 1e9, start = 1e9, run = 1e9;
            long steps = 0, bytes = 0;
            string text = "";
            for (int i = 0; i < int.Parse(a[0]); i++)
            {
                var said = new StringBuilder();
                var limits = new Limits { Fuel = 1L << 50, Bytes = 2000L << 20 };
                var w = Stopwatch.StartNew();
                var module = new Module(file);
                double t = w.Elapsed.TotalMilliseconds; read = Math.Min(read, t);
                var store = new Store(limits);
                var imports = new Imports { MissingFunctionsTrap = true };
#if WASM_LOWERED
                Lowered.AddTo(imports); if (Environment.GetEnvironmentVariable("NOGC") != null) imports.Add("lower", "roots", "iiiii:i", c => -1);
#endif
                Action<Instance> go;
                Action<string> print = s => said.Append(s).Append('\n');
                if (p[0] == "pipe") { byte[] input = File.ReadAllBytes(p[2]); int at = 0; var made = new MemoryStream(); var wasi = new Wasi { Arguments = new[] { "x" }, Write = (s, b) => { made.Write(b); if (s == 2 || b.Length < 100) said.Append(Encoding.UTF8.GetString(b)); }, Read = n => { n = Math.Min(n, input.Length - at); byte[] r = input.AsSpan(at, n).ToArray(); at += n; return r; } }; wasi.AddTo(imports, module); go = x => { Wasi.Run(x); said.Append(made.Length); }; }
                else if (p[0] == "lower") { byte[] input = File.ReadAllBytes(p[2]); go = x => { x.Memory.Write((int)x.Call("room", input.Length), input); int at = (int)x.Call("lower", input.Length, 512, 0, 0); said.Append(x.Memory.ReadInt(at + 4)); }; }
                else if (p[0] == "wasi") { var wasi = new Wasi { Arguments = new[] { "x" }, Write = (s, b) => said.Append(Encoding.UTF8.GetString(b)) }; wasi.AddTo(imports, module); go = x => Wasi.Run(x); }
                else if (p[0] == "dart") { var dart = new Dart(limits) { Print = print }; store = dart.Store; dart.AddTo(imports, module); go = x => { dart.Run(x); while (dart.IsWaiting) dart.Update(); }; }
                else if (p[0] == "teavm") { var java = new TeaVm(store) { Print = (s, e) => print(s) }; java.AddTo(imports, module, File.ReadAllBytes("csharp-wasm-core-tests/languages/out/teavm.wasm"));
#if LOWERED_BRIDGE
                    imports.Add("env", "memory", new Memory(store, 1024));
#endif
                    go = x => java.Run(x); }
                else if (p[0] == "moonbit") { MoonBit.AddTo(imports, print); go = x => x.Call("_start"); }
                else { imports.Add("wave", "fs_write", "iii:i", c => 0); go = x => said.Append(x.Call("entry")); }
                w.Restart();
                var instance = new Instance(module, imports, store);
#if LOWERED_BRIDGE
                Bridge.Of_ = instance;
#endif
                t = w.Elapsed.TotalMilliseconds; start = Math.Min(start, t);
                w.Restart();
                try { go(instance); } catch (WasmTrap e) { said.Append(e.Kind + ": " + e); }
                t = w.Elapsed.TotalMilliseconds; run = Math.Min(run, t);
                steps = limits.Fuel - store.Fuel; bytes = instance.Memory == null ? store.BytesUsed : store.BytesUsed - instance.Memory.Size + instance.Memory.BytesHeld;
                text = said.ToString();
            }
            uint hash = 0;
            foreach (char c in text) hash = hash * 31 + c;
            Console.WriteLine(Path.GetFileName(p[1]) + (p.Length > 2 ? " " + Path.GetFileName(p[2]) : "") + "\tread " + read.ToString("F1") + "\tstart " + start.ToString("F1") + "\trun " + run.ToString("F1") + " ms\t" + steps / 1000 + " k steps\t" + bytes / 1024 + " KB\toutput " + text.Length + " " + hash.ToString("x"));
            if (text.Contains("Trap: ")) Console.WriteLine(text);
        }
        return 0;
    }
}
