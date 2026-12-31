using System; using System.IO; using PocketWasm;
static partial class P {
  static string Try(Func<long> f){ try { return "= "+f(); } catch(WasmTrap e){ return "WasmTrap "+e.Kind+": "+e.Message; } catch(Exception e){ return "!!! ESCAPED "+e.GetType().Name+": "+e.Message; } }
  static int Main(string[] a){
    foreach (long fuel in new[]{ 10000000000, 17179869183, 17179869300, 20000000000 }) {
      foreach (int n in new[]{0, 1, 3, 1000}) {
        var l = new Limits { Fuel = fuel };
        var x = new Instance(new Module(File.ReadAllBytes("f.wasm")), Lowered.AddTo(new Imports()), new Store(l));
        string s = Try(()=>x.Call("run", n, 0));
        Console.WriteLine("Limits.Fuel "+fuel+", "+n+" collections: "+s+"   Store.Fuel after: "+x.Store.Fuel);
      }
    }
    // The loop: 1 million rounds cost some 3 million steps. 2000 of them are 6e9; with Limits.Fuel = 17,179,869,300 and one collection first, nothing should be left for them.
    var l2 = new Limits { Fuel = 17179869300 };
    var y = new Instance(new Module(File.ReadAllBytes("f.wasm")), Lowered.AddTo(new Imports()), new Store(l2));
    Console.WriteLine("no collection, 200 million rounds: "+Try(()=>y.Call("run", 0, 200))+"  used "+(l2.Fuel - y.Store.Fuel));
    y = new Instance(new Module(File.ReadAllBytes("f.wasm")), Lowered.AddTo(new Imports()), new Store(l2));
    Console.WriteLine("17 thousand million steps of collection asked for first, then the same 200 million rounds: "+Try(()=>y.Call("run", 1, 200))+"  Store.Fuel after: "+y.Store.Fuel+" (limit "+l2.Fuel+")");
    return 0;
  }
}
