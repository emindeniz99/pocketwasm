using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using PocketWasm;
static class Program {
  static int Main(string[] a) {
    var w = Stopwatch.StartNew();
    var store = new Store(new Limits { Fuel = 1L << 50, Bytes = 1L << 31 });
    var m = new Module(File.ReadAllBytes(a[0]));
    double read = w.Elapsed.TotalMilliseconds;
    var args = new List<string>(a);
    var files = new List<Stream> { Console.OpenStandardInput(), Console.OpenStandardOutput(), Console.OpenStandardError() };
    var i = Lowered.AddTo(new Imports());
    string T(Call c, int k) => Encoding.UTF8.GetString(c.Memory.Read(c.Int(k), c.Int(k + 1)));
    i.Add("wave", "arg_len", "i:i", c => c.Int(0) < args.Count ? Encoding.UTF8.GetByteCount(args[c.Int(0)]) : -1);
    i.Add("wave", "arg_copy", "iii:i", c => { var b = Encoding.UTF8.GetBytes(args[c.Int(0)]); int n = Math.Min(b.Length, c.Int(2)); c.Memory.Write(c.Int(1), b.AsSpan(0, n)); return n; });
    i.Add("wave", "throw_ex", "iiii:", c => throw new Exception("wave: " + T(c, 0) + ": " + T(c, 2)));
    foreach (var (n, d) in new[] { ("ticks_us", 1e3), ("ticks_ns", 1.0), ("ticks_ms", 1e6) }) i.Add("wave", n, ":i", c => (int)(long)(Stopwatch.GetTimestamp() * (1e9 / Stopwatch.Frequency) / d));
    i.Add("wave", "fs_size", "ii:i", c => File.Exists(T(c, 0)) ? (int)new FileInfo(T(c, 0)).Length : -1);
    i.Add("wave", "fs_open", "iii:i", c => { string p = T(c, 0); if (c.Int(2) == 0 && !File.Exists(p)) return -1; files.Add(c.Int(2) == 0 ? File.OpenRead(p) : File.Create(p)); return files.Count - 1; });
    i.Add("wave", "fs_read", "iii:i", c => { var b = new byte[c.Int(2)]; int n = files[c.Int(0)].Read(b, 0, b.Length); c.Memory.Write(c.Int(1), b.AsSpan(0, n)); return n; });
    i.Add("wave", "fs_write", "iii:i", c => { files[c.Int(0)].Write(c.Memory.Read(c.Int(1), c.Int(2))); files[c.Int(0)].Flush(); return c.Int(2); });
    i.Add("wave", "fs_close", "i:", c => { files[c.Int(0)].Dispose(); return 0; });
    i.Add("wave", "fs_chmod", "iii:i", c => 0);
    i.Add("wave", "fs_avail", "i:i", c => (int)(files[c.Int(0)].Length - files[c.Int(0)].Position));
    var x = new Instance(m, i, store);
    double start = w.Elapsed.TotalMilliseconds;
    long r = 0;
    try { var e0 = x.Function("entry"); r = e0.Signature[0] == ':' ? e0.Call() : e0.Call(args.Count); } catch (WasmTrap e) { Console.Error.WriteLine("TRAP " + e.Kind + " " + e.Message + " " + e.InnerException?.Message); r = 99; }
    Console.Error.WriteLine($"{r}: read {read:0} ms, start {start - read:0}, run {w.Elapsed.TotalMilliseconds - start:0}, {((1L << 50) - store.Fuel) / 1000} k steps, {x.Memory.BytesHeld >> 10} KB held");
    return (int)r;
  }
}
