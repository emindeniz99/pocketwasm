using System; using System.IO; using PocketWasm;
static partial class P {
  static int Main(string[] a){
    byte[] file = File.ReadAllBytes(a[0]); bool lowered = a.Length > 1; int tight = a.Length > 2 ? int.Parse(a[2]) : -1;
    var l = new Limits();
    var x = new Instance(new Module(file), Lowered.AddTo(new Imports()), new Store(l));
    Func<string, long[], string> call = (name, args) => { try { return ""+(int)x.Call(name, args); } catch (WasmTrap e) { return "WasmTrap "+e.Kind+": "+e.Message; } };
    string all = "";
    foreach (int round in new[]{1,2,3,4,5,6}) {
      call("wide", new long[]{ 3000 * round }); call("deep", new long[]{ 40000 * round }); call("mixed", new long[]{ 25000 * round });
      all += call("sum", new long[0]) + " ";
      if (lowered) { long had = l.Bytes; if (tight >= 0) l.Bytes = x.Store.BytesUsed + tight; string c = call("lower.collect", new long[0]); l.Bytes = had; if (c != "0") all += "[collect: "+c+"] "; }
      all += call("churn", new long[]{ 20000 }) + " ";
      all += call("sum", new long[0]) + " ";
      if (lowered) call("lower.collect", new long[0]);
      all += call("churn", new long[]{ 20000 }) + " " + call("sum", new long[0]) + " | ";
    }
    Console.WriteLine((lowered ? "translated" + (tight >= 0 ? ", "+tight+" bytes left for the collector" : "") : "as it was") + ": " + all + " BytesUsed " + x.Store.BytesUsed);
    return 0;
  }
}
