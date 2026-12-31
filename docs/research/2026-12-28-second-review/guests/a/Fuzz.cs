using System; using System.IO; using System.Text; using System.Collections.Generic; using PocketWasm;
static partial class P {
  static Random rnd;
  static void Val(List<byte> o, int deep){
    int k = rnd.Next(100) < 4 ? rnd.Next(256) : rnd.Next(12);
    o.Add((byte)k);
    switch(k){
      case 3: case 11: I(o, rnd.Next(3)==0? rnd.Next(-3,40): rnd.Next()); break;
      case 4: case 5: I(o, Edge()); I(o, Edge()); break;
      case 6: case 7: { int n=rnd.Next(12); I(o, rnd.Next(30)==0? Edge(): n); for(int i=0;i<n;i++) o.Add(rnd.Next(3)==0? (byte)(new byte[]{0xED,0xA0,0xBF,0x80,0xFF,0xC0,0xF4,0x20})[rnd.Next(8)] : (byte)"name price kind tags common rare epic"[rnd.Next(36)]); break; }
      case 8: { int n=deep>6?0:rnd.Next(4); I(o, rnd.Next(30)==0? Edge(): n); for(int i=0;i<n;i++) Val(o,deep+1); break; }
      case 9: { int n=deep>6?0:rnd.Next(5); I(o, rnd.Next(30)==0? Edge(): n); for(int i=0;i<n;i++){ if(rnd.Next(20)!=0){ string[] ks={"name","price","kind","tags","x","name price",""}; string s=ks[rnd.Next(ks.Length)]; o.Add(6); I(o,s.Length); o.AddRange(Encoding.ASCII.GetBytes(s)); } Val(o,deep+1);} break; }
    }
  }
  static int Edge(){ int[] e={0,1,-1,int.MaxValue,int.MinValue,0x7FFFFFFB,5,255,65536,1<<24, unchecked((int)0x80000005)}; return rnd.Next(3)==0? rnd.Next(): e[rnd.Next(e.Length)]; }
  static void I(List<byte> o,int x){ o.Add((byte)x);o.Add((byte)(x>>8));o.Add((byte)(x>>16));o.Add((byte)(x>>24)); }
  static string Norm(string s){ var b=new StringBuilder(); foreach(char c in s) b.Append(char.IsDigit(c)?'#':c); string r=b.ToString(); while(r.Contains("##")) r=r.Replace("##","#"); return r.Length>90? r.Substring(0,90):r; }
  public static void Fuzz(string wat, int seed, int n){
    rnd=new Random(seed);
    var game=new Game(); var scripts=new ScriptHost().Give(game);
    var engine=new Instance(new Module(Wat(wat)), scripts.AddTo(new Imports()), new Store(new Limits{Fuel=5_000_000,Bytes=8<<20}));
    scripts.First(engine); scripts.Remember();
    var seen=new SortedDictionary<string,int>(); var m=engine.Memory;
    for(int it=0; it<n; it++){
      var o=new List<byte>(); int args=rnd.Next(4); for(int i=0;i<args;i++) Val(o,0);
      if(rnd.Next(10)==0 && o.Count>0) o.RemoveRange(rnd.Next(o.Count), 1);
      byte[] b=o.ToArray(); string key;
      if(it%2==0){ // a call of a member
        int obj=rnd.Next(8)==0? rnd.Next(-2,6): 1, member=rnd.Next(20)==0? Edge(): rnd.Next(19);
        m.Write(2048,b);
        try { int size=(int)engine.Call("send",obj,member,2048,b.Length,60000);
          if(size<0){ engine.Call("answer",2048); size=-size; }
          var r=m.Read(2048,size).ToArray(); key="call "+(r[0]==0? "good": r[0]==2? "later": (r[0]==1?"bad ":"wrong ")+ (r.Length>5? Norm(Encoding.UTF8.GetString(r,5,Math.Min(r.Length-5,200))):"?")); }
        catch(Exception e){ key="call THROWS "+e.GetType().Name+" "+Norm(e.Message.Split('\n')[0]); }
      } else {
        var w=new byte[b.Length+5]; w[4]=(byte)(rnd.Next(6)==0?1:0); Array.Copy(b,0,w,5,b.Length); int len=b.Length+1; if(rnd.Next(40)==0) len=Edge();
        w[0]=(byte)len;w[1]=(byte)(len>>8);w[2]=(byte)(len>>16);w[3]=(byte)(len>>24);
        engine.Call("set", 4096, 1024); m.Write(4096,w);
        try { object r= rnd.Next(2)==0? scripts.Run("x"): scripts.Call("f", 1, "a", new object[]{2.0,null}); key="run ok"; }
        catch(Exception e){ key="run THROWS "+e.GetType().Name+" "+Norm(e.Message.Split('\n')[0]); }
      }
      seen.TryGetValue(key,out int c); seen[key]=c+1;
    }
    foreach(var kv in seen) Console.WriteLine(kv.Value+"\t"+kv.Key);
    Console.WriteLine("objects "+scripts.Objects+" gold "+game.Gold);
  }
}
