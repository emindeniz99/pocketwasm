// Stacks with hostile arguments: random functions that make, resume, suspend, end and wait for stacks with numbers that are right, stale or nonsense, in slices, with answers and stops of the game.
// Looked for: an exception that is no WasmTrap, a store that cannot run afterwards, many bytes that stay counted, and a result that depends on the size of the slices.
using System; using System.Collections.Generic; using System.Text; using PocketWasm;
static partial class P {
  static string StfWat(Random r, bool waits) {
    var s = new StringBuilder(@"(module
  (import ""stacks-1"" ""new"" (func $new (param i32 i32) (result i32)))
  (import ""stacks-1"" ""resume"" (func $resume (param i32) (result i32)))
  (import ""stacks-1"" ""suspend"" (func $suspend))
  (import ""stacks-1"" ""end"" (func $end (param i32)))
  (import ""stacks-1"" ""wait"" (func $swait))
  (import ""h"" ""wait"" (func $hwait (param i32) (result i32)))
  (memory 1) (global $c (mut i32) (i32.const 0)) (table 6 funcref) (elem (i32.const 0) $f0 $f1 $f2 $f3 $f4 $f5)
  (func $slot (param i32) (result i32) (i32.load (i32.shl (i32.and (local.get 0) (i32.const 7)) (i32.const 2))))
  (func $put (param i32 i32) (i32.store (i32.shl (i32.and (local.get 0) (i32.const 7)) (i32.const 2)) (local.get 1)))
  (func $mix (param i32) (global.set $c (i32.add (i32.mul (global.get $c) (i32.const 31)) (local.get 0))))
  (func $r (param i32) (if (local.get 0) (then (call $mix (call $resume (local.get 0))))))
  (func $e (param i32) (if (local.get 0) (then (call $end (local.get 0)))))
  (func (export ""ping"") (result i32) (i32.const 7))
  (func (export ""sum"") (result i32) (global.get $c))
");
    for (int f = 0; f < 7; f++) {
      s.Append(f < 6 ? "  (func $f" + f + " (param $a i32) (local $i i32)\n" : "  (func (export \"main\") (param $a i32) (result i32) (local $i i32)\n");
      int n = 3 + r.Next(10); bool loop = r.Next(3) == 0;
      if (loop) s.Append("    (local.set $i (i32.const " + (2 + r.Next(3)) + ")) (loop $l\n");
      for (int k = 0; k < n; k++) {
        string id = r.Next(14) == 0 ? "(i32.const " + new[] { 0, -1, 1, 2, 9, 1000000, int.MinValue }[r.Next(7)] + ")" : "(call $slot (i32.const " + r.Next(8) + "))";
        switch (r.Next(waits ? 9 : 8)) {
          case 0: case 1: s.Append("    (call $put (i32.const " + r.Next(8) + ") (call $new (i32.const " + (r.Next(12) == 0 ? 6 + r.Next(3) : r.Next(6)) + ") (i32.const " + r.Next(50) + ")))\n"); break;
          case 2: case 3: s.Append("    (call $r " + id + ")\n"); break;
          case 4: s.Append(f < 6 ? "    (call $suspend)\n" : "    (call $mix (i32.const 3))\n"); break;
          case 5: s.Append("    (call $e " + id + ")\n"); break;
          case 6: s.Append("    (call $mix (i32.add (local.get $a) (i32.const " + r.Next(100) + ")))\n"); break;
          case 7: s.Append(r.Next(6) == 0 ? "    (if (i32.and (global.get $c) (i32.const 3)) (then unreachable))\n" : waits ? "    (call $swait)\n" : "    (call $mix (i32.const 5))\n"); break;
          case 8: s.Append("    (call $mix (call $hwait (i32.const " + r.Next(9) + ")))\n"); break;
        }
      }
      if (loop) s.Append("    (br_if $l (local.tee $i (i32.sub (local.get $i) (i32.const 1)))))\n");
      s.Append(f < 6 ? "  )\n" : "    (global.get $c))\n");
    }
    return s.Append(")").ToString();
  }
  // One run: the outcome as a text.
  static string StfRun(Module m, int seed, long slice, bool waits, ref int bad) {
    var r = new Random(seed * 7 + 1);
    var store = new Store(new Limits { Fuel = 300000, Bytes = 4 << 20 });
    var stacks = new Stacks(store); var asked = new List<Pending>(); var values = new List<int>();
    var imports = stacks.AddTo(new Imports()).Add("h", "wait", "i:i", c => { asked.Add(c.Wait()); values.Add(c.Int(0)); return 0; });
    Instance inst; string end = "";
    try {
      inst = new Instance(m, imports, store);
      long empty = store.BytesUsed;
      Execution x = inst.Begin("main", seed & 15);
      for (int round = 0; round < 400 && end == ""; round++) {
        try {
          if (x.Run(slice)) end = "result " + x.Result;
          else if (waits) {
            int what = r.Next(10);
            if (what < 6 && asked.Count > 0) { int i = r.Next(asked.Count); asked[i].Done((uint)values[i] + 100); asked.RemoveAt(i); values.RemoveAt(i); }
            else if (what == 9 && r.Next(4) == 0) { x.Stop(); end = "stopped"; }
          }
        } catch (WasmTrap e) { end = "trap " + e.Kind + " " + e.Message.Split('\n')[0]; }
      }
      if (end == "") { x.Stop(); end = "stopped late"; }
      // Late answers go nowhere.
      foreach (Pending p in asked) p.Done(1);
      stacks.Stop();
      end += " sum " + inst.Call("sum");
      if (inst.Call("ping") != 7) { bad++; Console.WriteLine("seed " + seed + ": ping"); }
      // Code is counted when a function runs first, and the registers of the store stay as long as the deepest call made them (222,104 bytes after a call stack that was exhausted, the same after each such call), so only more than that is a fault.
      if (store.BytesUsed > empty + 400000) { bad++; Console.WriteLine("seed " + seed + ": " + (store.BytesUsed - empty) + " bytes stay counted after " + end); }
    } catch (Exception e) { bad++; end = "EXCEPTION " + e.GetType().Name + ": " + e.Message.Split('\n')[0]; Console.WriteLine("seed " + seed + " slice " + slice + ": " + end + "\n" + e.StackTrace.Split('\n')[0]); }
    return end;
  }
  static int StfFuzz(string[] a) {
    int from = int.Parse(a[1]), to = int.Parse(a[2]), bad = 0, traps = 0, same = 0;
    for (int seed = from; seed < to; seed++) {
      bool waits = seed % 2 == 1;
      Module m; try { m = new Module(Wat(StfWat(new Random(seed), waits))); } catch (Exception e) { Console.WriteLine("seed " + seed + ": " + e.Message); bad++; continue; }
      string one = StfRun(m, seed, 1L << 40, waits, ref bad), two = StfRun(m, seed, 13 + seed % 40, waits, ref bad);
      if (one.StartsWith("trap")) traps++;
      if (a.Length > 3) Console.WriteLine(one + " | " + two);
      // Without a function that waits for the game, slices change nothing.
      if (!waits) { if (one == two) same++; else if (!(one.Contains("fuel") || two.Contains("fuel") || two.StartsWith("stopped late"))) { bad++; Console.WriteLine("seed " + seed + ": whole \"" + one + "\", in slices \"" + two + "\""); } }
    }
    if (a.Length > 3) Console.WriteLine(StfWat(new Random(from), from % 2 == 1));
    Console.WriteLine("seeds " + from + ".." + to + " bad " + bad + " traps " + traps + " same in slices " + same);
    return bad;
  }
}
