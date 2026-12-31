// A game that runs a module, and with a define also one file of plugins/languages or plugins/extism: what does that file add? For glue.sh.
using System;
using System.IO;
using PocketWasm;
#if EXTISM
using PocketWasm.Extism;
#elif DART || TEAVM || ASSEMBLYSCRIPT || EMSCRIPTEN || MOONBIT || SIDES
using PocketWasm.Languages;
#elif HTTP || CONFIG || VALUES || LOGGING
using PocketWasm.Components;
#endif

static class Program
{
	static int Main(string[] a)
	{
#if WASM_COMPONENTS
		var services = new Services { Files = new Module(File.ReadAllBytes(a[1])), Write = (stream, bytes) => Console.WriteLine(bytes.Length) };
		var imports = new ComponentImports();
		ComponentFile file = new ComponentFile(File.ReadAllBytes(a[0])),
			plugin = new ComponentFile(File.ReadAllBytes(a[1]));
#if HTTP
		var http = new WasiHttp(new HttpRules { Hosts = a }, (q, answer) => answer(new WasiResponse { Status = q.Url.Length }));
		ComponentInstance one = http.Start(services, file, new[] { plugin }, imports);
		http.Update();
#else
#if CONFIG
		WasiConfig.AddTo(imports, new System.Collections.Generic.Dictionary<string, string> { ["a"] = a[0] });
#elif VALUES
		var values = new WasiValues();
		values.Load(a[2]);
		WasiKeyValue.AddTo(imports, new System.Collections.Generic.Dictionary<string, WasiValues> { [""] = values });
		Console.WriteLine(values.Save());
#elif LOGGING
		new WasiLogging((level, context, line) => Console.WriteLine(line)).AddTo(imports);
#endif
		ComponentInstance one = ComponentInstance.Start(services, file, new[] { plugin }, imports);
#endif
		return one.RunProgram();
#else
		var module = new Module(File.ReadAllBytes(a[0]));
		var imports = new Imports();
		var store = new Store();
		new Wasi { Write = (stream, bytes) => Console.WriteLine(bytes.Length) }.AddTo(imports, module);
#if DART
		var dart = new Dart { Print = Console.WriteLine };
		store = dart.Store;
		var program = new Instance(module, dart.AddTo(imports, module), store);
		dart.Run(program);
#elif TEAVM
		var java = new TeaVm(store) { Print = (line, error) => Console.WriteLine(line) };
		java.Run(new Instance(module, java.AddTo(imports, module, File.ReadAllBytes(a[0])), store));
#elif ASSEMBLYSCRIPT
		new Instance(module, AssemblyScript.AddTo(imports, (line, error) => Console.WriteLine(line)), store).Call(
			"main"
		);
#elif EMSCRIPTEN
		Wasi.Run(new Instance(module, new Emscripten().AddTo(imports, module), store));
#elif MOONBIT
		Wasi.Run(new Instance(module, MoonBit.AddTo(imports, Console.WriteLine), store));
#elif SIDES
		Instance library = new SideModules(new Instance(module, imports, store)).Load(File.ReadAllBytes(a[1]));
		Console.WriteLine(library.Call("rule", 1));
#elif EXTISM
		var plugin = new ExtismPlugin(module, module) { Log = (level, line) => Console.WriteLine(line) };
		plugin.Add("player", "l:l", c => c.Long(0));
		Console.WriteLine(plugin.Call("greet", "Ada"));
#else
		Wasi.Run(new Instance(module, imports, store));
#endif
		return 0;
#endif
	}
}
