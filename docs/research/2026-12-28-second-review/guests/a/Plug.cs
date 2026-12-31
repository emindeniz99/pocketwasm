using System; using System.IO; using System.Text; using System.Collections.Generic; using PocketWasm;
static partial class P {
  static int E(int size){ switch(rnd.Next(12)){ case 0: return 0; case 1: return -1; case 2: return size; case 3: return size-rnd.Next(1,40); case 4: return int.MaxValue-rnd.Next(8); case 5: return int.MinValue+rnd.Next(8); case 6: return rnd.Next(64); case 7: return unchecked((int)0xFFFFFFF0)+rnd.Next(16); case 8: return rnd.Next(); default: return rnd.Next(size); } }
  public static void PlugFuzz(int seed, int n){
    rnd=new Random(seed);
    var game=new Game(); var host=new GuestHost();
    var store=new Store(new Limits{Fuel=5_000_000,Bytes=16<<20});
    var plug=new Instance(new Module(File.ReadAllBytes("plug.wasm")), game.AddTo(new Imports(), host), store);
    var shop=new Shop(plug, false, host);
    int[] arity={0,1,0,0,1,2,3,2,2,2,9,1,3,0,1,3,2,2,2,3,1,2,2,2,1,1};
    var seen=new SortedDictionary<string,int>(); var m=plug.Memory; var buf=new byte[4096];
    for(int it=0; it<n; it++){
      int size=(int)m.Size;
      // a page of pointers and lengths
      for(int i=0;i<buf.Length;i+=4){ int v= rnd.Next(3)==0? rnd.Next(48) : E(size); buf[i]=(byte)v;buf[i+1]=(byte)(v>>8);buf[i+2]=(byte)(v>>16);buf[i+3]=(byte)(v>>24);} 
      int where=rnd.Next(4)==0? size-4096 : rnd.Next(0,(size-4096)/4)*4; m.Write(where,buf); m.Write(65536,new ReadOnlySpan<byte>(buf,0,256));
      int ptr() { return rnd.Next(5)==0? E(size): where+rnd.Next(1024)*4-(rnd.Next(8)==0?rnd.Next(4):0); }
      plug.Call("set", ptr(), rnd.Next(7), ptr());
      string key;
      try {
        if(rnd.Next(4)==0){
          switch(rnd.Next(8)){ case 0: shop.Greet("héllo"+new string('x',rnd.Next(300))); break; case 1: shop.Prices(3); break; case 2: shop.Pick(new[]{new Offer{Name="a",Tags=new int[rnd.Next(4)]}, new Offer{Name="bb",Tags=new int[0]}}); break; case 3: shop.Names(); break; case 4: shop.Rare(Rarity.Rare); break; case 5: shop.Raw(); break; case 6: shop.Opt(); break; default: shop.Try(1); break; }
          key="shop ok";
        } else {
          int k=rnd.Next(arity.Length); if(k==16) k=6; var a=new long[arity[k]];
          for(int i=0;i<a.Length;i++) a[i]= rnd.Next(3)==0? rnd.Next(12) : rnd.Next(2)==0? ptr() : E(size);
          plug.Call("i_"+k, a); key="import ok";
        }
      } catch(WasmTrap e){ key="WasmTrap "+e.Kind+" "+Norm(e.Message.Split('\n')[0]); }
      catch(GuestFailed){ key="GuestFailed"; }
      catch(InvalidOperationException e) when (e.Message=="neg"){ key="game's own"; }
      catch(Exception e){ key="THROWS "+e.GetType().Name+" "+Norm(e.Message.Split('\n')[0]); if(!seen.ContainsKey(key)) Console.WriteLine(e); }
      seen.TryGetValue(key,out int c); seen[key]=c+1;
    }
    foreach(var kv in seen) Console.WriteLine(kv.Value+"\t"+kv.Key);
    Console.WriteLine("objects "+host.Objects+" mem "+m.Size);
  }
}
