using System; using System.IO; using PocketWasm;
static partial class P {
  static int Main(string[] a){
    var store = new Store(new Limits());
    var spy = new Instance(new Module(File.ReadAllBytes("spy.wasm")), Lowered.AddTo(new Imports()), store);
    var imports = new Imports().Add("other", "spy", spy.Export("spy")).Add("game", "pin", ":i", c => 0x0012345F);
    var victim = new Instance(new Module(File.ReadAllBytes("victim.wasm")), imports, store);
    for (int i = 0; i < 3; i++) Console.WriteLine("the spy answers 0x" + ((int)victim.Call("work", i)).ToString("X") + " (the game gave the other module 0x12345F, and never the spy)");
    return 0;
  }
}
