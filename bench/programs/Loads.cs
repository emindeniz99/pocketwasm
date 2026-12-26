// What speed.sh times, with any engine: the partial class Engine of Ours.cs, Waas.cs or Wacs.cs runs it. app plain.wasm quickjs.wasm games.js [ONLY]
// Prints: the name, the best time in milliseconds, the result, which has to be the same everywhere.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;

static partial class Engine
{
	const string Js = "function run(n){let s=0;let i=0;do{s=((s+i)|0)^(i<<1);i=(i+1)|0}while(i<n);return s} function fib(n){return n<2?n:fib(n-1)+fib(n-2)} function obj(n){let a=[];for(let i=0;i<n;i++)a.push({x:i,y:i*2});let s=0;for(const o of a)s+=o.x+o.y;return s} ";
	static string only;

	static void Time(string what, int rounds, Func<double> f)
	{
		if (only != null && !what.Contains(only)) return;
		double best = 1e9, r = 0;
		for (int i = 0; i < rounds; i++)
		{
			var w = Stopwatch.StartNew(); r = f(); double t = w.Elapsed.TotalMilliseconds;
			best = Math.Min(best, t);
			// A slow engine gets fewer rounds.
			if (t > 700 && i > 0) break;
		}
		Console.WriteLine(what + "\t" + best.ToString("F3") + "\t" + r.ToString("R"));
	}

	static double Eval(string s)
	{
		byte[] u = Encoding.UTF8.GetBytes(s + "\0");
		int m = (int)Call("wasm_malloc", u.Length);
		Put(m, u);
		return Call("qjs_get_float64", (int)Call("qjs_eval", m, u.Length - 1, m + u.Length - 1, 0));
	}

	static double Start(byte[] b) { Open(b); Call("_initialize"); Call("qjs_init"); return 0; }

	static int Main(string[] a)
	{
		CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
		if (a.Length < 3) return 1;
		if (a.Length > 3) only = a[3];
		Open(File.ReadAllBytes(a[0]));
		foreach (var one in new[] { ("loop", 3000000), ("fib", 24), ("sieve", 3), ("planets", 3000), ("matrix", 2), ("checksum", 1), ("sort", 5000), ("particles", 50) }) Time("C " + one.Item1, 7, () => Call(one.Item1, one.Item2));
		byte[] b = File.ReadAllBytes(a[1]);
		Time("QuickJS starts", 5, () => Start(b));
		Start(b);
		Eval(Js + "0");
		Time("JS fib(20)", 7, () => Eval("fib(20)"));
		Time("JS 20,000 objects", 4, () => Eval("obj(20000)"));
		string games = File.ReadAllText(a[2]).TrimEnd().TrimEnd(';');
		Eval("var G=(" + games.Substring(games.IndexOf("(function", StringComparison.Ordinal)) + ");0");
		foreach (string n in new[] { "entities", "vectors", "particles", "path", "events", "inventory", "results", "behaviour", "parse" })
			Time("JS " + n, 4, () => Eval("Number(G.game_" + n + "(Math.ceil(G.game_" + n + ".steps/20)))"));
		// Scripts that JZ compiled, when modules.sh made them. Not every engine has all that they need.
		foreach (string n in new[] { "fib", "loop", "objects", "text", "event" })
		{
			string file = Path.Combine(Path.GetDirectoryName(a[0]), "jz-" + n + ".wasm");
			if (!File.Exists(file)) continue;
			try { Open(File.ReadAllBytes(file)); try { Call("_start"); } catch (Exception) { } Time("JZ " + n, 7, () => Call("run")); }
			catch (Exception e) { Console.Error.WriteLine("JZ " + n + ": " + e.Message); }
		}
		return 0;
	}
}
