// Limits, traps and changes between interpreted and compiled functions: limits limits.wasm plain.wasm. Also a program for il2cpp, so C# 9 and .NET Standard 2.1 only. Ends with 1 when something is wrong.
using System;
using System.IO;
using System.Threading;
using WasmCore;

static class Program
{
	static int wrong, right;
	static string way;
	static byte[] file;
	static Func<Module, bool> attach;

	static void Is(string what, object got, object want) { if (Equals(got, want)) right++; else { wrong++; Console.WriteLine(way + ": WRONG " + what + ": " + got + " and not " + want); } }

	static Instance Make(Limits limits = null)
	{
		var module = new Module(file);
		Is("attached", attach(module), true);
		Instance i = null;
		int turn = 0;
		var imports = new Imports();
		imports.Add("h", "again", "i:i", c =>
		{
			switch (c.Int(0))
			{
				case 0: return i.Call("grow", 1);
				case 1: try { return i.Call("divide", 1, 0); } catch (WasmTrap e) { return e.Message == "integer divide by zero" ? 11 : -1; }
				case 2: try { return i.Call("catches", 3) + i.Call("throws", 0); } catch (WasmTrap e) { return e.Kind == TrapKind.Exception ? 12 : -1; }
				case 3: return i.Call("host", 3);
				case 4: i.Call("endless"); return 0;
				case 6: try { i.Call("deep", 1000000); return 0; } catch (WasmTrap e) { return e.Message == "call stack exhausted" ? 16 : -1; }
#if !WASM_NO_PAUSE
				case 7: c.Wait(); return 0;
#endif
				default: return ++turn;
			}
		});
		imports.Add("h", "say", "ilfd:l", c => c.Int(0) + c.Long(1) + (long)(c.Float(2) * 2) + (long)(c.Double(3) * 10));
		var objects = new object[] { "first", "second" };
		int made = 0;
#if WASM_NO_GC
		imports.Add("h", "new", ":e", c => ++made).Add("h", "collect", "i:", c => 0).Add("h", "good", "e:i", c => c.Int(0) == made - 1 ? 1 : 0);
#else
		imports.Add("h", "new", ":e", c => i.Store.Reference(objects[made++ & 1])).Add("h", "collect", "i:", c => { i.Store.Collect(); return 0; }).Add("h", "good", "e:i", c => i.Store.Object(c.Long(0)) == objects[0] ? 1 : 0);
#endif
		return i = new Instance(module, imports, new Store(limits));
	}

	static string Try(Instance i, string name, params long[] a) { try { return i.Call(name, a).ToString(); } catch (WasmTrap e) { return e.Kind + ": " + e.Message; } }

	static void All()
	{
		const string stack = "Limit: call stack exhausted", fuel = "Limit: out of fuel";
		var few = new Limits { Fuel = 10000000 };
		Instance i = Make(few);
		Is("endless", Try(i, "endless"), fuel);
		Is("endless2", Try(i, "endless2", 1), fuel);
		Is("endless3", Try(i, "endless3"), fuel);
		Is("endless4", Try(i, "endless4"), fuel); Is("endless5", Try(i, "endless5"), fuel); Is("endless6", Try(i, "endless6"), fuel);
		Is("endless7", Try(i, "endless7"), fuel); Is("endless8", Try(i, "endless8"), fuel);
		foreach (string f in new[] { "pieces", "pieces2" }) { i.Call(f, 100, 1); i.Call(f, 100, 1); long used = few.Fuel - i.Store.Fuel; Is(f + " cost " + used, used > 100 * 40 * 3 && used < 100 * 40 * 10, true); }
		foreach (string f in new[] { "deep", "deep2", "deep3", "wide" })
		{
			Is(f + " a little", Try(i, f, 100), "100");
			Is(f + " too much", Try(i, f, 1000000), stack);
			// Nothing is lost by it.
			Is(f + " a little again", Try(i, f, 100), "100");
		}
		// A limit for the depth holds for both kinds, though compiled functions reach it a bit earlier.
		Instance flat = Make(new Limits { Depth = 1000 });
		foreach (string f in new[] { "deep", "deep2", "deep3" }) { Is(f + " 40 of 1000", Try(flat, f, 40), "40"); Is(f + " 2000 of 1000", Try(flat, f, 2000), stack); }

		Is("grows", Try(i, "grows", 2), "1077"); Is("pages", i.Memory.Pages, 3L);
		Is("grows2", Try(Make(), "grows2", 1), "5");
		Is("grows3", Try(Make(), "grows3", 1), "6"); Is("grows4", Try(Make(), "grows4", 1), "7");
		Is("too large", Try(i, "grow", 1000), "-1");
		Is("C# makes it grow", Try(i, "host", 0), "4"); Is("pages", i.Memory.Pages, 4L);

		var results = new long[3];
		i.Function("two_b").Call(new long[] { 3, 4 }, results);
		Is("several results", results[0] + " " + results[1] + " " + Bits.Double(results[2]), "5 5 3");
		Is("several results of both kinds", Bits.Double(i.Call("two_c", 1)), 10000000010.0);

		foreach (string f in new[] { "holds", "holds2", "holds3" }) Is(f, Try(i, f, 1), "1");
		Is("thrown", Try(i, "throws", 0), "Exception: uncaught exception");
		Is("thrown far", Try(i, "through", 7), "Exception: uncaught exception");
		Is("caught", Try(i, "catches", 5), "47");
		Is("caught behind a tail call", Try(i, "catches2", 5), "9");
		Is("after it", Try(i, "deep", 100), "100");

		Is("trap inside C#", Try(i, "host", 1), "12");
		Is("exception inside C#", Try(i, "host", 2), "13");
		Is("C# again and again", Try(i, "host", 3), "Limit: C# and the module call each other too deep");
		Is("fuel inside C#", Try(i, "host", 4), fuel);
		Is("stack inside C#", Try(i, "host", 6), "17");
		Is("twice", Try(i, "host2", 1), "14");
		Is("arguments for C#", Try(i, "says", 4), (4 - 9000000000 + 3 + 1).ToString());
#if !WASM_NO_PAUSE
		// Only a call without a compiled function in it can wait.
		string end = "";
		Execution x = i.Begin("host2", 7);
		try { x.Run(1000); end = x.IsWaiting ? "waits" : "goes on"; x.Stop(); } catch (WasmTrap e) { end = e.Message.Substring(0, 30); }
		Is("wait", end, way == "interpreted" ? "waits" : "a C# function can only wait in ");
		x = i.Begin("deep2", 100);
		while (!x.Run(3)) { }
		Is("in slices", x.Result, 100L);
#endif
		((Global)i.Export("g")).Value = 0;
		Is("divide", Try(i, "divide", 7, 0), "Trap: integer divide by zero"); Is("global before the trap", ((Global)i.Export("g")).Value, 1L);
		Is("divide", Try(i, "divide", int.MinValue, -1), "Trap: integer overflow");
		Is("outside", Try(i, "outside", 0), "Trap: out of bounds memory access"); Is("outside", Try(i, "outside", -1), "Trap: out of bounds memory access");
		Is("never", Try(i, "never"), "Trap: unreachable");
	}

	static long Used(Instance i, string f, long n) { i.Call(f, n); return i.Store.Limits_Fuel() - i.Store.Fuel; }
	static long Limits_Fuel(this Store s) { return new Limits().Fuel; }

	static int Main(string[] a)
	{
		file = File.ReadAllBytes(a[0]);
		var ways = new (string, Func<Module, bool>)[] { ("interpreted", m => true), ("compiled", Whole.Attach), ("every second one", Second.Attach), ("every other one", Other.Attach) };
		foreach (var one in ways)
		{
			way = one.Item1; attach = one.Item2;
			Exception e = null;
			// As much as the main thread has on iPhones and on Windows.
			var t = new Thread(() => { try { All(); } catch (Exception x) { e = x; } }, 1 << 20);
			t.Start(); t.Join();
			if (e != null) { wrong++; Console.WriteLine(way + ": " + e); }
		}
		way = "memory of two";
		var keeps = new Module(File.ReadAllBytes(a[2]));
		Is("attached", Keeps.Attach(keeps), true);
		var both = new Store();
		Instance k = new Instance(keeps, null, both), g = new Instance(new Module(File.ReadAllBytes(a[3])), new Imports().Add("keeps", k), both);
		k.Call("set", g.Call("me"));
		Is("read behind the old end", Try(k, "f"), "99"); Is("written after it grew", Try(k, "at8"), "55");
		way = "linked late";
		var late = new Module(File.ReadAllBytes(a[4]));
		Is("attached", Late.Attach(late), true);
		Instance l = new Instance(late, new Imports { MissingFunctionsTrap = true }, both);
		Is("before", Try(l, "f"), "Trap: nothing gives the function x.g"); l.Link("x", g); Is("after", Try(l, "f"), "7");
		way = "another file";
		var changed = (byte[])file.Clone(); changed[changed.Length - 1] ^= 1;
		Is("attached", Whole.Attach(new Module(changed, false)), false);

		way = "fuel";
		byte[] plain = File.ReadAllBytes(a[1]);
		var compiled = new Module(plain);
		Is("attached", Plain.Attach(compiled), true);
		Instance p = new Instance(new Module(plain)), q = new Instance(compiled);
		foreach (var one in new[] { ("loop", 1000), ("fib", 15), ("sieve", 1), ("planets", 10), ("matrix", 1), ("checksum", 1), ("sort", 1000), ("particles", 5) })
		{
			Is(one.Item1, q.Call(one.Item1, one.Item2), p.Call(one.Item1, one.Item2));
			double r = (double)Used(q, one.Item1, one.Item2) / Used(p, one.Item1, one.Item2);
			Console.WriteLine("fuel of " + one.Item1 + ": " + r.ToString("F2") + " of what the interpreter takes");
			Is(one.Item1 + " takes about as much fuel", r > 0.5 && r < 2, true);
		}
		Console.WriteLine(right + " right, " + wrong + " wrong");
		return wrong > 0 ? 1 : 0;
	}
}
