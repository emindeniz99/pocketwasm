// How long the loops of vectors.c take without SIMD and with it: vectors PLAIN.wasm SIMD.wasm [LOWERED.wasm]
using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using PocketWasm;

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
		Instance lowered = a.Length > 2 ? new Instance(new Module(File.ReadAllBytes(a[2]))) : null;
		bool same = true;
		Console.WriteLine("| 409,600 values, ms | without SIMD | with it | as fast |" + (lowered == null ? "" : " translated |") + "\n|---|---:|---:|---:|" + (lowered == null ? "" : "---:|"));
		foreach (string name in new[] { "floats", "sum", "bytes", "largest" })
		{
			double t = Best(plain, name, out double r), u = Best(simd, name, out double q);
			string third = "";
			if (lowered != null)
			{
				third = " " + Best(lowered, name, out double l).ToString("F1") + " |";
				same &= l == r;
			}
			same &= r == q;
			Console.WriteLine("| " + name + " | " + t.ToString("F1") + " | " + u.ToString("F1") + " | " + (t / u).ToString("F1") + " |" + third + (r == q ? "" : " DIFFERENT RESULTS"));
		}
		return same ? 0 : 1;
	}
}
