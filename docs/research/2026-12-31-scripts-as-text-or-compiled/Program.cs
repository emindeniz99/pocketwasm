using System; using System.Collections.Generic; using System.Diagnostics; using System.IO; using PocketWasm;
static class P {
  static double Best(Func<object> f, out object r) { double b = 1e9; r = null; var all = Stopwatch.StartNew(); for (int i = 0; i < 30 && (i < 3 || all.ElapsedMilliseconds < 2500); i++) { var w = Stopwatch.StartNew(); r = f(); b = Math.Min(b, w.Elapsed.TotalMilliseconds); } return b; }
  static readonly Dictionary<string,string> Lua = new Dictionary<string,string> {
    ["fib"] = "local function fib(n) if n<2 then return n end return fib(n-1)+fib(n-2) end function run() return fib(27) end",
    ["loop"] = "function run() local s=0 for i=0,4999999 do s=(s+i*3)%1000003 end return s end",
    ["objects"] = "function run() local a={} for i=0,99999 do a[#a+1]={id=i,hp=100+i%7,name='e'..(i%10)} end local s=0 for _,e in ipairs(a) do if e.name=='e3' then s=s+e.hp else e.hp=e.hp-1 end end return s+a[6].hp end" };
  static double Engine(string file, string code, out object r) {
    var h = new ScriptHost(); var e = new Instance(new Module(File.ReadAllBytes(file)), h.AddTo(new Imports()), new Store(new Limits { Fuel = long.MaxValue / 4, Bytes = 256 << 20 }));
    e.Call("_initialize"); h.Start(e); h.Run(code, "x"); return Best(() => h.Call("run"), out r); }
  static void Main(string[] a) {
    string root = a[0], mods = a[1];
    foreach (var n in new[] { "fib", "loop", "objects", "text", "event" }) {
      object r1, r2, r3 = null; double js = Engine(root + "/plugins/guests/engines/quickjs.wasm", File.ReadAllText(root + "/bench/programs/jz/" + n + ".js").Replace("export ", ""), out r1);
      double lua = Lua.TryGetValue(n, out var l) ? Engine(root + "/plugins/guests/engines/lua.wasm", l, out r3) : 0;
      var i = new Instance(new Module(File.ReadAllBytes(mods + "/jz-" + n + ".wasm")), new Imports { MissingFunctionsTrap = true }, new Store(new Limits { Fuel = long.MaxValue / 4 }));
      if (i.Export("_start") != null) i.Call("_start");
      double jz = Best(() => Bits.Double(i.Call("run")), out r2);
      Console.WriteLine($"{n,-8} js text {js,8:F1}  lua text {lua,8:F1}  js compiled {jz,7:F1}   js/compiled {js/jz:F1}   results {r1} {r3} {r2}");
    } } }
