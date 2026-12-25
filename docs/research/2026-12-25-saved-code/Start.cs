// How long a start takes and which part of it is compiling: app MODULES
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using WasmCore;
using WasmCore.Scripts;

static class Program
{
	sealed class LongJump : Exception { }
	static double Ms(long t) { return t * 1000.0 / Stopwatch.Frequency; }

	static Func<byte[], byte[], Instance> Quick(string script) => (file, state) =>
	{
		var module = Mod(file);
		var imports = new Imports { MissingFunctionsTrap = true }.Add("env", "host_call", null, c => 0);
		imports.Add("env", "host_interrupt", null, c => 0).Add("env", "host_get_timezone_offset", null, c => 0).Add("env", "host_promise_rejection", null, c => 0);
		new Wasi().AddTo(imports, module);
		Instance q;
		if (state != null) q = Instance.Continue(state, module, imports);
		else { q = new Instance(module, imports); q.Call("_initialize"); q.Call("qjs_init"); }
		if (script != null)
		{
			Func<string, int> put = s => { byte[] b = Encoding.UTF8.GetBytes(s + "\0"); int at = (int)q.Call("wasm_malloc", b.Length); b.CopyTo(q.Memory.Slice(at, b.Length)); return at; };
			long r = q.Call("qjs_eval", put(script), Encoding.UTF8.GetByteCount(script), put("a.js"), 0);
			if (q.Call("qjs_is_exception", r) != 0) throw new Exception("the script failed");
		}
		return q;
	};

	static Func<byte[], byte[], Instance> Lua(string script) => (file, saved) =>
	{
		var module = Mod(file);
		Instance lua = null;
		var imports = new Imports { MissingFunctionsTrap = true };
		imports.Add("env", "_emscripten_throw_longjmp", null, c => throw new LongJump()).Add("env", "invoke_vii", null, c =>
		{
			long stack = lua.Call("stackSave");
			try { ((Table)lua.Export("__indirect_function_table"))[c.Int(0)].Call(c.Int(1), c.Int(2)); }
			catch (LongJump) { lua.Call("stackRestore", stack); lua.Call("setThrew", 1, 0); }
			return 0;
		});
		new Wasi().AddTo(imports, module);
		foreach (string name in module.ImportNames) if (name == "emscripten_date_now") imports.Add("env", name, null, c => Bits.Of(0.0));
		long state;
		if (saved != null) { lua = Instance.Continue(saved, module, imports); state = luaState; }
		else { lua = new Instance(module, imports); lua.Call("__wasm_call_ctors"); state = luaState = lua.Call("luaL_newstate"); lua.Call("luaL_openlibs", state); }
		if (script != null)
		{
			byte[] b = Encoding.UTF8.GetBytes(script + "\0");
			int at = (int)lua.Call("malloc", b.Length); b.CopyTo(lua.Memory.Slice(at, b.Length));
			if (lua.Call("luaL_loadstring", state, at) != 0 || lua.Call("lua_pcallk", state, 0, 1, 0, 0, 0) != 0) throw new Exception("the script failed");
		}
		return lua;
	};
	static long luaState;

	static bool check;
	static Module Mod(byte[] file) { long t = Stopwatch.GetTimestamp(); var m = new Module(file, check); moduleTicks += Stopwatch.GetTimestamp() - t; return m; }
	static long moduleTicks;

	static Instance Event(byte[] file, byte[] state)
	{
		var game = new Dictionary<string, Func<object[], object>> { ["playerName"] = a => "Ann", ["level"] = a => 12, ["coins"] = a => 500, ["bought"] = a => "[]", ["pay"] = a => null, ["giveItems"] = a => null, ["showOffer"] = a => null, ["hideOffer"] = a => null, ["ask"] = a => { id = a[2]; return null; }, ["askThen"] = a => { id = a[2]; return null; } };
		var s = new JzScript(Mod(file), game);
		if (withCall) { if (gift) { s.Call("visit", 7); s.Answer(id, 0); } else { s.Call("start", "{\"minutes\":60,\"discount\":25,\"minimumLevel\":5}"); s.Call("touched"); s.Answer(id, 0); } }
		return null;
	}
	static object id; static bool withCall, gift;

	static void Row(string what, Func<byte[], byte[], Instance> run, byte[] file, byte[] state, int rounds)
	{
		foreach (bool c in new[] { true, false })
		{
			check = c;
			Trial.Clear(); Trial.Read = false; Trial.Write = true; run(file, state);
			double[] all = new double[3], part = new double[3], mod = new double[3]; long n = 0, ins = 0, bytes = 0;
			for (int mode = 0; mode < 3; mode++)
			{
				if (mode == 2) Trial.WriteFile("code.bin");
				Trial.Write = false; Trial.Read = mode > 0; Trial.Honest = mode == 2; all[mode] = 1e9;
				for (int i = 0; i < rounds; i++)
				{
					Trial.Zero(); moduleTicks = 0;
					if (i % 8 == 0) GC.Collect();
					long t = Stopwatch.GetTimestamp();
					if (mode == 2) { Trial.File = File.ReadAllBytes("code.bin");  }
					run(file, state); double ms = Ms(Stopwatch.GetTimestamp() - t);
					if (ms < all[mode]) { all[mode] = ms; part[mode] = Ms(Trial.Ticks); mod[mode] = Ms(moduleTicks); }
				}
				n = Trial.Count; ins = Trial.Ins; bytes = Trial.Bytes;
			}
			Console.WriteLine("| " + what + (c ? ", checked" : "") + " | " + all[0].ToString("0.00") + " | " + mod[0].ToString("0.00") + " | " + part[0].ToString("0.00") + " | " + all[1].ToString("0.00") + " | " + part[1].ToString("0.00") + " | " + (100 * (1 - all[1] / all[0])).ToString("0") + "% | " + all[2].ToString("0.00") + " | " + (100 * (1 - all[2] / all[0])).ToString("0") + "% | " + n + " | " + bytes + " | " + ins * 16 + " |");
		}
	}

	static int Main(string[] a)
	{
		System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.InvariantCulture;
		int rounds = a.Length > 1 ? int.Parse(a[1]) : 40;
		Func<string, byte[]> f = n => File.ReadAllBytes(Path.Combine(a[0], n + ".wasm"));
		Console.WriteLine("| start | ms | module read | compiling | ms with copied code | copying | saved at most | ms as it would be | saved | functions | bytes of wasm | bytes of code |\n|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|");
		const string js = "class Item { constructor(n, p) { this.n = n; this.p = p; } toString() { return `${this.n} for ${this.p}`; } } const all = ['sword', 'shield', 'potion'].map((n, i) => new Item(n, 10 * i)); JSON.stringify({ all: all.map(String), sum: all.reduce((s, x) => s + x.p, 0), m: /sh(.*)d/.exec('a shield')[1] })";
		const string lua = "local t = {} for i = 1, 100 do t[i] = { n = 'x' .. i, p = i * 3 } end table.sort(t, function(a, b) return a.p > b.p end) return #t .. string.format('%5.2f', t[1].p) .. (string.match('a shield', 'sh(.*)d'))";
		byte[] q = f("quickjs"), l = f("lua");
		check = false; Trial.Read = false;
		byte[] qs = Quick(null)(q, null).Save(), ls = Lua(null)(l, null).Save();
		Row("QuickJS", Quick(null), q, null, rounds); Row("QuickJS and a script", Quick(js), q, null, rounds); Row("QuickJS from a saved state", Quick(null), q, qs, rounds); Row("QuickJS from a saved state and a script", Quick(js), q, qs, rounds);
		Row("Lua", Lua(null), l, null, rounds); Row("Lua and a script", Lua(lua), l, null, rounds); Row("Lua from a saved state and a script", Lua(lua), l, ls, rounds);
		withCall = false; Row("offer event", Event, f("event"), null, rounds); withCall = true; Row("offer event and three calls", Event, f("event"), null, rounds);
		if (File.Exists(Path.Combine(a[0], "gift.wasm"))) { gift = true; Row("gift event and two calls", Event, f("gift"), null, rounds); }
		Console.WriteLine("wrong checks: " + Trial.Wrong); Console.WriteLine("sizes: " + q.Length + " " + l.Length + " " + f("event").Length + "; states " + qs.Length + " " + ls.Length);
		return 0;
	}
}
