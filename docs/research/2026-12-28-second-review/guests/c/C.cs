using System; using System.IO; using System.Collections.Generic; using System.Threading.Tasks; using PocketWasm;
[Guest("game")]
public sealed partial class Game
{
    public int Gold { get; private set; } = 0;
    public int Rewards;
    public Hero Make() { return new Hero(); }
    public void Reward(int n) { Rewards++; Gold += n; Console.WriteLine("   C#: reward " + n + " given, gold is now " + Gold); }
    public Task<int> Ask(string text) { return (Window = new TaskCompletionSource<int>()).Task; }
    [GuestHidden] public TaskCompletionSource<int> Window;
    public int Use(Hero h) { return h.Hp; }
}
[Guest] public sealed partial class Hero { public int Hp { get; set; } = 12; }
static partial class P {
  static string Sh(Exception e){ string s=e.GetType().Name+": "+e.Message.Split('\n')[0]; return s.Length>200? s.Substring(0,200):s; }
  static void Try(string what, Action a){ try { a(); Console.WriteLine(what+": ok"); } catch(Exception e){ Console.WriteLine(what+": "+Sh(e)); } }
  public static ScriptHost Start(Game game, out Instance engine, long fuel=50_000_000){
    var module=new Module(File.ReadAllBytes(System.IO.Path.Combine(Environment.GetEnvironmentVariable("CORE") ?? "../../../../..", "plugins/guests/engines/quickjs.wasm")));
    var scripts=new ScriptHost().Give(game);
    engine=new Instance(module, new Wasi().AddTo(scripts.AddTo(new Imports()), module), new Store(new Limits{Fuel=fuel,Bytes=64<<20}));
    engine.Call("_initialize"); scripts.First(engine); return scripts; }
  static int Main(string[] a){
    if(a[0]=="js"){ J.Go(()=>new Game(), g=>{ var sc=Start(g, out _, 30_000_000); sc.Remember(); return sc; }); }
    if(a[0]=="objects"){
      var game=new Game(); var s=Start(game, out _, 2_000_000_000);
      Try("script keeps heroes", ()=>Console.WriteLine(" kept: "+s.Run("globalThis.keep=[]; var errs=0, first=''; for(var i=0;i<13000;i++){ try{ keep.push(game.make()); }catch(e){ errs++; if(!first) first=String(e);} } keep.length+' errors '+errs+' '+first; ")));
      Console.WriteLine(" host.Objects="+s.Objects);
      s.Run("function onHit(h){ return 1; }");
      Try("game calls onHit(new Hero())", ()=>s.Call("onHit", new Hero()));
      Try("game calls onHit(5)", ()=>s.Call("onHit", 5));
    }
    if(a[0]=="replay"){
      var game=new Game(); var s=Start(game, out _);
      s.Run("async function quest(){ var x = await game.ask('ready?'); game.reward(100); return x; } function spin(){ for(;;){} }");
      s.Call("quest");
      Console.WriteLine(" a script waits: "+s.IsWaiting);
      s.Remember();                       // the game remembers the engine, e.g. after it loaded one more library
      game.Window.SetResult(1);           // the player answers
      s.Update();
      Console.WriteLine(" after the answer: rewards="+game.Rewards+" waiting="+s.IsWaiting);
      Try("a script that never ends", ()=>s.Call("spin"));
      for(int f=0; f<3; f++) Try("Update", ()=>s.Update());
      Console.WriteLine(" in the end: rewards="+game.Rewards+" gold="+game.Gold);
    }
    return 0; } }
