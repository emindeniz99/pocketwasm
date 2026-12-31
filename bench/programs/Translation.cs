// How much of the time is the translation of functions at their first call, and what a cache of the translated code on disk could save: translation QUICKJS.wasm games.js. For bench/translation.sh, which adds the counters to a copy of the core.
using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using PocketWasm;

static class Program
{
	static Instance js;

	static double Eval(string s)
	{
		byte[] u = Encoding.UTF8.GetBytes(s + "\0");
		int m = (int)js.Call("wasm_malloc", u.Length);
		js.Memory.Write(m, u);
		return Bits.Double(js.Call("qjs_get_float64", js.Call("qjs_eval", m, u.Length - 1, m + u.Length - 1, 0)));
	}

	static void Say(string what, Stopwatch w)
	{
		double all = w.Elapsed.TotalMilliseconds, part = Counters.Ticks * 1000.0 / Stopwatch.Frequency;
		Console.WriteLine("| " + what + " | " + all.ToString("F1") + " | " + part.ToString("F1") + " | " + Counters.Functions + " | " + (Counters.Instructions * 16 / 1024) + " |");
		Counters.Ticks = 0; Counters.Functions = Counters.Instructions = 0;
	}

	static void Main(string[] a)
	{
		CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
		byte[] b = File.ReadAllBytes(a[0]);
		string games = File.ReadAllText(a[1]).TrimEnd().TrimEnd(';');
		Console.WriteLine("| QuickJS | ms | of it translation | functions | KB of code |\n|---|---:|---:|---:|---:|");
		// The first round also warms the machine up.
		for (int round = 0; round < 3; round++)
		{
			Counters.Ticks = 0; Counters.Functions = Counters.Instructions = 0;
			var w = Stopwatch.StartNew();
			var module = new Module(b);
			js = new Instance(module, new Imports { MissingFunctionsTrap = true });
			if (round == 2) Say("read, checked and made", w);
			Counters.Ticks = 0; Counters.Functions = Counters.Instructions = 0;
			w.Restart(); js.Call("_initialize"); js.Call("qjs_init"); if (round == 2) Say("its start", w);
			Counters.Ticks = 0; Counters.Functions = Counters.Instructions = 0;
			w.Restart(); Eval("1 + 1"); if (round == 2) Say("1 + 1", w);
			Counters.Ticks = 0; Counters.Functions = Counters.Instructions = 0;
			w.Restart(); Eval("var G=(" + games.Substring(games.IndexOf("(function", StringComparison.Ordinal)) + ");0"); if (round == 2) Say("a script of " + games.Length / 1024 + " KB is read", w);
			Counters.Ticks = 0; Counters.Functions = Counters.Instructions = 0;
			w.Restart();
			foreach (string n in new[] { "entities", "vectors", "particles", "path", "events", "inventory", "results", "behaviour", "parse" }) Eval("Number(G.game_" + n + "(Math.ceil(G.game_" + n + ".steps/20)))");
			if (round == 2) Say("9 parts of it run", w);
			if (round < 2) continue;
			Counters.Ticks = 0; Counters.Functions = Counters.Instructions = 0;
			w.Restart(); int all = js.TranslateAll(); Say("all other functions", w);
			// The other side: the same amount of bytes from a file.
			string file = Path.Combine(Path.GetTempPath(), "translation.tmp");
			foreach (int size in new[] { 2 << 20, 8 << 20 })
			{
				File.WriteAllBytes(file, new byte[size]);
				w.Restart(); byte[] got = File.ReadAllBytes(file); var code = new int[size / 4]; Buffer.BlockCopy(got, 0, code, 0, size);
				Console.WriteLine("read " + (size >> 20) + " MB of a file that the system has in memory, and copy it into instructions: " + w.Elapsed.TotalMilliseconds.ToString("F1") + " ms");
			}
			File.Delete(file);
		}
	}
}
