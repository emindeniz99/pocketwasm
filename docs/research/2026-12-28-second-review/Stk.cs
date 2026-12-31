using System; using System.Diagnostics; using PocketWasm;
static partial class P {
  const string StkWat = @"(module
  (import ""stacks-1"" ""new"" (func $new (param i32 i32) (result i32)))
  (import ""stacks-1"" ""resume"" (func $resume (param i32) (result i32)))
  (import ""stacks-1"" ""wait"" (func $swait))
  (import ""h"" ""wait"" (func $hwait (param i32) (result i32)))
  (table 4 funcref) (elem (i32.const 0) $idle $waiter $gw)
  (func $idle (param i32))
  (func $waiter (param i32) (drop (call $hwait (i32.const 1))))
  (func $gw (param i32) (loop $l (call $swait) (br $l)))
  (func (export ""main"") (param $n i32) (param $k i32) (result i32) (local $s1 i32) (local $r i32)
    (block $o (loop $l (br_if $o (i32.eqz (local.get $n))) (drop (call $new (i32.const 0) (i32.const 0)))
      (local.set $n (i32.sub (local.get $n) (i32.const 1))) (br $l)))
    (drop (call $resume (call $new (i32.const 1) (i32.const 0))))
    (local.set $s1 (call $new (i32.const 2) (i32.const 0)))
    (block $o (loop $l (br_if $o (i32.eqz (local.get $k)))
      (local.set $r (call $resume (local.get $s1)))
      (local.set $k (i32.sub (local.get $k) (i32.const 1))) (br $l)))
    (local.get $r)))";
  static int StkTest(string[] a) {
    var m = new Module(Wat(StkWat));
    foreach (int n in new[] { 4, 700000 }) {
      var store = new Store(new Limits());
      var imports = new Stacks(store).AddTo(new Imports()).Add("h", "wait", "i:i", c => { c.Wait(); return 0; });
      var inst = new Instance(m, imports, store);
      int k = a.Length > 1 ? int.Parse(a[1]) : 20000;
      var x = inst.Begin("main", n, k);
      var w = Stopwatch.StartNew();
      // first build the stacks
      long before = 0; bool done = false;
      try { done = x.Run(long.MaxValue / 4); } catch (WasmTrap e) { Console.WriteLine("trap " + e.Kind + " " + e.Message); }
      Console.WriteLine("stacks " + n + ": resumes " + k + " done " + done + " result " + x.Result + " steps " + x.Steps + " ms " + w.ElapsedMilliseconds + " bytes " + store.BytesUsed);
    }
    return 0;
  }
}
