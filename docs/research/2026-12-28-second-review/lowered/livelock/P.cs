using System; using System.IO; using PocketWasm;
static partial class P {
  static int Main(string[] a){
    byte[] file = File.ReadAllBytes(a[0]); bool lowered = a.Length > 1;
    foreach (bool collect in new[]{false, true}) foreach (int steps in new[]{100, 1000, 5000, 6000, 7000, 20000}) {
      var x = new Instance(new Module(file), Lowered.AddTo(new Imports()), new Store(new Limits())); x.Store.AnyOrder = true;
      Execution one = x.Function("run").Begin(100); int slices = 1; bool done;
      while (!(done = one.Run(steps)) && slices < 100000) { slices++; if (collect && lowered) x.Call("lower.collect"); }
      Console.WriteLine((lowered ? "translated" : "as it was") + ", slices of "+steps+(collect ? ", lower.collect after each" : "")+": "+(done ? "run(100) = "+one.Results[0]+" after "+slices+" slices" : "NOT DONE after "+slices+" slices and "+one.Steps+" steps")+(lowered ? "; pages in use "+x.Memory.ReadInt(128) : ""));
    }
    return 0;
  }
}
