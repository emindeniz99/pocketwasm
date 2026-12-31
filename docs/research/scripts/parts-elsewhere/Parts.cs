// parts PLAIN.wasm LOWERED.wasm PRINTS.wasm WASI.wasm: what a part of the core costs or wins against the same work without it.
using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using PocketWasm;

static class Program
{
	static double Best(Func<long> run, out long result)
	{
		double best = 1e9; result = 0;
		for (int i = 0; i < 11; i++) { var w = Stopwatch.StartNew(); result = run(); best = Math.Min(best, w.Elapsed.TotalMilliseconds); }
		return best;
	}

	static void Line(string name, double count, params Func<long>[] runs)
	{
		string line = "| " + name + " |"; long first = 0;
		for (int i = 0; i < runs.Length; i++)
		{
			double t = Best(runs[i], out long r); if (i == 0) first = r;
			line += " " + (t * 1e6 / count).ToString("F2") + (r == first ? "" : " WRONG") + " |";
		}
		Console.WriteLine(line);
	}

	static void Main(string[] a)
	{
		CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
		var limits = new Limits { Fuel = 1L << 50 };
		Instance Of(string file) { var one = new Instance(new Module(File.ReadAllBytes(file)), null, new Store(limits)); for (int i = 0; i < 4096; i++) one.Memory.WriteInt(i * 4, i * 7); return one; }
		Instance plain = Of(a[0]), lowered = Of(a[1]);
		Console.WriteLine("| ns for each word | the part of the core | converted |\n|---|---:|---:|");
		foreach (string name in new[] { "first", "second", "words", "block" })
			Line(name, 200 * 4096.0, () => plain.Call(name, 200), () => lowered.Call(name, 200));
		Console.WriteLine("\n| ns for each call | in one file | through the table |\n|---|---:|---:|");
		Line("a small function", 200 * 4096.0, () => plain.Call("direct", 200), () => plain.Call("table", 200));

		var prints = new Module(File.ReadAllBytes(a[2])); var plugin = new Module(File.ReadAllBytes(a[3])); long bytes = 0;
		var one = new Instance(prints, new Wasi { Write = (stream, x) => bytes += x.Length }.AddTo(new Imports(), prints), new Store(limits));
		var services = new Services { Write = (stream, x) => bytes += x.Length };
		Instance two = services.Start(prints, plugin, limits: limits);
		Console.WriteLine("\n| ns for each | the class Wasi | plugins/wasi |\n|---|---:|---:|");
		Line("line written", 10000, () => one.Call("write", 10000), () => two.Call("write", 10000));
		Line("start of a program", 1, () => { new Instance(new Module(File.ReadAllBytes(a[2])), new Wasi().AddTo(new Imports(), prints)); return 0; },
			() => { new Services().Start(new Module(File.ReadAllBytes(a[2])), new Module(File.ReadAllBytes(a[3]))); return 0; });
		Console.WriteLine(bytes);
	}
}
