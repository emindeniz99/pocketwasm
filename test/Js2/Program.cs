// Runs modules of js2: js2 call FILE.wasm NAME [NUMBERS...], js2 info FILE.wasm, or js2 compare FOLDER: what compile.mts wrote, against V8. Ends with 1 when something differs.
using System;
using System.Diagnostics;
using System.IO;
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

	static int Main(string[] a)
	{
		if (a[0] == "compare") return Compare(a[1]);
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
		var instance = new Instance(module, new Imports { MissingFunctionsTrap = true }, store);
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
