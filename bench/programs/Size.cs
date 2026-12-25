// What a game does with the core, for size.sh: a module from bytes, a function of C# for it, a call, its memory. The same with Empty.cs in the place of the core.
using System;
using System.IO;
using WasmCore;

static class Program
{
	static void Main(string[] a)
	{
		if (a.Length == 0) return;
		var imports = new Imports().Add("game", "say", "ii:i", c => { Console.WriteLine(c.Text(0)); return 1; });
		var instance = new Instance(new Module(File.ReadAllBytes(a[0])), imports, new Store(new Limits { Fuel = 1000000 }));
		try { Console.WriteLine(instance.Call("run", 41) + " " + instance.Memory.Pages); }
		catch (WasmTrap e) { Console.WriteLine(e.Kind + " " + e.Message); }
	}
}
