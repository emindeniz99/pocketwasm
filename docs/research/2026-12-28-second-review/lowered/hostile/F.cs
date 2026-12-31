using System; using System.IO; using PocketWasm;
static partial class P {
  static void Forge(){
    var store = new Store(new Limits());
    // The game keeps an object for another module of the same store, here in a variable of that one.
    long secret = store.Reference("the key of the other plugin");
    var imports = Lowered.AddTo(new Imports()).Add("game", "name", "e:i", c => { object o = c.Caller.Store.Object(c.Long(0)); Console.WriteLine("  the game was handed: " + (o ?? "null")); return o == null ? 0 : 1; });
    var x = new Instance(new Module(File.ReadAllBytes("forge.wasm")), imports, store);
    Console.WriteLine("look(0): "+Try(()=>x.Call("look", 0))+"; look(1): "+Try(()=>x.Call("look", 1)));
  }
}
