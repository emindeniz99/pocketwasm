using System; using System.IO; using PocketWasm;
static partial class P {
  static int Main(string[] a){
    switch(a.Length>0?a[0]:""){
      case "crash": Crash(); break;
      case "dirs": Dirs(); break;
      case "twice": Twice(); break;
      case "shared": Shared(); break;
      case "busy": Busy(); break;
      case "left": Left(); break;
      case "full": Full(); break;
      case "round": Round(); break;
#if WASM_NO_GC
      case "objects": Objects(); break;
#endif
      default: Console.WriteLine("which?"); break;
    }
    return 0; }
  public static string Dir(string n){ string d=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"second-review-disk",n); if(Directory.Exists(d)) Directory.Delete(d,true); Directory.CreateDirectory(d); return d; }
  public static string Try(Func<object> f){ try { return ""+f(); } catch(WasmTrap e){ return "WasmTrap("+e.Kind+"): "+e.Message; } catch(Exception e){ return "!! "+e.GetType().Name+": "+e.Message; } }
  public static string Ver(Loader l,string n,int v=0,int last=int.MaxValue){ return Try(()=>{ var m=l.Find(n,v,last); return m==null?"none":"v"+new Instance(m).Call("v"); }); }
  public static string Ls(string d){ var s=""; foreach(var f in Directory.GetFileSystemEntries(d)){ s+=Path.GetFileName(f); if(File.Exists(f)){ int v,m; var b=KeptFile.Read(f,out v,out m); s+= b==null?"(bad,"+new FileInfo(f).Length+"b)":"(v"+v+",mark "+(m==Loader.Checked?"checked":""+m)+")"; } else s+="/"; s+=" "; } return s; }
}
