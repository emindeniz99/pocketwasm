// What instances of a module do that passed Compiled.Use for FastLua.cs and is not lua.wasm: mk.py writes the module, and forge.py with sum.c gives it the length and the sum of lua.wasm.
using System; using System.IO; using PocketWasm;
static class P {
  static string Sh(Exception e){ string s=e.GetType().Name+": "+e.Message.Split('\n')[0]; return s.Length>160? s.Substring(0,160):s; }
  static byte[] Wat(string path){ if(path.EndsWith(".wasm")) return File.ReadAllBytes(path); string o=System.IO.Path.GetTempFileName(); var p=System.Diagnostics.Process.Start("wasm-tools","parse "+path+" -o "+o); p.WaitForExit(); return File.ReadAllBytes(o); }
  static int Main(string[] a){
    // The victim: another plugin in the same store, with a counter of gold in its global.
    var store=new Store(new Limits{Fuel=100_000_000,Bytes=64<<20});
    var victim=new Instance(new Module(Wat("victim.wat")), new Imports(), store);
    Console.WriteLine("victim's gold before: "+victim.Call("gold"));
    var module=new Module(Wat(a[0]));
    var make=(Func<Module,bool>)(m=>(bool)typeof(FastLua).GetMethod("Attach").Invoke(null,new object[]{m}));
    Console.WriteLine("FastLua.Attach on the file as it is: "+make(module));
    var ctor=typeof(FastLua).GetConstructor(System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance,null,new[]{typeof(Instance)},null);
    // A file that forge.py gave the length and the sum of lua.wasm needs no help. Any other one gets it here, to show what follows.
    if(module.Native==null) Console.WriteLine("Compiled.Use with its own length and sum: "+Compiled.Use(module, module.Bytes.Length, Compiled.Mark(module.Bytes), i=>(Compiled)ctor.Invoke(new object[]{i})));
    Instance bad=null;
    var imports=new Imports();
    foreach(string one in "seed :i,failed ii:,print ii:,drop ii:,call iiiii:i,answer i:,leave i:".Split(',')) imports.Add("guest", one.Split(' ')[0], one.Split(' ')[1], c=>0);
    try { bad=new Instance(module, imports, store); Console.WriteLine("instance made"); } catch(Exception e){ Console.WriteLine("new Instance: "+Sh(e is System.Reflection.TargetInvocationException? e.InnerException:e)); return 0; }
    foreach(string name in a.Length>1? a[1].Split(','): new string[0]) {
      try { Console.WriteLine(name+": "+(object)bad.Call(name.Split(':')[0], new long[int.Parse(name.Split(':')[1])])); } catch(Exception e){ Console.WriteLine(name+": "+Sh(e)); } }
    Console.WriteLine("victim's gold after: "+victim.Call("gold"));
    return 0; } }
