using System; using System.IO; using PocketWasm;
static partial class P {
  static byte[] A=W("a"),B=W("b"),C=W("c");
  // Every crash point of a Keep: the new place holds any prefix of the new file, or the new file with one byte changed.
  static void Crash(){
    string d=Dir("crash"); var l=new Loader(d,null);
    l.Keep("m",1,A); Console.WriteLine("start: "+Ls(d)+" find="+Ver(l,"m"));
    // what Keep(2) would write into m.1
    string t=Dir("tmp"); KeptFile.Write(t+"/x",2,Loader.Checked,B); byte[] whole=File.ReadAllBytes(t+"/x");
    int old=0,neu=0,other=0;
    for(int k=0;k<=whole.Length;k++){
      var cut=new byte[k]; Array.Copy(whole,cut,k); File.WriteAllBytes(d+"/m.1",cut);
      foreach(bool lockLeft in new[]{false,true}){
        if(lockLeft) File.WriteAllBytes(d+"/m.lock",new byte[0]); else File.Delete(d+"/m.lock");
        string r=Ver(l,"m"); if(r=="v1") old++; else if(r=="v2") neu++; else { other++; Console.WriteLine("cut "+k+": "+r); }
        // and the next Keep still works from this state
        if(k%7==0){ string dd=Dir("again"); foreach(var f in Directory.GetFiles(d)) File.Copy(f,dd+"/"+Path.GetFileName(f)); var l2=new Loader(dd,null); string r2=Try(()=>{l2.Keep("m",3,C);return Ver(l2,"m")+" "+Ver(l2,"m",0,2)+" | "+Ls(dd);}); if(!r2.StartsWith("v3 v")) {other++; Console.WriteLine("cut "+k+" then Keep(3): "+r2);} }
      }
    }
    Console.WriteLine("prefixes of new file in m.1: old="+old+" new="+neu+" other="+other);
    old=neu=other=0;
    for(int k=0;k<whole.Length;k++) foreach(byte x in new byte[]{1,0x80,0xFF}){
      var c=(byte[])whole.Clone(); c[k]^=x; File.WriteAllBytes(d+"/m.1",c);
      string r=Ver(l,"m"); if(r=="v1") old++; else if(r=="v2") neu++; else { other++; Console.WriteLine("flip "+k+": "+r); } }
    Console.WriteLine("one byte changed: old="+old+" new="+neu+" other="+other);
    // zeros of the right length (a file system that kept the length and not the data), and garbage after the end
    File.WriteAllBytes(d+"/m.1",new byte[whole.Length]); Console.WriteLine("zeros: "+Ver(l,"m"));
    var more=new byte[whole.Length+4096]; whole.CopyTo(more,0); File.WriteAllBytes(d+"/m.1",more); Console.WriteLine("whole + 4096 zeros: "+Ver(l,"m"));
    // both places cut
    File.WriteAllBytes(d+"/m.0",new byte[5]); File.WriteAllBytes(d+"/m.1",new byte[0]); Console.WriteLine("both bad: "+Ver(l,"m")+", then Keep: "+Try(()=>{l.Keep("m",2,B);return Ver(l,"m")+" | "+Ls(d);}));
  }
  static void Dirs(){
    foreach(string what in new[]{"m.0","m.1","m.lock"}){
      string d=Dir("dirs"); var l=new Loader(d,null); l.Keep("m",1,A); if(what=="m.1") l.Keep("m",2,B);
      if(File.Exists(d+"/"+what)) File.Delete(d+"/"+what); Directory.CreateDirectory(d+"/"+what);
      Console.WriteLine("a folder at "+what+": "+Ls(d)); Console.WriteLine("  Find: "+Ver(l,"m")); Console.WriteLine("  Keep(3): "+Try(()=>{l.Keep("m",3,C);return "kept";})+" -> Find: "+Ver(l,"m")+" | "+Ls(d));
      Console.WriteLine("  Keep(3) again: "+Try(()=>{l.Keep("m",3,C);return "kept";})+" -> Find: "+Ver(l,"m")+" | "+Ls(d));
    }
    // a saved start with folders in the way
    foreach(string what in new[]{"s.0","s.1","s.lock"}){
      string d=Dir("dirs"); Directory.CreateDirectory(d+"/"+what); var s=new SavedStart(d+"/s",1); var m=new Module(A);
      Console.WriteLine("saved start, a folder at "+what+": "+Try(()=>{ var i=s.Start(m,null,()=>new Store(),x=>{}); return "v"+i.Call("v")+" saved="+s.WasSaved+" notSaved="+(s.NotSaved?.GetType().Name); })+" | second: "+Try(()=>{ var i=s.Start(m,null,()=>new Store(),x=>{}); return "v"+i.Call("v")+" saved="+s.WasSaved+" notSaved="+(s.NotSaved?.GetType().Name); }));
    }
  }
  static void Twice(){
    string d=Dir("twice"); var l=new Loader(d,null);
    l.Keep("m",1,A); l.Keep("m",2,B); Console.WriteLine("Keep 1, Keep 2:      "+Ls(d)+" Find(last=1)="+Ver(l,"m",0,1));
    l.Keep("m",2,B); Console.WriteLine("Keep 2 once more:    "+Ls(d)+" Find(last=1)="+Ver(l,"m",0,1));
  }
}
