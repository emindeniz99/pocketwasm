using System; using System.IO; using PocketWasm;
static partial class P {
  public static void AskTest(){
    for(int mode=0; mode<=6; mode++){
      Console.WriteLine("-- mode "+mode);
      var game=new Game(); var host=new GuestHost();
      var store=new Store(new Limits{Fuel=2_000_000,Bytes=16<<20});
      var plug=new Instance(new Module(Wat("ask.wat")), game.AddTo(new Imports(), host), store);
      int to = mode==5? 65532 : mode==6? -8 : 512;
      plug.Call("set", mode, mode==1? 70000 : 2048);
      Try(" plain Call of a member that waits", ()=>plug.Call("goint"));
      Execution x=null;
      Try(" Begin+Run", ()=>{ x=plug.Function("go").Begin(to); x.Run(1000000); Console.WriteLine("  done="+x.IsDone+" waiting="+x.IsWaiting+" host.IsWaiting="+host.IsWaiting); });
      Try(" other call while it waits", ()=>Console.WriteLine("  gold="+plug.Call("gold")));
      game.WindowT?.SetResult("answer");
      Try(" Update", ()=>host.Update());
      Try(" Run again", ()=>{ x.Run(1000000); Console.WriteLine("  done="+x.IsDone+" result="+(x.IsDone && x.Results!=null? x.Results[0].ToString():"-")); });
      Try(" Update 2", ()=>host.Update());
      Try(" later call", ()=>Console.WriteLine("  gold="+plug.Call("gold")+" host.IsWaiting="+host.IsWaiting+" objects="+host.Objects));
    }
  }
}
