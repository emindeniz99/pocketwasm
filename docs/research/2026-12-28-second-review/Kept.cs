using System; using System.Collections.Generic; using System.Threading; using PocketWasm;
static partial class P {
  // One Module, many stores with other imports, on several threads at once: each instance must give what a fresh Module of the same bytes gives.
  const string KeptWat = @"(module
  (type $box (struct (field i32)))
  (type $ft (func (param i32) (result i32)))
  (import ""e"" ""g"" (global $g i32))
  (import ""e"" ""h"" (global $h i64))
  (import ""e"" ""f"" (func $f (param i32) (result i32)))
  (import ""e"" ""k"" (func $k (param i32) (result i32)))
  (import ""e"" ""t"" (table $t 4 funcref))
  (import ""e"" ""m"" (global $m (mut i32)))
  (global $own i32 (i32.add (global.get $g) (i32.const 1000)))
  (table $mine 4 funcref) (elem (table $mine) (i32.const 0) func $a $b)
  (func $a (param i32) (result i32) (i32.add (local.get 0) (global.get $g)))
  (func $b (param i32) (result i32) (i32.mul (local.get 0) (global.get $own)))
  (func (export ""run"") (param $n i32) (result i64) (local $s i64) (local $i i32)
    (loop $l
      (local.set $s (i64.add (i64.mul (local.get $s) (i64.const 31)) (i64.extend_i32_u (i32.add (global.get $g) (call $f (local.get $i))))))
      (local.set $s (i64.xor (local.get $s) (global.get $h)))
      (local.set $s (i64.add (local.get $s) (i64.extend_i32_u (call_indirect $mine (type $ft) (local.get $i) (i32.and (local.get $i) (i32.const 1))))))
      (local.set $s (i64.add (local.get $s) (i64.extend_i32_u (call_indirect $t (type $ft) (local.get $i) (i32.const 0)))))
      (local.set $s (i64.add (local.get $s) (i64.extend_i32_u (struct.get $box 0 (struct.new $box (call $k (global.get $m)))))))
      (global.set $m (i32.add (global.get $m) (i32.const 3)))
      (br_if $l (i32.lt_u (local.tee $i (i32.add (local.get $i) (i32.const 1))) (local.get $n))))
    (local.get $s)))";
  const string OtherWat = @"(module (func (export ""x"") (param i32) (result i32) (i32.add (local.get 0) (i32.const 77)))
     (func (export ""y"") (param i32) (result i32) (i32.sub (i32.const 5) (local.get 0))))";
  static long KeptOne(Module m, Module other, Random r, out string how) {
    var store = new Store(new Limits { Registers = r.Next(2) == 0 ? 4096 : 1 << 17 });
    // Other things first, so that the numbers of the store move.
    int shift = r.Next(4); for (int i = 0; i < shift; i++) { new Global(store, 'i', i, true); new Table(store, 'r', 1); }
    Instance o = new Instance(other, null, store); if (r.Next(2) == 0) new Instance(other, null, store);
    long g = r.Next(3), h = r.Next(2) * 0x100000001L, mv = r.Next(5); int fk = r.Next(3), kk = r.Next(3), tk = r.Next(2); bool swap = r.Next(2) == 0;
    how = shift + " g" + g + " h" + h + " m" + mv + " f" + fk + " k" + kk + " t" + tk + " " + swap;
    var table = new Table(store, 'r', 4); table.Items[0] = o.Function(tk == 0 ? "x" : "y").Address;
    var imports = new Imports();
    Action addF = () => { if (fk == 2) imports.Add("e", "f", o.Function("x")); else imports.Add("e", "f", "i:i", c => c.Int(0) * (fk + 2)); };
    Action addK = () => { if (kk == 2) imports.Add("e", "k", o.Function("y")); else imports.Add("e", "k", "i:i", c => c.Int(0) + kk); };
    if (swap) { addK(); addF(); } else { addF(); addK(); }
    imports.Add("e", "g", new Global(store, 'i', g)).Add("e", "h", new Global(store, 'l', h)).Add("e", "t", table).Add("e", "m", new Global(store, 'i', mv, true));
    var inst = new Instance(m, imports, store);
    return inst.Call("run", 5 + r.Next(5));
  }
  static int KeptTest(string[] a) {
    byte[] bytes = Wat(KeptWat); var other = new Module(Wat(OtherWat));
    var shared = new Module(bytes); int bad = 0, runs = 0;
    var threads = new List<Thread>();
    for (int t = 0; t < 8; t++) { int seed = t; var th = new Thread(() => {
      var r1 = new Random(seed * 7919 + 1); var r2 = new Random(seed * 7919 + 1);
      for (int i = 0; i < 4000; i++) {
        string how; long got, want;
        try { got = KeptOne(shared, other, r1, out how); want = KeptOne(new Module(bytes), other, r2, out how); }
        catch (Exception e) { Interlocked.Increment(ref bad); Console.WriteLine("THREW " + e); return; }
        Interlocked.Increment(ref runs);
        if (got != want) { Interlocked.Increment(ref bad); Console.WriteLine("differs with " + how + ": shared " + got + " fresh " + want); }
      } }); th.Start(); threads.Add(th); }
    foreach (var th in threads) th.Join();
    Console.WriteLine("kept code: " + runs + " instances of one Module on 8 threads, " + bad + " differ from a fresh Module");
    return bad;
  }
}
