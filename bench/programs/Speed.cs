// Times for speed.sh: app plain.wasm quickjs.wasm. Milliseconds, the best of some rounds.
using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using WasmCore;

static class Program
{
	const string Js = "function run(n){let s=0;let i=0;do{s=((s+i)|0)^(i<<1);i=(i+1)|0}while(i<n);return s} function fib(n){return n<2?n:fib(n-1)+fib(n-2)} function obj(n){let a=[];for(let i=0;i<n;i++)a.push({x:i,y:i*2});let s=0;for(const o of a)s+=o.x+o.y;return s} ";
	static Instance I;

	static void Best(string what, int rounds, Func<double> f)
	{
		double best = 1e9, r = 0;
		for (; rounds > 0; rounds--) { var w = Stopwatch.StartNew(); r = f(); best = Math.Min(best, w.Elapsed.TotalMilliseconds); }
		Console.WriteLine(what + "\t" + best.ToString("F2") + "\t" + r);
	}

	static double Eval(string s)
	{
		byte[] u = Encoding.UTF8.GetBytes(s + "\0");
		int m = (int)I.Call("wasm_malloc", u.Length);
		u.CopyTo(I.Memory.Bytes.Slice(m));
		return Bits.Double(I.Call("qjs_get_float64", I.Call("qjs_eval", m, u.Length - 1, m + u.Length - 1, 0)));
	}

	static double Start(byte[] b) { I = new Instance(new Module(b)); I.Call("_initialize"); I.Call("qjs_init"); return 0; }

	static int Main(string[] a)
	{
		if (a.Length < 2) return 1;
		I = new Instance(new Module(File.ReadAllBytes(a[0])));
		Best("loop of 10 million", 3, () => I.Call("run", 10000000));
		Best("fib(27)", 5, () => I.Call("fib", 27));
		byte[] b = File.ReadAllBytes(a[1]);
		Best("QuickJS reads", 5, () => new Module(b).ExportNames.Length);
		Best("QuickJS starts", 3, () => Start(b));
		Eval(Js + "0");
		Best("JS fib(20)", 7, () => Eval("fib(20)"));
		Best("JS 20,000 objects", 5, () => Eval("obj(20000)"));
		return 0;
	}
}
