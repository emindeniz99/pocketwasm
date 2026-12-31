using System; using System.IO; using PocketWasm;
static partial class P {
  static string Use(Instance i){
    string s=""; foreach(var c in new (string,long[])[]{("sum",new long[0]),("via",new long[]{1,10}),("via",new long[]{2,10}),("via",new long[]{0,10}),("viag",new long[]{10}),("init",new long[0]),("last",new long[0])})
      s+=c.Item1+"="+Try(()=>i.Call(c.Item1,c.Item2))+"; ";
    return s; }
  static void Round(){
    var m=new Module(W("r")); Func<Imports> imp=()=>new Imports().Add("h","f","i:i",c=>c.Int(0)*2);
    var a=new Instance(m,imp(),new Store()); a.Call("setup"); string ra=Use(a); byte[] st=a.Save();
    var b=Instance.Continue(st,m,imp(),new Store()); string rb=Use(b); byte[] st2=b.Save();
    Console.WriteLine("first:    "+ra); Console.WriteLine("continued: "+rb);
    Console.WriteLine("same results: "+(ra==rb)+", same state again: "+(BitConverter.ToString(st)==BitConverter.ToString(st2))+", "+st.Length+" bytes");
    int ok=0,trap=0,bad=0; long most=0; var kinds=new System.Collections.Generic.Dictionary<string,int>();
    foreach(int x in new[]{0,1,2,3,4,7,8,9,0x10000,0x10001,0x40000,-1,int.MaxValue,int.MinValue,0x60000000,0x40000000,0x20000000,-2,-4})
    for(int at=8;at+4<=st.Length;at++){
      var f=(byte[])st.Clone(); Put(f,at,x); var store=new Store(new Limits{Bytes=2<<20,Fuel=1000000});
      Instance i=null; string r=Try(()=>{ i=Instance.Continue(f,m,imp(),store); return "ok"; });
      if(r=="ok") ok++; else if(r.StartsWith("WasmTrap")) { trap++; string k=r.Substring(0,r.IndexOf(')')+1)+(r.Contains("fault of the core")?" "+r:""); kinds[k]=kinds.TryGetValue(k,out int n)?n+1:1; } else { bad++; Console.WriteLine("at "+at+" x="+x+": "+r); }
      if(i!=null){ string u=Use(i); if(u.Contains("!!")||u.Contains("fault of the core")){ bad++; Console.WriteLine("at "+at+" x="+x+" use: "+u); } string again=Try(()=>{ var s2=i.Save(); i.Restore(s2); return "ok"; }); if(again.Contains("!!")&&!again.Contains("InvalidOperationException")){bad++;Console.WriteLine("at "+at+" x="+x+" save again: "+again);} }
      if(store.BytesUsed>most) most=store.BytesUsed; if(store.BytesUsed<0){bad++;Console.WriteLine("at "+at+" x="+x+": bytes "+store.BytesUsed);}
      // the store still works for a new instance
      string fresh=Try(()=>{ var n2=new Instance(m,imp(),store); n2.Call("setup"); return Use(n2); }); if(fresh!=ra && !fresh.StartsWith("WasmTrap(Limit)")){ bad++; Console.WriteLine("at "+at+" x="+x+" a new instance in the store: "+fresh); }
    }
    Console.WriteLine("one word changed: restored="+ok+" trap="+trap+" other="+bad+" most bytes counted="+most+" of "+(2<<20));
    foreach(var k in kinds) Console.WriteLine("  "+k.Value+" x "+k.Key);
    // every prefix
    ok=trap=bad=0; for(int n=0;n<st.Length;n++){ var f=new byte[n]; Array.Copy(st,f,n); string r=Try(()=>{Instance.Continue(f,m,imp(),new Store());return "ok";}); if(r=="ok")ok++; else if(r.StartsWith("WasmTrap(Malformed")) trap++; else {bad++;Console.WriteLine("prefix "+n+": "+r);} }
    Console.WriteLine("prefixes: restored="+ok+" malformed="+trap+" other="+bad);
  }
}
