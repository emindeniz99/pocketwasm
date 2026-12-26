// How long the loops of vectors.c take without SIMD and with it: vectors PLAIN.wasm SIMD.wasm
using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using WasmCore;

static class Program
{
	static double Best(Instance one, string name, out double result)
	{
		double best = 1e9; result = 0;
		for (int i = 0; i < 9; i++) { var w = Stopwatch.StartNew(); result = Bits.Double(one.Call(name, 100)); best = Math.Min(best, w.Elapsed.TotalMilliseconds); }
		return best;
	}

	static int Main(string[] a)
	{
		CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
		Instance plain = new Instance(new Module(File.ReadAllBytes(a[0]))), simd = new Instance(new Module(File.ReadAllBytes(a[1])));
		bool same = true;
		Console.WriteLine("| 409,600 values, ms | without SIMD | with it | as fast |\n|---|---:|---:|---:|");
		foreach (string name in new[] { "floats", "sum", "bytes", "largest" })
		{
			double t = Best(plain, name, out double r), u = Best(simd, name, out double q);
			same &= r == q;
			Console.WriteLine("| " + name + " | " + t.ToString("F1") + " | " + u.ToString("F1") + " | " + (t / u).ToString("F1") + " |" + (r == q ? "" : " DIFFERENT RESULTS"));
		}
		return same ? 0 : 1;
	}
}
