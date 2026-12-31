using System; using System.IO; using PocketWasm;
static partial class P {
  // A saved start in a store where another module waits: with a file on the disk the start throws, without one it works.
  static void Busy(){
    string d=Dir("busy"); var m=new Module(A); var waits=new Module(W("w"));
    Func<bool,string> start=paused=>{
      var store=new Store(); Pending later=null;
      var w=new Instance(waits,new Imports().Add("h","later",":i",c=>{later=c.Wait();return 0;}),store);
      Execution e=null; if(paused){ e=w.Begin("ask"); e.Run(1000); }
      var s=new SavedStart(d+"/s",1);
      return Try(()=>{ var i=s.Start(m,null,()=>store,x=>{}); return "v"+i.Call("v")+" WasSaved="+s.WasSaved+" NotSaved="+(s.NotSaved?.GetType().Name+": "+s.NotSaved?.Message); });
    };
    Console.WriteLine("no file, another module waits:  "+start(true)+" | "+Ls(d));
    Console.WriteLine("no file, nobody waits:          "+start(false)+" | "+Ls(d));
    Console.WriteLine("file there, nobody waits:       "+start(false));
    Console.WriteLine("file there, another module waits: "+start(true));
    Console.WriteLine("and again:                        "+start(true));
  }
  // A wrong file and a store that is the same both times: what stays in the store.
  static void Left(){
    string d=Dir("left"); var hm=new Module(W("h")); var gm=new Module(W("g"));
    int n=0; Func<string> start=()=>{ n++;
      var store=new Store(); var a=new Instance(gm,null,store); a.Call("poke",8,1000+n);
      long before=store.BytesUsed;
      var s=new SavedStart(d+"/s",1);
      string r=Try(()=>{s.Start(hm,new Imports().Add("a",a),()=>store,x=>{});return "ok";});
      return "A wrote "+(1000+n)+"; Start: "+r+"; WasSaved="+s.WasSaved+" A.peek(8)="+Try(()=>a.Call("peek",8))+" A.size="+Try(()=>a.Call("size"))+" bytes for B="+(store.BytesUsed-before);
    };
    Console.WriteLine("first start:               "+start());
    Console.WriteLine("second start:              "+start());
    // the state says a memory size that is no whole page; the sum of KeptFile is right, as after a write by this code
    int v,mk; byte[] st=KeptFile.Read(d+"/s.0",out v,out mk); Put(st,32,65539); KeptFile.Write(d+"/s.0",v,mk,st);
    Console.WriteLine("start with a damaged state: "+start());
    Console.WriteLine("the start after it:         "+start()+" | "+Ls(d));
  }
  // No damage at all: the file is the one this code wrote. At a later start the store has less room, because the game loaded something else first.
  static void Full(){
    string d=Dir("full"); var bm=new Module(W("h2")); var gm=new Module(W("g"));
    Func<int,string> start=other=>{
      var store=new Store(new Limits{Bytes=1<<20}); var a=new Instance(gm,null,store);
      if(other>0) new Memory(store,other);
      var s=new SavedStart(d+"/s",1); string grew="";
      string r=Try(()=>{ var b=s.Start(bm,new Imports().Add("a",a),()=>store,x=>{ grew=" first: B.grow(8)="+x.Call("grow",8); }); return "ok, B.size="+b.Call("size"); });
      return "Start: "+r+grew+"; WasSaved="+s.WasSaved+" A.size="+Try(()=>a.Call("size"))+" bytes="+store.BytesUsed;
    };
    Console.WriteLine("no file, 8 pages of something else: "+start(8)); foreach(var f in Directory.GetFiles(d)) File.Delete(f);
    Console.WriteLine("first start, nothing else:          "+start(0)+" | "+Ls(d));
    Console.WriteLine("next start, nothing else:           "+start(0));
    Console.WriteLine("next start, 8 pages of something else: "+start(8));
    Console.WriteLine("and the one after:                     "+start(8)+" | "+Ls(d));
  }
}
