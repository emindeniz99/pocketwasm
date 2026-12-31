using System; using System.IO; using System.Diagnostics; using PocketWasm;
static partial class P {
  static int Main(string[] a){
    var l = new Limits();
    var x = new Instance(new Module(File.ReadAllBytes("s.wasm")), Lowered.AddTo(new Imports()), new Store(l));
    x.Call("spin", 1000);
    var sw = Stopwatch.StartNew(); x.Call("spin", 100000000); double ms = sw.Elapsed.TotalMilliseconds; long steps = l.Fuel - x.Store.Fuel;
    Console.WriteLine("a loop of the module: "+steps+" steps in "+ms.ToString("0")+" ms: "+(steps/ms/1000).ToString("0")+" thousand steps for each ms; all of Limits.Fuel would be "+(l.Fuel/(steps/ms)/1000).ToString("0")+" s");
    int pages = 15000; x.Call("set", pages); x.Call("collect", pages, 1);
    sw.Restart(); x.Call("collect", pages, 20); ms = sw.Elapsed.TotalMilliseconds; steps = l.Fuel - x.Store.Fuel;
    Console.WriteLine("20 collections of "+pages+" pages: "+steps+" steps in "+ms.ToString("0")+" ms: "+(steps/ms/1000).ToString("0.0")+" thousand steps for each ms; all of Limits.Fuel would be "+(l.Fuel/(steps/ms)/1000).ToString("0")+" s. BytesUsed "+x.Store.BytesUsed);
    return 0;
  }
}
