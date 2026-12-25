// Times for js2.sh: app FOLDER. The scripts of csharp-js-engine's docs/research/scripts/js-to-wasm in our JavaScript engine, and as modules of js2 and JZ on this core. Milliseconds, the best of some rounds.
using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using WasmCore;

static class Program
{
	static double Best(Func<double> f, out double result)
	{
		double best = 1e9; result = 0;
		var all = Stopwatch.StartNew();
		for (int i = 0; i < 40 && (i < 3 || all.ElapsedMilliseconds < 1200); i++) { var w = Stopwatch.StartNew(); result = f(); best = Math.Min(best, w.Elapsed.TotalMilliseconds); }
		return best;
	}

	static string One(string file, out double result, out double best)
	{
		best = result = 0;
		if (!File.Exists(file)) return "";
		byte[] b = File.ReadAllBytes(file);
		var w = Stopwatch.StartNew();
		var store = new Store(new Limits { Fuel = long.MaxValue / 4 });
		var instance = new Instance(new Module(b), new Imports { MissingFunctionsTrap = true }, store);
		if (instance.Export("_start") != null) instance.Call("_start");
		double start = w.Elapsed.TotalMilliseconds;
		w.Restart(); instance.Call("run"); double first = w.Elapsed.TotalMilliseconds;
		best = Best(() => Bits.Double(instance.Call("run")), out result);
		return best.ToString("F1") + " (start " + start.ToString("F1") + ", first " + first.ToString("F0") + ", " + store.BytesUsed / 1024 + " KB)";
	}

	static int Main(string[] a)
	{
		CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
		foreach (string n in new[] { "fib", "loop", "objects", "event", "text" })
		{
			if (a.Length > 1 && a[1] != n) continue;
			double r1, r2, r3, t1, t2, t3;
			string js2 = One(Path.Combine(a[0], n + "-js2.wasm"), out r1, out t1), jz = One(Path.Combine(a[0], n + "-jz.wasm"), out r2, out t2);
			using (var e = new JsEngine.Engine(new JsEngine.EngineOptions { TimeLimitMs = 100000 }))
			{
				e.Run(File.ReadAllText(Path.Combine(a[0], n + ".js")).Replace("export ", ""));
				t3 = Best(() => Convert.ToDouble(e.Run("run()").ToString(), CultureInfo.InvariantCulture), out r3);
			}
			Console.WriteLine("| " + n + " | " + t3.ToString("F1") + " | " + js2 + " | " + jz + " | " + (r1 == r2 && r2 == r3 ? "" : "DIFFERENT: " + r3 + " " + r1 + " " + r2));
		}
		return 0;
	}
}
