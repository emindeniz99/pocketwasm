// A game that runs a module, and with a define also one file of plugins/languages or plugins/extism: what does that file add? For glue.sh.
using System;
using System.IO;
using WasmCore;
#if EXTISM
using WasmCore.Extism;
#elif DART || TEAVM || ASSEMBLYSCRIPT || EMSCRIPTEN || MOONBIT || SIDES
using WasmCore.Languages;
#endif

static class Program
{
	static int Main(string[] a)
	{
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
	}
}
