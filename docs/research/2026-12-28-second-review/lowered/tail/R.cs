using System; using System.IO; using PocketWasm;
static partial class P {
  static void Trace(byte[] file){
      var x = new Instance(new Module(file), Lowered.AddTo(new Imports()), new Store(new Limits())); x.Store.AnyOrder = true;
      Execution one = x.Function("run").Begin(3000); int slices = 0; Memory m = x.Memory;
      while (!one.Run(1500) && ++slices < 40) { 
        Console.WriteLine("slice "+slices+": steps so far "+one.Steps+", pages in use "+m.ReadInt(128)+", taken since "+m.ReadInt(132)+", free list of the class "+m.ReadInt(4).ToString("x")+", fuel "+x.Store.Fuel);
        x.Call("lower.collect"); }
  }
}
