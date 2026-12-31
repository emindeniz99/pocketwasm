using System; using System.Collections.Generic; using System.IO; using PocketWasm;
static partial class P {
  // meta FOLDER FROM TO: the five forms of each seed that gen.py wrote must agree, for some arguments. Prints what node has to give too.
  static int Meta(string[] a) {
    string folder = a[1]; int from = int.Parse(a[2]), to = int.Parse(a[3]); int bad = 0, runs = 0, traps = 0;
    long[][] arguments = { new long[] { 0, 0, 0 }, new long[] { 1, 2, 3 }, new long[] { 0xFFFFFFFF, 7, -5 }, new long[] { 12345, 0x80000000, 0x123456789ABCDEF } };
    using var o = new StreamWriter(Path.Combine(folder, "ours-" + from + ".txt"));
    for (int seed = from; seed < to; seed++) {
      string first = null;
      foreach (string form in new[] { "plain", "vars", "deep", "both", "long" }) {
        string file = Path.Combine(folder, seed + "-" + form + ".wasm");
        if (!File.Exists(file)) continue;
        string got = "";
        try {
          var m = new Module(File.ReadAllBytes(file));
          foreach (long[] args in arguments) {
            var i = new Instance(m, null, new Store(new Limits { Fuel = 2000000000, Registers = 1 << 17 }));
            try { got += (ulong)i.Call("f", args) + "," + (ulong)i.Call("sum") + " "; }
            catch (WasmTrap e) { got += "trap:" + e.Kind + ":" + e.Message + " "; traps++; }
            runs++;
          }
        } catch (Exception e) { got = "THREW " + e.GetType().Name + " " + e.Message; }
        if (form == "plain") { first = got; o.WriteLine(seed + " " + got); }
        else if (got != first) { bad++; Console.WriteLine("seed " + seed + " " + form + ":\n  plain " + first + "\n  " + form + " " + got); }
      }
    }
    Console.WriteLine("seeds " + from + ".." + to + " runs " + runs + " traps " + traps + " differ " + bad);
    return bad;
  }
}
