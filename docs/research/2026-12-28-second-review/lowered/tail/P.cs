using System; using System.IO; using PocketWasm;
static partial class P {
  static int Main(string[] a){
    byte[] file = File.ReadAllBytes(a[0]); bool lowered = a.Length > 1; if (a.Length > 3) { Trace(file); return 0; } if (a.Length > 2) { Kinds(file); return 0; }
    int n = 3000, want = n*(n+1)/2, wrong = 0, traps = 0, runs = 0; string first = null;
    for (int steps = 7000; steps < 30000; steps += 53) {
      var x = new Instance(new Module(file), Lowered.AddTo(new Imports()), new Store(new Limits())); x.Store.AnyOrder = true;
      runs++;
      try {
        Execution one = x.Function("run").Begin(n);
        int slices = 0; while (!one.Run(steps)) { if (++slices > 5000) { wrong++; first = first ?? "slices of "+steps+": no end after 5,000 slices (in one piece it takes "+(100000/steps+1)+" or so)"; one.Stop(); one = null; break; } x.Call("churn", 3000); if (lowered) x.Call("lower.collect"); x.Call("churn", 3000); }
        if (one != null && (int)one.Results[0] != want) { wrong++; first = first ?? "slices of "+steps+": "+(int)one.Results[0]+", not "+want; }
      } catch (WasmTrap e) { traps++; first = first ?? "slices of "+steps+": WasmTrap "+e.Kind+": "+e.Message; }
    }
    // The same without another call between the slices.
    var y = new Instance(new Module(file), Lowered.AddTo(new Imports()), new Store(new Limits()));
    Execution alone = y.Function("run").Begin(n); while (!alone.Run(500)) { }
    Console.WriteLine((lowered ? "translated" : "as it was") + ": in one piece "+new Instance(new Module(file), Lowered.AddTo(new Imports()), new Store(new Limits())).Call("run", n)+", in slices alone "+alone.Results[0]+"; with a call between the slices: "+runs+" runs, "+wrong+" wrong results, "+traps+" traps"+(first==null?"":"; the first: "+first));
    return 0;
  }
}
