using System; using System.IO; using PocketWasm;
static class P {
  static int Main(string[] a){
    byte[] file = File.ReadAllBytes(a[0]);
    var module = new Module(file);
    bool fast = a.Length > 1 && Made.Attach(module);
    var x = new Instance(module, Lowered.AddTo(new Imports()), new Store(new Limits()));
    string s; try { s = ""+(int)x.Call("run", 20000); } catch (WasmTrap e) { s = "WasmTrap "+e.Kind+": "+e.Message; }
    Console.WriteLine(a[0]+(fast ? ", as C# of to-csharp" : ", interpreted")+": run(20000) = "+s+" (right: "+(20000*20001/2)+")");
    return 0;
  }
}
