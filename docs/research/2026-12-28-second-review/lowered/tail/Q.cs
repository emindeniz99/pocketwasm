using System; using System.IO; using PocketWasm;
static partial class P {
  static void Kinds(byte[] file){
    foreach (string what in new[]{"nothing","churn","collect","collect+churn"}) foreach (int steps in new[]{400, 1500, 20000}) {
      var x = new Instance(new Module(file), Lowered.AddTo(new Imports()), new Store(new Limits())); x.Store.AnyOrder = true;
      string s; int slices = 0;
      try { Execution one = x.Function("run").Begin(3000); bool done;
        while (!(done = one.Run(steps)) && ++slices < 3000) { if (what.Contains("collect")) x.Call("lower.collect"); if (what.Contains("churn")) x.Call("churn", 3000); }
        s = done ? ""+(int)one.Results[0] : "no end"; }
      catch (WasmTrap e) { s = "WasmTrap "+e.Kind+": "+e.Message; }
      Console.WriteLine("between the slices "+what+", slices of "+steps+": "+s+" after "+slices+" slices (right: 4501500)");
    }
  }
}
