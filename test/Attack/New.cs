// The parts that came after the first attacks: joined modules, Link, memory in pieces with several memories and pages of one byte, files for WASI.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using WasmCore;
using static Build;

static class New
{
	static readonly byte[] none = null;

	public static void All(Tests t)
	{
#if !WASM_NO_JOIN && !WASM_NO_PAUSE
		Joining(t);
#endif
		Linking(t); Lengths(t);
#if !WASM_NO_MEMORIES
		Model(t);
#endif
#if !WASM_NO_SERVICES
		Files_(t);
#endif
	}

#if !WASM_NO_JOIN && !WASM_NO_PAUSE
	// ---- Joiner.cs

	// call(i): function i of the table, () -> i32. join and leave are those of the core.
	static Module Caller() { return new Module(new Build().Type("ii", "i").Type("i", "").Type("", "i").Type("i", "i").Add(2, "wasm", "join", 0, 0).Add(2, "wasm", "leave", 0, 1).Add(4, Func, 0, 20).Add(5, 0, 2)
		.Function(3, none, 0x20, 0, 0x11, 2, 0).Function(2, none, 0x41, 11).Function(2, none, 0x41, 22).Function(2, none, 0x41, 33)
		// often(n): joins the module at 1000 with the length n and lets go of it, for ever.
		.Function(1, none, 0x03, 0x40, 0x41, S(1000), 0x20, 0, 0x10, 0, 0x10, 1, 0x0C, 0, 0x0B)
		.Function(0, none, 0x20, 0, 0x20, 1, 0x10, 0).Function(1, none, 0x20, 0, 0x10, 1)
		.Export("join", 0, 7).Export("leave", 0, 8).Export("call", 0, 2).Export("a", 0, 3).Export("b", 0, 4).Export("c", 0, 5).Export("often", 0, 6).Export("t", 1, 0).Export("m", 2, 0).Bytes()); }

	// A module whose function stands at a place of the table, counts n down and gives a number.
	static byte[] Counts(int place, int n, int gives)
	{
		return new Build().Type("", "i").Add(2, "env", "table", 1, Func, 0, 1).Function(0, new byte[] { 1, 1, I32 }, 0x41, S(n), 0x21, 0, 0x03, 0x40, 0x20, 0, 0x41, 1, 0x6B, 0x22, 0, 0x0D, 0, 0x0B, 0x41, S(gives)).Add(9, 0, 0x41, S(place), 0x0B, 1, 0).Bytes();
	}

	static void Joining(Tests t)
	{
		Module module = Caller();
		Func<Instance, byte[], long> join = (to, m) => { to.Memory.Write(1000, m); return to.Call("join", 1000, m.Length); };

		// One joiner for the modules of two stores. In the first one a joined function is paused while its module is to go.
		var joiner = new Joiner();
		Instance one = new Instance(module, joiner.AddTo(new Imports()), new Store()), two = new Instance(module, joiner.AddTo(new Imports()), new Store());
		string got = Misbehave.End(() =>
		{
			long id = join(one, Counts(1, 1000, 5));
			Execution x = one.Begin("call", 1); x.Run(50);
			one.Call("leave", id);
			long before = two.Store.BytesUsed;
			join(two, Counts(1, 10, 6));
			string b = two.Call("a") + " " + two.Call("b") + " " + two.Call("c") + " " + two.Call("call", 1);
			while (!x.Run(100)) { }
			if (b + " " + x.Result != "11 22 33 6 5") throw new Exception(b + " " + x.Result);
		});
		t.Same("one joiner for two stores", got, "returned");

		// A module that joins and lets go for ever takes no more memory than its limit, and what counts comes back.
		var limits = new Limits { Bytes = 4 << 20, Fuel = 200000000 };
		one = new Instance(module, new Joiner().AddTo(new Imports()), new Store(limits));
		byte[] small = Counts(1, 10, 6); one.Memory.Write(1000, small);
		join(one, small); one.Call("leave", 1);
		long used = one.Store.BytesUsed; string end = "";
		var w = Stopwatch.StartNew();
		long kept = Misbehave.Kept(() => { end = Misbehave.End(() => one.Call("often", small.Length)); return one; }, out _);
		t.Note("  joined and let go for " + w.ElapsedMilliseconds + " ms: " + end + ", counts " + (one.Store.BytesUsed - used) + " bytes more, keeps " + (kept >> 10) + " KB more");
		t.Check("a module that joins for ever", end == "Limit" && one.Store.BytesUsed - used < 2000 && kept < 1 << 20 && w.ElapsedMilliseconds < 10000, end + ", counts " + (one.Store.BytesUsed - used) + ", keeps " + kept + ", " + w.ElapsedMilliseconds + " ms");
	}
#endif

	// ---- Instance.Link

	static void Linking(Tests t)
	{
		byte[] gives2 = new Build().Type("", "i").Function(0, none, 0x41, 2).Export("say", 0, 0).Bytes(), gives3 = new Build().Type("", "i").Function(0, none, 0x41, 3).Export("say", 0, 0).Bytes();
		// ask: what the import says. It exports the import again.
		Func<string, Module> asks = from => new Module(new Build().Type("", "i").Add(2, from, "say", 0, 0).Function(0, none, 0x10, 0).Export("say", 0, 0).Export("ask", 0, 1).Bytes());
		var store = new Store();
		var game = new Instance(asks("game"), new Imports().Add("game", "say", ":i", c => 1), store);
		var plugin = new Instance(asks("m"), new Imports().Add("m", game), store);
		plugin.Link("m", new Instance(new Module(gives2), null, store));
		t.Same("Link leaves other instances alone", plugin.Call("ask") + " " + game.Call("ask"), "2 1");
		foreach (bool before in new[] { false, true })
		{
			store = new Store();
			plugin = new Instance(asks("m"), new Imports().Add("m", new Instance(new Module(gives3), null, store)), store);
			if (before) plugin.Call("ask");
			plugin.Link("m", new Instance(new Module(gives2), null, store));
			t.Same("Link in the place of a function of a module" + (before ? ", after a call" : ""), plugin.Call("ask") + "", "2");
		}
	}

	// ---- lengths of 2^31 and more

	static void Lengths(Tests t)
	{
		// The memory has 4 GB, of which nothing is there.
		var store = new Store(new Limits { Bytes = 1L << 33 });
		string bad = "";
		foreach (string what in new[] { "bytes", "text", "read", "write" })
			foreach (uint length in new[] { 1U << 31, (1U << 31) + 5, uint.MaxValue - 65536, uint.MaxValue })
				foreach (int at in new[] { 0, 7 })
				{
					HostFunction f = c => { if (what == "bytes") c.Bytes(0); else if (what == "text") c.Text(0); else if (what == "read") c.Memory.Read(c.Int(0), c.Int(1)); else c.Memory.Write(c.Int(1), new byte[70000]); return 0; };
					var module = new Module(new Build().Type("ii").Type().Add(2, "e", "h", 0, 0).Add(5, 0, U(65536)).Function(1, none, 0x41, at, 0x41, S((int)length), 0x10, 0).Export("f", 0, 1).Bytes());
					string end = Misbehave.End(() => new Instance(module, new Imports().Add("e", "h", "ii:", f), new Store(new Limits { Bytes = 1L << 33 })).Call("f"));
					if (end != "Trap" && end != "Limit" && end != "returned") bad += what + " " + length + ": " + end + "; ";
				}
		t.Same("a length above 2^31 in a memory of 4 GB", bad.Length > 300 ? bad.Substring(0, 300) : bad, "");
	}

#if !WASM_NO_MEMORIES
	// ---- memories against arrays of bytes

	static void Model(Tests t)
	{
		// Memory 0 has pages of 64 KB, 1 the same with addresses of 64 bits, 2 pages of one byte. For each one: load and store of each width, fill, discard, grow, size; and copies between each two.
		const byte v = 0x7B;
		var b = new Build().Type("i", "l").Type("il").Type("iii").Type("ii").Type("i", "i").Add(1, 0x60, Types(1, I32), Types(1, v)).Add(1, 0x60, Types(1, I32), Types(1, I64))
			.Add(5, 1, 3, 8).Add(5, 5, 3, 8).Add(5, 9, U(150001), U(300000), 0).Add(12, 1).Add(11, 1, U(200), Repeat(20, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10));
		int n = 0; Action<string, int, object[]> f = (name, type, code) => { b.Function(type, none, code).Export(name, 0, n++); };
		int[] sizes = { 1, 2, 4, 8 }; int[] loads = { 0x31, 0x33, 0x35, 0x29 }, stores = { 0x3C, 0x3D, 0x3E, 0x37 };
		for (int m = 0; m < 3; m++)
		{
			byte[] at = m == 1 ? Join(0x20, 0, 0xAD) : Join(0x20, 0), size = m == 1 ? Join(0x20, 2, 0xAD) : Join(0x20, 2), two = m == 1 ? Join(0x20, 1, 0xAD) : Join(0x20, 1);
			for (int k = 0; k < 4; k++)
			{
				f("load" + k + m, 0, new object[] { at, loads[k], 64, m, 0 });
				f("store" + k + m, 1, new object[] { at, 0x20, 1, stores[k], 64, m, 0 });
				f("offset" + k + m, 0, new object[] { at, 0x42, 0, 0x1A, loads[k], 64, m, U(65530) });
#if !WASM_NO_SIMD
				// A lane of a vector: 7, 6, 5 for 1, 2, 4 bytes ... the lane is the last one.
				f("lane" + k + m, 1, new object[] { at, 0x20, 1, 0xFD, 18, 0xFD, 88 + k, 64, m, 0, 0 });
				f("into" + k + m, 0, new object[] { at, 0x42, 0, 0xFD, 18, 0xFD, 84 + k, 64, m, 0, 0, 0xFD, 29, 0 });
#endif
			}
#if !WASM_NO_SIMD
			f("vlow" + m, 0, new object[] { at, 0xFD, 0, 64, m, 0, 0xFD, 29, 0 }); f("vhigh" + m, 0, new object[] { at, 0xFD, 0, 64, m, 0, 0xFD, 29, 1 });
			f("vset" + m, 1, new object[] { at, 0x20, 1, 0xFD, 18, 0xFD, 11, 64, m, 0 });
#endif
			f("fill" + m, 2, new object[] { at, 0x20, 1, size, 0xFC, 11, m });
			f("init" + m, 2, new object[] { at, 0x20, 1, 0x20, 2, 0xFC, 8, 0, m });
			f("discard" + m, 3, new object[] { at, two, 0xFC, 18, m });
			f("grow" + m, 4, new object[] { at, 0x40, m, m == 1 ? new byte[] { 0xA7 } : new byte[0] });
			for (int k = 0; k < 3; k++)
			{
				byte[] from = k == 1 ? Join(0x20, 1, 0xAD) : Join(0x20, 1), many = m == 1 && k == 1 ? Join(0x20, 2, 0xAD) : Join(0x20, 2);
				f("copy" + m + k, 2, new object[] { at, from, many, 0xFC, 10, m, k });
			}
			b.Export("m" + m, 2, m);
		}
		var one = Misbehave.Make(b.Bytes());
		var random = new Random(11);
		var model = new List<byte[]> { new byte[3 << 16], new byte[3 << 16], new byte[150001] };
		var memories = new[] { (Memory)one.Export("m0"), (Memory)one.Export("m1"), (Memory)one.Export("m2") };
		var data = new byte[200]; for (int i = 0; i < 200; i++) data[i] = (byte)(i % 10 + 1);
		// Places near the edges of pieces and of the memory.
		Func<int, int> place = m => { int r = random.Next(20); long x = r < 14 ? random.Next(0, 6) * 65536L + random.Next(-20, 20) : r < 18 ? model[m].Length + random.Next(-20, 20) : random.Next(0, model[m].Length); return (int)(x < 0 ? x + 40 : x); };
		Func<int> length = () => { int r = random.Next(10); return r < 5 ? random.Next(0, 40) : r < 8 ? 65536 * random.Next(1, 3) + random.Next(-3, 3) : random.Next(0, 200000); };
		string bad = ""; int traps = 0; var said = new Dictionary<string, int>();
		const int rounds = 60000;
		for (int i = 0; i < rounds && bad == ""; i++)
		{
			int m = random.Next(3), what = random.Next(16), at = place(m), k = random.Next(4), size = sizes[k]; long x = (long)random.Next() << 33 ^ random.Next(), got = 0, want = 0;
			byte[] now = model[m]; string name = null; bool fits; long[] a;
			Action change = () => { };
			Func<int, int, long> read = (p, s) => { long r = 0; for (int j = s - 1; j >= 0; j--) r = r << 8 | now[p + j]; return r; };
			Action<int, int, long> write = (p, s, value) => { for (int j = 0; j < s; j++) now[p + j] = (byte)(value >> j * 8); };
			switch (what)
			{
				case 0: case 1: name = "load" + k + m; a = new long[] { at }; fits = at + size <= now.Length; if (fits) want = read(at, size); break;
				case 2: case 3: name = "store" + k + m; a = new long[] { at, x }; fits = at + size <= now.Length; change = () => write(at, size, x); break;
				case 4: name = "offset" + k + m; a = new long[] { at }; fits = at + 65530 + size <= now.Length; if (fits) want = read(at + 65530, size); break;
#if !WASM_NO_SIMD
				case 5: name = "lane" + k + m; a = new long[] { at, x }; fits = at + size <= now.Length; change = () => write(at, size, x); break;
				case 6: name = "into" + k + m; a = new long[] { at }; fits = at + size <= now.Length; if (fits) want = read(at, size); break;
				case 7: name = "vlow" + m; a = new long[] { at }; fits = at + 16 <= now.Length; if (fits) want = read(at, 8); break;
				case 8: name = "vhigh" + m; a = new long[] { at }; fits = at + 16 <= now.Length; if (fits) want = read(at + 8, 8); break;
				case 9: name = "vset" + m; a = new long[] { at, x }; fits = at + 16 <= now.Length; change = () => { write(at, 8, x); write(at + 8, 8, x); }; break;
#endif
				case 10: { int s = length(), value = random.Next(2) * random.Next(256); name = "fill" + m; a = new long[] { at, value, s }; fits = (long)at + s <= now.Length; change = () => { for (int j = 0; j < s; j++) now[at + j] = (byte)value; }; } break;
				case 11: { int s = random.Next(0, 210), from = random.Next(0, 210); name = "init" + m; a = new long[] { at, from, s }; fits = (long)at + s <= now.Length && from + s <= 200; change = () => Array.Copy(data, from, now, at, s); } break;
				case 12: { int s = random.Next(3) << 16, p = m == 2 ? at : at >> 16 << 16; if (m == 2) s = length(); name = "discard" + m; a = new long[] { p, s }; fits = (long)p + s <= now.Length; change = () => Array.Clear(now, p, s); } break;
				case 13: if (random.Next(40) > 0) continue; { int by = m == 2 ? random.Next(20000) : random.Next(2); name = "grow" + m; a = new long[] { by }; fits = true; int page = m == 2 ? 1 : 65536; long most = m == 2 ? 300000 : 8 << 16; want = now.Length / page; if (now.Length + (long)by * page > most) want = -1; else change = () => { Array.Resize(ref now, now.Length + by * page); model[m] = now; }; } break;
				default: { int other = random.Next(3), s = length(), from = place(other); if (random.Next(2) == 0 && other == m) from = Math.Max(0, at + random.Next(-70, 70)); byte[] source = model[other]; name = "copy" + m + other; a = new long[] { at, from, s }; fits = (long)at + s <= now.Length && (long)from + s <= source.Length; change = () => Array.Copy(source, from, now, at, s); } break;
			}
			string end = Misbehave.End(() => got = one.Call(name, a));
			said[name.Substring(0, name.Length - 1)] = 1;
			if (fits) change(); else traps++;
			if (end != (fits ? "returned" : "Trap") || got != want) bad = "round " + i + ", " + name + "(" + string.Join(", ", a) + "): " + end + " " + got + ", want " + (fits ? "returned " + want : "Trap");
			// All bytes now and then, through C# too.
			if (bad == "" && i % 60 == 0)
				for (int j = 0; j < 3 && bad == ""; j++)
				{
					if (memories[j].Size != model[j].Length) { bad = "round " + i + ": memory " + j + " has " + memories[j].Size + " bytes, want " + model[j].Length; break; }
					ReadOnlySpan<byte> all = memories[j].Read(0, model[j].Length);
					if (!all.SequenceEqual(model[j])) { int d = 0; while (all[d] == model[j][d]) d++; bad = "round " + i + ", after " + name + "(" + string.Join(", ", a) + "): byte " + d + " of memory " + j + " is " + all[d] + ", want " + model[j][d]; }
				}
		}
		t.Same("memories against arrays", bad, "");
		t.Note("  " + rounds + " operations on three memories, " + traps + " of them did not fit");
		// The state goes into another instance.
		byte[] state = one.Save(); var next = Instance.Continue(state, one.Module);
		bool same = true; for (int j = 0; j < 3; j++) same &= ((Memory)next.Export("m" + j)).Read(0, model[j].Length).SequenceEqual(model[j]);
		t.Check("a state of three memories", same, "other bytes");
	}
#endif

#if !WASM_NO_SERVICES
	// ---- Services.cs, Files.cs

	static void Files_(Tests t)
	{
		var between = new Module(new Build().Type().Function(0, none).Bytes());
		t.Same("a program without a memory", Misbehave.End(() => new Services().Start(new Module(new Build().Type().Function(0, none).Export("_start", 0, 0).Bytes()), between)), "Unlinkable");

		string folder = Path.Combine(Path.GetTempPath(), "attack-files-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(folder);
		try
		{
			var services = new Services { Folder = folder };
			var b = new Build().Type("iiii", "i").Type("iiii", "").Type("", "");
			b.Add(2, "app", "open", 0, 0).Add(2, "app", "info", 0, 0).Add(5, 0, 1);
			// ask(folder, path, length, to): info, for ever.
			b.Function(1, none, 0x03, 0x40, 0x20, 0, 0x20, 1, 0x20, 2, 0x20, 3, 0x10, 1, 0x1A, 0x0C, 0, 0x0B)
				.Function(0, none, 0x20, 0, 0x20, 1, 0x20, 2, 0x20, 3, 0x10, 0).Export("open", 0, 3).Function(0, none, 0x20, 0, 0x20, 1, 0x20, 2, 0x20, 3, 0x10, 1).Export("info", 0, 4).Export("ask", 0, 2).Export("m", 2, 0);
			var limits = new Limits();
			var one = new Instance(new Module(b.Bytes()), services.AddTo(new Imports()), new Store(limits));
			Func<string, int, long> open = (path, how) => { byte[] text = Encoding.UTF8.GetBytes(path); one.Memory.Write(100, text); return one.Call("open", 3, 100, text.Length, how); };
			for (int i = 0; i < 4000; i++) services.WriteFile("f" + i, new byte[0]);
			services.WriteFile("d/x", new byte[3]);
			// Each part of the path looks through all names. A path has up to 4096 bytes.
			var long_ = new StringBuilder(); while (long_.Length < 4080) long_.Append("d/../"); long_.Append("d/x");
			byte[] p = Encoding.UTF8.GetBytes(long_.ToString()); one.Memory.Write(100, p);
			long found = one.Call("info", 3, 100, p.Length, 8000);
			const long fuel = 5000000; limits.Fuel = fuel;
			var w = Stopwatch.StartNew(); string end = Misbehave.End(() => one.Call("ask", 3, 100, p.Length, 8000));
			double ns = w.Elapsed.TotalMilliseconds * 1e6 / fuel;
			t.Check("step: a long path", end == "Limit" && found == 0 && ns < 25, end + " " + found + ", " + ns.ToString("0.0") + " ns with 4000 files, so ten billion steps are " + (int)(ns * 10) + " s");
		}
		finally { Directory.Delete(folder, true); }
	}
#endif
}
