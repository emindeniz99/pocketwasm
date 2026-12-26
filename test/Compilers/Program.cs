// Runs what other compilers made: compilers call FILE.wasm NAME [NUMBERS...], compilers info FILE.wasm, compilers compare FOLDER: what compile.mts wrote, against V8. dart FILE.wasm: a program of dart2wasm.
// Ends with 1 when something differs.
using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using WasmCore;

static class Program
{
	static string Run(byte[] file, out Store store)
	{
		store = new Store(new Limits { Fuel = 20000000000 });
		try
		{
			var instance = new Instance(new Module(file), null, store);
			if (instance.Export("__module_init") != null) instance.Call("__module_init");
			Function test = instance.Function("test");
			long r = test.Call();
			return (test.Signature.EndsWith("d", StringComparison.Ordinal) ? Bits.Double(r) : r).ToString("R");
		}
		catch (WasmTrap e) { return e.Kind == TrapKind.Exception ? "exception" : e.Kind == TrapKind.Trap && e.InnerException == null ? "trap" : e.Message == "call stack exhausted" ? "stack" : e.Kind + ": " + e.Message + " " + e.InnerException; }
	}

	static int Compare(string folder)
	{
		int same = 0, right = 0, differ = 0, none = 0;
		long most = 0, bytes = 0;
		var w = Stopwatch.StartNew();
		foreach (string list in Directory.GetFiles(folder, "list-*.txt"))
			foreach (string line in File.ReadAllLines(list))
			{
				string[] p = line.Split('\t');
				if (p[2].StartsWith("no module", StringComparison.Ordinal)) { none++; continue; }
				byte[] file = File.ReadAllBytes(Path.Combine(folder, p[0]));
				bytes += file.Length;
				string got = Run(file, out Store store);
				most = Math.Max(most, store.BytesUsed);
				if (got == p[2]) { same++; if (got == "1") right++; } else { differ++; Console.WriteLine(p[0] + " " + p[1] + ": V8 " + p[2] + ", here " + got); }
			}
		Console.WriteLine(same + differ + " modules of " + bytes / Math.Max(1, same + differ) / 1024 + " KB: " + same + " as in V8, " + right + " of these pass their test, " + differ + " differ; " + none + " without a module; at most " + most / 1024 + " KB in a store; " + (w.ElapsedMilliseconds / Math.Max(1, same + differ)) + " ms each");
		return differ > 0 || same == 0 ? 1 : 0;
	}

	// Dart's compiler expects a JavaScript engine: its texts are texts of the host. Here each is a string of C#, which the module refers to and which C# frees when the module forgets it.
	// The functions of "dart2wasm" have letters for names; these are the ones that Dart 3.14.5 gives for a.dart, of the 16 those that it calls.
	static void Dart(Module module)
	{
		var store = new Store();
		string Text(Call c, int i) { var s = store.Object(c.Long(i)) as string; if (s == null) throw new WasmTrap(TrapKind.Trap, "not a text"); return s; }
		var imports = new Imports { MissingFunctionsTrap = true };
		string[] names = module.ImportNames;
		// Constant texts are imports whose names are what they say.
		for (int i = 0; i < names.Length; i += 2) if (names[i] == "") imports.Add("", names[i + 1], new Global(store, 'e', store.Reference(names[i + 1])));
		imports.Add("WebAssembly", "JSTag", new Tag(store, "e:"));
		imports.Add("dart2wasm", "B", null, c => { Console.WriteLine(Text(c, 0)); return 0; });
		imports.Add("dart2wasm", "C", null, c => store.Reference(c.Double(0).ToString("R")));
		imports.Add("dart2wasm", "H", null, c => store.Reference(Convert.ToString(c.Int(0), c.Int(1))));
		imports.Add("dart2wasm", "I", null, c => store.Reference(Convert.ToString(c.Long(0), c.Int(1))));
		imports.Add("dart2wasm", "K", null, c => 0);
		imports.Add("dart2wasm", "F", null, c => store.Reference("no stack"));
		imports.Add("wasm:js-string", "concat", null, c => store.Reference(Text(c, 0) + Text(c, 1)));
		imports.Add("wasm:js-string", "equals", null, c => (string)store.Object(c.Long(0)) == (string)store.Object(c.Long(1)) ? 1 : 0);
		imports.Add("wasm:js-string", "test", null, c => store.Object(c.Long(0)) is string ? 1 : 0);
		imports.Add("wasm:js-string", "compare", null, c => Math.Sign(string.CompareOrdinal(Text(c, 0), Text(c, 1))));
		imports.Add("wasm:js-string", "length", null, c => Text(c, 0).Length);
		imports.Add("wasm:js-string", "charCodeAt", null, c => Text(c, 0)[c.Int(1)]);
		new Instance(module, imports, store).Call("$invokeMain", 0);
	}

	static int Main(string[] a)
	{
		CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
		if (a[0] == "compare") return Compare(a[1]);
		if (a[0] == "dart") { Dart(new Module(File.ReadAllBytes(a[1]))); return 0; }
		var module = new Module(File.ReadAllBytes(a[1]));
		if (a[0] == "info")
		{
			string[] names = module.ImportNames;
			for (int i = 0; i < names.Length; i += 2) Console.WriteLine("import " + names[i] + "." + names[i + 1]);
			Console.WriteLine("exports " + string.Join(" ", module.ExportNames));
			return 0;
		}
		var w = Stopwatch.StartNew();
		var store = new Store(new Limits { Fuel = long.MaxValue / 2 });
		var imports = new Imports { MissingFunctionsTrap = true };
#if !WASM_NO_WASI
		new Wasi { Write = (stream, bytes) => Console.Write(Encoding.UTF8.GetString(bytes)) }.AddTo(imports, module);
#endif
		var instance = new Instance(module, imports, store);
		Console.WriteLine("starts in " + w.Elapsed.TotalMilliseconds.ToString("F1") + " ms");
		Function f = instance.Function(a[2]);
		var arguments = new long[a.Length - 3];
		for (int i = 0; i < arguments.Length; i++) arguments[i] = f.Signature[i] == 'd' ? Bits.Of(double.Parse(a[3 + i])) : f.Signature[i] == 'e' ? 0 : long.Parse(a[3 + i]);
		for (int round = 0; round < 4; round++)
		{
			w.Restart();
			try { long r = f.Call(arguments); Console.WriteLine(f.Signature + " " + (f.Signature.EndsWith("d") ? Bits.Double(r).ToString("R") : r.ToString()) + " in " + w.Elapsed.TotalMilliseconds.ToString("F1") + " ms, " + store.BytesUsed / 1024 + " KB"); }
			catch (WasmTrap e) { Console.WriteLine(e.Kind + ": " + e.Message + " " + e.InnerException); }
		}
		return 0;
	}
}
