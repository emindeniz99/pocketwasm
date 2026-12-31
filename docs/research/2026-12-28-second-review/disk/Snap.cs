using System; using System.IO; using PocketWasm;
static partial class P {
  static byte[] W(string n){ return File.ReadAllBytes(System.IO.Path.Combine(Environment.GetEnvironmentVariable("REVIEW")??".",n+".wasm")); }
  static void Put(byte[] b,int at,int x){ BitConverter.GetBytes(x).CopyTo(b,at); }
  // A state of B changes what belongs to A: a global that never changes, and A's memory and table get smaller.
  static void Shared(){
    var store=new Store(); var a=new Instance(new Module(W("g")),null,store);
    var b=new Instance(new Module(W("h")),new Imports().Add("a",a),store);
    Console.WriteLine("A.getg="+a.Call("getg")+" B.getg="+b.Call("getg"));
    byte[] state=b.Save(); Console.WriteLine("state of B: "+state.Length+" bytes: "+BitConverter.ToString(state));
    var forged=(byte[])state.Clone(); Put(forged,12,99);
    Console.WriteLine("Restore(B, global=99): "+Try(()=>{b.Restore(forged);return "ok";})+" -> A.getg="+Try(()=>a.Call("getg"))+" B.getg="+Try(()=>b.Call("getg")));
    Console.WriteLine("A grows: "+a.Call("grow",2)+" "+a.Call("tgrow",8)+"; poke"); a.Call("poke",131072,0x55); 
    Console.WriteLine(" before: A.size="+a.Call("size")+" A.peek(131072)="+a.Call("peek",131072)+" A.tsize="+a.Call("tsize")+" bytes="+store.BytesUsed);
    Console.WriteLine("Restore(B, its first state): "+Try(()=>{b.Restore(state);return "ok";}));
    Console.WriteLine(" after:  A.size="+Try(()=>a.Call("size"))+" A.peek(131072)="+Try(()=>a.Call("peek",131072))+" A.tsize="+Try(()=>a.Call("tsize"))+" A.getg="+Try(()=>a.Call("getg"))+" bytes="+store.BytesUsed);
    // a state that ends in the middle: the memory of A is gone
    a.Call("poke",8,1234);
    var cut=new byte[state.Length-4]; Array.Copy(state,cut,cut.Length); Put(cut,cut.Length-4,3);
    Console.WriteLine("Restore(B, a state with a wrong memory size): "+Try(()=>{b.Restore(cut);return "ok";}));
    Console.WriteLine(" after:  A.size="+Try(()=>a.Call("size"))+" A.peek(8)="+Try(()=>a.Call("peek",8))+" A.grow(1)="+Try(()=>a.Call("grow",1))+" A.size="+Try(()=>a.Call("size"))+" A.peek(8)="+Try(()=>a.Call("peek",8))+" bytes="+store.BytesUsed);
    var mem=(Memory)a.Export("mem"); Console.WriteLine(" Memory.Size for C#: "+Try(()=>mem.Size));
  }
#if WASM_NO_GC
  static void Objects(){
    var store=new Store(); object secret="the wallet of the player";
    var y=new Instance(new Module(W("y")),null,store);
    y.Call("keep",store.Reference(secret));
    string seen="nothing";
    var x=new Instance(new Module(W("x")),new Imports().Add("h","use","e:i",c=>{ seen=""+(c.Caller.Store.Object(c.Long(0))??"null"); return 0; }),store);
    x.Call("go"); Console.WriteLine("X before: the game's function saw "+seen);
    byte[] state=x.Save(); Put(state,12,0x60000000);
    Console.WriteLine("Restore(X, externref=0x60000000): "+Try(()=>{x.Restore(state);return "ok";}));
    x.Call("go"); Console.WriteLine("X after: the game's function saw "+seen);
  }
#endif
}
