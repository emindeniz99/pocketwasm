using System; using System.IO; using PocketWasm;
static partial class P {
  static void NoCaller(){
    // A function as docs show them: it reads a text of the module that called.
    var imports = Lowered.AddTo(new Imports()).Add("game", "say", "ii:i", c => { Console.WriteLine("  game.say: Caller is " + (c.Caller == null ? "null" : "the module")); return c.Caller.Memory.Size > 0 ? 1 : 0; });
    var x = new Instance(new Module(File.ReadAllBytes("nocaller.wasm")), imports, new Store(new Limits()));
    Console.WriteLine("go: "+Try(()=>x.Call("go")));
  }
}
