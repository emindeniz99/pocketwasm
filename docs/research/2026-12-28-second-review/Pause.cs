using System; using System.Collections.Generic; using System.IO; using PocketWasm;
static partial class P {
  sealed class Job { public Execution X; public long Seed, N, Waits; public string Want; public Pending Pend; public long PendValue; public bool Stopped; }
  static string Alone(Module m, long seed, long n, long waits) {
    var imports = new Imports().Add("h", "wait", "i:i", c => (uint)(c.Int(0) * 3 + 1)).Add("h", "now", "i:i", c => (uint)(c.Int(0) ^ 0x55));
    var i = new Instance(m, imports);
    try { return "" + i.Call("work", seed, n, waits); } catch (WasmTrap e) { return "trap " + e.Kind + " " + e.Message; }
  }
  static int PauseFuzz(string[] a) {
    int rounds = int.Parse(a[1]); int seed0 = int.Parse(a[2]);
    var module = new Module(Wat(File.ReadAllText(Path.Combine(Here, "pause.wat"))));
    int bad = 0;
    for (int round = 0; round < rounds; round++) {
      var rnd = new Random(seed0 + round);
      bool any = rnd.Next(2) == 0;
      var limits = new Limits { Bytes = rnd.Next(3) == 0 ? 3 << 20 : 64 << 20, Registers = rnd.Next(2) == 0 ? 4096 : 1 << 17, Depth = rnd.Next(2) == 0 ? 256 : 1 << 13 };
      var store = new Store(limits) { AnyOrder = any };
      Job current = null; var jobs = new List<Job>();
      Instance inst = null;
      var imports = new Imports()
        .Add("h", "wait", "i:i", c => { if (current == null) return (uint)(c.Int(0) * 3 + 1); current.Pend = c.Wait(); current.PendValue = (uint)(c.Int(0) * 3 + 1); return 0; })
        .Add("h", "now", "i:i", c => (uint)(c.Int(0) ^ 0x55));
      inst = new Instance(module, imports, store);
      var log = new List<string>();
      try {
        for (int step = 0; step < 400; step++) {
          int what = rnd.Next(100);
          if (what < 12 && jobs.Count < 12) {
            var j = new Job { Seed = rnd.Next(1000), N = rnd.Next(120), Waits = rnd.Next(2) };
            j.Want = Alone(module, j.Seed, j.N, j.Waits);
            j.X = inst.Begin("work", j.Seed, j.N, j.Waits); jobs.Add(j); log.Add("begin " + j.Seed + "," + j.N + "," + j.Waits);
          } else if (what < 70 && jobs.Count > 0) {
            var j = jobs[rnd.Next(jobs.Count)]; if (j.X.IsDone) continue;
            long steps = rnd.Next(4) == 0 ? rnd.Next(5000) : rnd.Next(60);
            current = j; string got = null;
            log.Add("run " + jobs.IndexOf(j) + " " + steps);
            try { if (j.X.Run(steps)) got = "" + j.X.Result; }
            catch (WasmTrap e) { got = "trap " + e.Kind + " " + e.Message; }
            finally { current = null; }
            if (got != null && got != j.Want && !(got.StartsWith("trap Limit") )) { bad++; Console.WriteLine("ROUND " + (seed0 + round) + " any=" + any + " job " + jobs.IndexOf(j) + " got " + got + " want " + j.Want + "\n  " + string.Join("; ", log.GetRange(Math.Max(0, log.Count - 40), Math.Min(40, log.Count)))); }
            if (got != null && got.StartsWith("trap Limit")) log.Add("LIMIT " + got);
          } else if (what < 80) {
            var ps = jobs.FindAll(j => j.Pend != null && !j.X.IsDone);
            if (ps.Count > 0) { var j = ps[rnd.Next(ps.Count)]; j.Pend.Done(j.PendValue); j.Pend = null; log.Add("done " + jobs.IndexOf(j)); }
          } else if (what < 86 && jobs.Count > 0) {
            var j = jobs[rnd.Next(jobs.Count)];
            log.Add("stop " + jobs.IndexOf(j));
            if (!j.X.IsDone) { j.X.Stop(); j.Stopped = true; j.Pend = null; }
          } else if (what < 92) {
            log.Add("collect"); Collect(store);
          } else {
            long s = rnd.Next(1000), n = rnd.Next(100);
            log.Add("call " + s + "," + n);
            string want = Alone(module, s, n, 0), got;
            try { got = "" + inst.Call("work", s, n, 0); }
            catch (WasmTrap e) { got = "trap " + e.Kind + " " + e.Message; }
            catch (InvalidOperationException e) { got = null; log.Add("state: " + e.Message); }
            if (got != null && got != want && !got.StartsWith("trap Limit")) { bad++; Console.WriteLine("ROUND " + (seed0 + round) + " plain call got " + got + " want " + want); }
          }
        }
        // finish all
        for (int k = 0; k < 100000 && jobs.Exists(j => !j.X.IsDone); k++) {
          foreach (var j in jobs) {
            if (j.X.IsDone) continue;
            if (j.Pend != null) { j.Pend.Done(j.PendValue); j.Pend = null; }
            current = j; string got = null;
            try { if (j.X.Run(1000)) got = "" + j.X.Result; } catch (WasmTrap e) { got = "trap " + e.Kind + " " + e.Message; } finally { current = null; }
            if (got != null && got != j.Want && !got.StartsWith("trap Limit")) { bad++; Console.WriteLine("ROUND " + (seed0 + round) + " END job got " + got + " want " + j.Want); }
          }
        }
        if (jobs.Exists(j => !j.X.IsDone)) { bad++; Console.WriteLine("ROUND " + (seed0 + round) + " any=" + any + " never ends"); }
        Collect(store);
        if (store.BytesUsed > 2 << 20) { Console.WriteLine("ROUND " + (seed0 + round) + " bytes left " + store.BytesUsed); }
      } catch (Exception e) when (!(e is WasmTrap)) {
        bad++; Console.WriteLine("ROUND " + (seed0 + round) + " any=" + any + " THREW " + e.GetType().Name + ": " + e.Message + "\n" + e.StackTrace.Split('\n')[0] + "\n  " + string.Join("; ", log.GetRange(Math.Max(0, log.Count - 30), Math.Min(30, log.Count))));
      } catch (WasmTrap e) { bad++; Console.WriteLine("ROUND " + (seed0 + round) + " trap outside: " + e.Kind + " " + e.Message + " :: " + string.Join("; ", log.GetRange(Math.Max(0, log.Count - 10), Math.Min(10, log.Count)))); }
    }
    Console.WriteLine("rounds " + rounds + " bad " + bad);
    return bad;
  }
    // Tiny has no collector.
    static void Collect(Store store)
    {
#if !WASM_NO_GC
        store.Collect();
#endif
    }
}
