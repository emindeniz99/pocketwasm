using System; using System.IO; using System.Diagnostics; using PocketWasm;
static partial class P {
  static void Boxes(){
    var l = new Limits { Bytes = 16 << 20 };
    var x = Make("h.wasm", l);
    long before = GC.GetTotalMemory(true); var sw = Stopwatch.StartNew(); long f0 = l.Fuel;
    string s = Try(()=>x.Call("boxes", 3000000));
    Console.WriteLine("3 million box+unbox: "+s+"; "+sw.ElapsedMilliseconds+" ms, steps "+(l.Fuel - x.Store.Fuel)+", BytesUsed "+x.Store.BytesUsed+" of "+l.Bytes+", .NET holds "+((GC.GetTotalMemory(false)-before)>>20)+" MB more, after a collection of .NET "+((GC.GetTotalMemory(true)-before)>>20)+" MB");
    Console.WriteLine("unbox of a number that C# never gave: "+Try(()=>x.Call("unbox", 0x60000005))+", "+Try(()=>x.Call("unbox", -6)));
    long r = x.Store.Reference("an object of the game");
    Console.WriteLine("unbox of an object of the game ("+r+"): "+Try(()=>x.Call("unbox", r)));
  }
}
