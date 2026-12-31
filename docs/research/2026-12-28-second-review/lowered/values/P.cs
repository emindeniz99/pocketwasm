using System; using System.IO; using PocketWasm;
static partial class P {
  sealed class Thing { public int Number; }
  static int Main(string[] a){
    byte[] file = File.ReadAllBytes(a[0]); bool lowered = a.Length > 1; int made = 0, strange = 0;
    var l = new Limits();
    var imports = Lowered.AddTo(new Imports())
      .Add("game", "make", "i:e", c => { made++; return c.Caller.Store.Reference(new Thing { Number = c.Int(0) }); })
      .Add("game", "value", "e:i", c => { object o = c.Caller.Store.Object(c.Long(0)); if (o is Thing t) return t.Number; strange++; return -999; });
    var x = new Instance(new Module(file), imports, new Store(l));
    string all = "";
    for (int round = 1; round <= 6; round++) {
      x.Call("take", 20000); all += (int)x.Call("sum") + " ";
      x.Call("take", 30000); all += (int)x.Call("sum") + " ";
      if (round % 2 == 0) x.Call("forget");
    }
    Console.WriteLine((lowered ? "translated: " : "as it was: ") + all + "; made " + made + ", not a value of the game " + strange + ", BytesUsed " + x.Store.BytesUsed + (lowered ? ", pages of the heap " + x.Memory.ReadInt(128) : ""));
    return 0;
  }
}
