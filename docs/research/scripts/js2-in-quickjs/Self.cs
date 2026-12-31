using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using PocketWasm;

static class Program
{
	static Instance e;
	static int Put(string s) { byte[] b = Encoding.UTF8.GetBytes(s + "\0"); int at = (int)e.Call("wasm_malloc", b.Length); e.Memory.Write(at, b); return at; }
	static string Run(string s)
	{
		int n = Encoding.UTF8.GetByteCount(s), at = Put(s), o = (int)e.Call("wasm_malloc", 16), f = Put("x.js");
		long r = e.Call("qjs_eval", at, n, f, 0);
		e.Call("wasm_free", at);
		if (e.Call("qjs_is_exception", r) != 0) return "exception";
		int p = (int)e.Call("qjs_get_string_len", r, o);
		return p == 0 ? "?" : e.Memory.Text(p, Math.Min(2000, BitConverter.ToInt32(e.Memory.Read(o, 4).ToArray(), 0)));
	}
	static int Main(string[] a)
	{
		if (a.Length < 3) return 1;
		var store = new Store(new Limits { Fuel = long.MaxValue / 4, Bytes = 3L << 30 });
		e = new Instance(new Module(File.ReadAllBytes(a[0])), new Imports { MissingFunctionsTrap = true }, store);
		e.Call("_initialize"); e.Call("qjs_init"); e.Call("qjs_set_max_stack_size", 1 << 30);
		var w = Stopwatch.StartNew();
		Console.WriteLine(Run(File.ReadAllText(a[1]) + "\n;'loaded'") + " " + w.Elapsed.TotalSeconds + " s " + (store.BytesUsed >> 20) + " MB"); w.Restart();
		Run(File.ReadAllText(a[2]));
		while (e.Call("qjs_is_job_pending") > 0) e.Call("qjs_execute_pending_job");
		Console.WriteLine(Run("globalThis.done") + " " + w.Elapsed.TotalSeconds + " s " + (store.BytesUsed >> 20) + " MB");
		return 0;
	}
}
