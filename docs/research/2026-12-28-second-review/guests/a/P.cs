using System; using System.IO; using System.Text; using System.Diagnostics; using PocketWasm;
static partial class P {
  static string Sh(Exception e){ string s=e.GetType().Name+": "+e.Message.Split('\n')[0]; return s.Length>230? s.Substring(0,230):s; }
  static void Try(string what, Action a){ try { a(); Console.WriteLine(what+": ok"); } catch(Exception e){ Console.WriteLine(what+": "+Sh(e)); } }
  static byte[] Wat(string path, string sum=null){ string t=File.ReadAllText(path); if(sum!=null) t=t.Replace("SUM",sum);
    string tmp=Path.Combine(Path.GetTempPath(),"r2g-"+Path.GetFileNameWithoutExtension(path)+".wat"); File.WriteAllText(tmp,t);
    var p=Process.Start(new ProcessStartInfo("wasm-tools","parse "+tmp+" -o "+tmp+".wasm"){RedirectStandardError=true}); p.WaitForExit(); if(p.ExitCode!=0) throw new Exception(p.StandardError.ReadToEnd());
    return File.ReadAllBytes(tmp+".wasm"); }
  static int Main(string[] a){
    string scen=a[0]; if(scen=="ask"){ AskTest(); return 0; } if(scen=="plug"){ PlugFuzz(int.Parse(a[1]),int.Parse(a[2])); return 0; } if(scen=="fuzz"){ Fuzz(a[1],int.Parse(a[2]),int.Parse(a[3])); return 0; }
    if(scen=="script"){
      var game=new Game(); var scripts=new ScriptHost().Give(game);
      string sum=BitConverter.ToInt32(scripts.Beginning(),0).ToString();
      Instance engine=null;
      Try("instance", ()=> engine=new Instance(new Module(Wat(a[1],sum)), scripts.AddTo(new Imports()), new Store(new Limits{Fuel=5_000_000,Bytes=8<<20})));
      if(engine==null) return 0;
      if(a.Length>2 && a[2]=="use") Try("Use", ()=>scripts.Use(engine)); else Try("First", ()=>scripts.First(engine));
      Try("Run", ()=>scripts.Run("1+1","x"));
      Try("Run2", ()=>scripts.Run("1+1","x"));
      Try("Call", ()=>scripts.Call("f", 1, "two"));
      game.Window=new System.Threading.Tasks.TaskCompletionSource<int>();
      // a question: member 16 'ask' with a text argument "hi"
      Try("ask", ()=>{ var m=engine.Memory; m.Write(2048,new byte[]{6,2,0,0,0,(byte)'h',(byte)'i'}); Console.WriteLine(" call gives "+engine.Call("send",1,16,2048,7,1000)+" waiting="+scripts.IsWaiting); });
      game.Window.SetResult(7);
      Try("Update", ()=>scripts.Update());
      Try("Run3", ()=>scripts.Run("1+1","x"));
    }
    return 0; } }
