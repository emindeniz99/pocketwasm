using System; using System.IO; using System.Threading; using PocketWasm;
static partial class P {
  static byte[] m = File.ReadAllBytes("m.wasm"), h = File.ReadAllBytes("h.wasm");
  static Module shared = new Module(m), helper = new Module(h);
  // variant: bits choose how the store is filled before the instance
  static string Run(Module mod, int g, int mv, int variant, Limits limits = null, string fn = "run") {
    try {
      var store = new Store(limits ?? new Limits { Fuel = 1000000 });
      if ((variant & 1) != 0) new Global(store, 'i', 99);              // moves the addresses of globals
      var hi = new Instance(helper, null, store);
      if ((variant & 2) != 0) new Instance(helper, null, store);       // moves the addresses of functions
      var table = new Table(store, 'r', 2);
      table.Items[0] = hi.Function((variant & 4) != 0 ? "dbl" : "inc").Address;
      var imports = new Imports().Add("e", "g", new Global(store, 'i', g)).Add("e", "m", new Global(store, 'i', mv, true)).Add("e", "t", table);
      if ((variant & 8) != 0) imports.Add("e", "f", "i:i", c => c.Int(0) * 3); else imports.Add("e", "f", hi.Function((variant & 16) != 0 ? "inc" : "dbl"));
      var i = new Instance(mod, imports, store);
      long r = fn == "big" ? i.Call(fn) : i.Call(fn, 5);
      return r + " fuel " + store.Fuel + " bytes " + store.BytesUsed;
    } catch (WasmTrap e) { return "trap " + e.Kind + " " + e.Message.Split('\n')[0]; }
    catch (Exception e) { return "NOT A TRAP " + e.Message; }
  }
  static int Main(string[] a) {
    int wrong = 0, n = 0; var rnd = new Random(1);
    for (int k = 0; k < 20000; k++) {
      int g = rnd.Next(3), mv = rnd.Next(3), v = rnd.Next(32); string fn = rnd.Next(4) == 0 ? "big" : "run";
      Limits l = rnd.Next(5) == 0 ? new Limits { Fuel = rnd.Next(4) == 0 ? rnd.Next(60) : 1000000, Bytes = rnd.Next(3) == 0 ? rnd.Next(3000) : 1 << 20, Registers = rnd.Next(2) == 0 ? rnd.Next(1, 40) : 1 << 17, Depth = rnd.Next(2) == 0 ? rnd.Next(1, 4) : 1 << 13 } : null;
      Limits l2 = l == null ? null : new Limits { Fuel = l.Fuel, Bytes = l.Bytes, Registers = l.Registers, Depth = l.Depth };
      string one = Run(shared, g, mv, v, l, fn), two = Run(new Module(m), g, mv, v, l2, fn); n++;
      if (one != two) { wrong++; if (wrong < 10) Console.WriteLine("DIFFERENT g=" + g + " m=" + mv + " variant=" + v + " " + fn + ": shared: " + one + " | fresh: " + two); }
    }
    Console.WriteLine(n + " instances of one shared Module against a new Module each: different " + wrong);
    Console.WriteLine("examples: " + Run(shared, 1, 2, 0) + " | " + Run(shared, 2, 1, 12) + " | " + Run(shared, 1, 2, 0, new Limits { Fuel = 30 }) + " | " + Run(shared, 1, 2, 0, new Limits { Fuel = 1000000, Bytes = 1500 }));
    // threads
    int bad = 0; var threads = new Thread[8];
    for (int t = 0; t < 8; t++) { int seed = t; threads[t] = new Thread(() => { var r = new Random(seed); for (int k = 0; k < 100000; k++) { int g = r.Next(3), mv = r.Next(3), v = r.Next(32); string fn = r.Next(4) == 0 ? "big" : "run";
        string one = Run(shared, g, mv, v, null, fn), two = Run(new Module(m), g, mv, v, null, fn); if (one != two) { if (Interlocked.Increment(ref bad) < 12) Console.WriteLine("DIFFERENT g=" + g + " m=" + mv + " variant=" + v + " " + fn + ": shared: " + one + " | fresh: " + two); } } }); threads[t].Start(); }
    foreach (var t in threads) t.Join();
    Console.WriteLine("8 threads, 800000 instances of the shared Module: different " + bad);
    return 0; }
}
