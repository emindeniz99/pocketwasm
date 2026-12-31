using System; using System.IO; using System.Diagnostics; using PocketWasm;
static partial class P {
  static string Try(Func<long> f){ try { return "= "+f(); } catch(WasmTrap e){ return "WasmTrap "+e.Kind+": "+e.Message; } catch(Exception e){ return "!!! ESCAPED "+e.GetType().Name+": "+e.Message; } }
  static Instance Make(string file, Limits l=null, Store s=null){ return new Instance(new Module(File.ReadAllBytes(file)), Lowered.AddTo(new Imports()), s ?? new Store(l ?? new Limits())); }
  static int Main(string[] a){
    if (a[0]=="basic") {
      var x = Make("nomem.wasm");
      Console.WriteLine("no memory, clean: "+Try(()=>x.Call("go",0,0,0)));
      Console.WriteLine("no lower.slow, whole: "+Try(()=>x.Call("whole",1,2)));
      Console.WriteLine("exported import called by C#: "+Try(()=>x.Call("again",1,2)));
      Console.WriteLine("exported clean called by C#: "+Try(()=>x.Call("c",1,2,3)));
      Console.WriteLine("wait no memory: "+Try(()=>x.Call("wait",0,0,1,0)));
      Console.WriteLine("wait no memory, waits: "+Try(()=>x.Call("wait",0,0,1,1)));
      var h = Make("h.wasm");
      foreach (int d in new[]{1,10,100,240,1000,100000}) { var hh=Make("h.wasm"); Console.WriteLine("whole recursion "+d+": "+Try(()=>hh.Call("whole",d,0))); }
      Console.WriteLine("clean zero heap: "+Try(()=>h.Call("go",0,0x200000,0)));
      return 0;
    }
    if (a[0]=="boxes") { Boxes(); return 0; } if (a[0]=="nocaller") { NoCaller(); return 0; } if (a[0]=="forge") { Forge(); return 0; } if (a[0]=="fuzz") { if (a.Length>3) Mild=int.Parse(a[3]); return Fuzz(int.Parse(a[1]), int.Parse(a[2])); }
    return 1;
  }
  static int Mild = 1; static bool Rare(Random r){ return r.Next(8*Mild)==0; }
  static int Fuzz(int seed, int count){
    var counts = new System.Collections.Generic.Dictionary<string,int>(); var wheres = new System.Collections.Generic.Dictionary<string,int>(); AppDomain.CurrentDomain.FirstChanceException += (o, e) => { if (e.Exception is IndexOutOfRangeException) { var st = new StackTrace(1, true); string k = ""; for (int i=0;i<Math.Min(9, st.FrameCount);i++) if (st.GetFrame(i).GetFileLineNumber() > 0) k += st.GetFrame(i).GetMethod().Name+":"+st.GetFrame(i).GetFileLineNumber()+" "; wheres[k] = wheres.TryGetValue(k, out int c0) ? c0+1 : 1; } }; int bad=0; double worst=0; string worstWhat="";
    for (int n=0;n<count;n++){
      var r = new Random(seed*100003+n);
      var l = new Limits(); l.Fuel = r.Next(4*Mild)==0 ? 200000 : 50000000; if (r.Next(5)==0) l.Bytes = (8<<20) + r.Next(4)*300 + 70000;
      Instance x; try { x = Make("h.wasm", l); } catch (WasmTrap) { continue; }
      Memory m = x.Memory;
      uint at = Rare(r) ? (uint)r.Next(0, 1<<22) : (uint)(r.Next(4)*4096);
      uint heap = Rare(r) ? (uint)r.Next(0,1<<22) : Rare(r) ? (uint)r.Next() * 2 : (uint)(0x200000 + r.Next(3)*0x4000 + (Rare(r)? r.Next(16384):0));
      int top = Rare(r) ? r.Next() : Rare(r) ? -r.Next(100) : r.Next(1,120);
      int types = r.Next(2,20);
      Action<long,int> w = (e,v)=>{ if (e>=0 && e+4<=m.Size) m.WriteInt((int)e, v); };
      Func<int> reference = ()=>{ int k=r.Next(Mild*20); if (k==0) return r.Next(); if (k==1) return -1; if(k==2) return r.Next()|1; if (k==3) return (int)(heap + (uint)r.Next(1<<21))|7;
         int page = r.Next(Math.Max(1,Math.Min(top,120))); int size = 8;
         if (Mild > 1 && at+1024+4L*page+4 <= m.Size) { int kind = m.ReadInt((int)(at+1024+4*page)); size = kind<=0||kind==65 ? 8 : kind>=64 ? 16128 : kind==29 ? 16 : kind<=8 ? kind*8 : ((kind-1&3)+5) << ((kind-1>>2)+2); if (size > 16128) size = 16128; }
         return (int)(heap + (uint)(page<<14) + 256 + (uint)(r.Next(16128/size)*size) - 1); };
      w(at+128, top);
      int[] kinds = Mild > 1 ? new[]{0,1,2,3,5,5,5,5,1,1,2,2,3,3,8,9,29,64+256,65,64+512,65,65,1,2,3,4,5,6,7,10,12,Rare(r)?-1:5,Rare(r)?64+256*1000:2} : new[]{0,1,2,3,8,9,28,29,30,63,64,65,64+256,64+512,64+256*1000,-1,int.MinValue,64+256*0x7fffff, 5,5,5,1,1,2,2};
      for (int i=0;i<Math.Min(Math.Abs(top),130);i++) w(at+1024+4L*i, kinds[r.Next(kinds.Length)]);
      int vars = Rare(r) ? r.Next() : Rare(r) ? -1 : r.Next(200);
      for (int i=0;i<Math.Min(Math.Abs(vars),300);i++) w(at+0x104000+4L*i, reference());
      w(at+164, reference()); w(at+176, reference());
      // types
      long lists = at + 0x150000;
      for (int t=0;t<types;t++){ int k=r.Next(6); if (k==2 && !Rare(r)) k=3; int where = k==0?0: k==1?1 : k==2 ? r.Next() : (int)(lists + t*64);
        w(at+0x144000+8L*t+4, where);
        int cnt = Rare(r) ? r.Next() : Rare(r) ? -5 : r.Next(14); w(lists+t*64, cnt); for(int j=1;j<16;j++) w(lists+t*64+4*j, Rare(r) ? r.Next() : r.Next(1,16)*4 + (Rare(r)?1:0)); }
      // objects
      int objects = r.Next(3000); int known = Math.Min(Math.Abs(top),130);
      for (int i=0;i<objects && known>0;i++){ int page = r.Next(known); int kind = m.ReadInt((int)(at+1024+4*page)); if (at+1024+4L*page+4 > m.Size) break;
        int size = kind<=0||kind==65 ? 0 : kind>=64 ? 16128*Math.Max(1,Math.Min(kind>>8,4)) : kind==29 ? 16 : kind<=8 ? kind*8 : ((kind-1&3)+5) << ((kind-1>>2)+2);
        if (size==0 || size > 100000) continue; int cells = kind>=64 ? 1 : 16128/size; if (cells==0) continue;
        long o = heap + ((long)page<<14) + 256 + (long)r.Next(cells)*size; if (Mild==1 && r.Next(10)==0) o += 8;
        w(o, Rare(r) ? r.Next() : r.Next(types+2)); int words = size/4; w(o+4, Rare(r) ? (Rare(r) ? -1 : r.Next()) : r.Next(Math.Max(1, words-2)));
        for (int j=2;j<Math.Min(words, 400);j++) w(o+4*j, reference()); }
      if (r.Next(20)==0) x.Call("grow", r.Next(1,200));
      var sw = Stopwatch.StartNew(); long fuel0 = x.Store.Fuel;
      string s = Try(()=> r.Next(2)==0 ? x.Call("go",(int)at,(int)heap,vars) : x.Call("go2",(int)at,(int)heap,vars,(int)heap+255));
      double ms = sw.Elapsed.TotalMilliseconds; if (ms>worst){worst=ms; worstWhat="n="+n+" "+s+" top="+top+" fuel="+l.Fuel;}
      string key = s.StartsWith("=")?"returns":s; if (key.Length>90) key=key.Substring(0,90);
      counts[key] = counts.TryGetValue(key, out int c)? c+1 : 1;
      if (s.StartsWith("!!!")||s.Contains("Engine")) { bad++; if (bad<10) Console.WriteLine("n="+n+" at="+at+" heap="+heap+" top="+top+" vars="+vars+" "+s); }
      // a second collection after the first: must again be a trap or return
      string s2 = Try(()=>x.Call("go",(int)at,(int)heap,0)); if (s2.StartsWith("!!!")||s2.Contains("Engine")) { bad++; Console.WriteLine("second: n="+n+" "+s2);} 
    }
    foreach (var one in counts) Console.WriteLine(one.Value+"\t"+one.Key); foreach (var one in wheres) Console.WriteLine("  "+one.Value+"\t"+one.Key);
    Console.WriteLine("worst ms "+worst+" "+worstWhat+"; bad "+bad);
    return 0;
  }
}
