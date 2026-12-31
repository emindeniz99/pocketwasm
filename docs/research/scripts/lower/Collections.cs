// One collection of the game in ../frame/game.kt, with 1,000 to 100,000 monsters: the fastest of 40. Store.Marking, Sweeping and Used are from a trial: ticks for both halves of Store.Clean, and its pages. pauses.sh shows how to build it.
using System; using System.Diagnostics; using System.IO; using PocketWasm;
static class Program { static void Main(string[] a) {
 var module = new Module(File.ReadAllBytes(a[0]));
 foreach (int n in new[] { 1000, 3000, 10000, 30000, 100000 }) {
  var store = new Store(new Limits { Fuel = 1L << 40, Bytes = 1L << 30 }); var imports = new Imports { MissingFunctionsTrap = true }; Lowered.AddTo(imports);
  var x = new Instance(module, imports, store); x.Call("_start"); x.Call("begin", n); double all = 1e9, mark = 0, sweep = 0;
  for (int i = 0; i < 40; i++) { for (int k = 0; k < 3; k++) x.Call("frame", 100); long t = Stopwatch.GetTimestamp(); x.Call("lower.collect"); double ms = (Stopwatch.GetTimestamp() - t) * 1000.0 / Stopwatch.Frequency; if (ms < all) { all = ms; mark = Store.Marking * 1000.0 / Stopwatch.Frequency; sweep = Store.Sweeping * 1000.0 / Stopwatch.Frequency; } }
  Console.WriteLine(n + " monsters: a collection " + all.ToString("F2") + " ms, marking " + mark.ToString("F2") + ", sweeping " + sweep.ToString("F2") + ", heap " + Store.Used * 16 + " KB"); } } }
