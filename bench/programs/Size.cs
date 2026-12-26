// What a game does with the core, for size.sh: a module from bytes, a function of C# for it, a call, its memory. The same with Empty.cs in the place of the core.
// It uses WASI, pausing, joining, the loader and components when they are there, and with SNAPSHOT or SAVED_START saved states, because the linker throws away what nobody uses.
using System;
using System.IO;
using WasmCore;

static class Program
{
	static void Main(string[] a)
	{
		if (a.Length == 0) return;
		var imports = new Imports().Add("game", "say", "ii:i", c => { Console.WriteLine(c.Text(0)); return 1; });
		byte[] file = File.ReadAllBytes(a[0]);
#if WASM_LOWERED
		Lowered.AddTo(imports);
#endif
#if !WASM_NO_LOADER
#if WASM_SIGNATURES
		FileCheck check = Signature.Of(file);
#else
		FileCheck check = (name, version, bytes) => bytes.Length > version;
#endif
		Module module = new Loader(a[0], check).Keep("plugin", 3, file) ?? new Loader(a[0], check).Find("plugin", 3);
#else
		var module = new Module(file);
#endif
#if !WASM_NO_WASI
		new Wasi { Arguments = a, Write = (stream, bytes) => Console.WriteLine(bytes.Length) }.AddTo(imports, module);
#endif
#if !WASM_NO_JOIN
		new Joiner().AddTo(imports);
#endif
#if !WASM_NO_SERVICES
		var services = new Services { Arguments = a, Folder = a[0], Write = (stream, bytes) => Console.WriteLine(bytes.Length) };
		services.AddTo(imports).MissingFunctionsTrap = true;
#endif
#if SAVED_START
		Instance instance = new SavedStart(a[0], 3).Start(module, imports, () => new Store(new Limits { Fuel = 1000000 }), x => x.Call("start"));
#elif SNAPSHOT
		var instance = Instance.Continue(new Instance(module, imports).Save(), module, imports, new Store(new Limits { Fuel = 1000000 }));
#else
		var instance = new Instance(module, imports, new Store(new Limits { Fuel = 1000000 }));
#endif
#if !WASM_NO_PAUSE
		Execution call = instance.Begin("run", 41);
		while (!call.RunFor(2)) Console.WriteLine(call.IsWaiting);
		Console.WriteLine(call.Result);
#endif
#if !WASM_NO_PAUSE && !WASM_NO_STACKS
		var stacks = new Stacks();
		instance = new Instance(module, stacks.AddTo(imports), new Store(new Limits { Fuel = 1000000 }));
		Execution scheduler = instance.Begin("run", 42);
		while (!stacks.Run(scheduler, 1000)) Console.WriteLine(scheduler.IsWaiting);
		stacks.Stop();
#endif
#if WASM_COMPONENTS
		ComponentImports functions = new ComponentImports().Add("game:host/log", "say", c => { Console.WriteLine((string)c[0]); return null; });
#if !WASM_NO_SERVICES
		ComponentInstance component = ComponentInstance.Start(services, new ComponentFile(file), new[] { new ComponentFile(file) }, functions);
#else
		var component = new ComponentInstance(new ComponentFile(file), functions);
#endif
		ComponentCall later = component.Begin("run", 41u, "text");
		while (!later.RunFor(2)) Console.WriteLine(later.IsWaiting);
		Console.WriteLine(later.Result);
#endif
		try { Console.WriteLine(instance.Call("run", 41) + " " + instance.Memory.Pages); }
#if !WASM_NO_TRACES
		catch (WasmTrap e) { Console.WriteLine(e.Report()); }
#else
		catch (WasmTrap e) { Console.WriteLine(e.Kind + " " + e.Message); }
#endif
	}
}
