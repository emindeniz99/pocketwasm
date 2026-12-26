// One program for WASI, answered by the core and by the plugin: app hello.wasm wasi.wasm [ROUNDS]. Without ROUNDS it shows what the program prints, both ways, and ends with 1 when they differ. With ROUNDS it measures.
using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using WasmCore;
using WasmCore.Samples;

static class Program
{
	static string Run(Module program, Func<Action<int, byte[]>, Imports> wasi)
	{
		var said = new StringBuilder();
		var decoder = Encoding.UTF8.GetDecoder(); // a letter can stand in two pieces
		Imports imports = wasi((stream, bytes) => { var text = new char[bytes.Length + 1]; said.Append(text, 0, decoder.GetChars(bytes, 0, bytes.Length, text, 0)); });
		int code = Wasi.Run(new Instance(program, imports));
		return said + "ended with " + code;
	}

	static int Main(string[] a)
	{
		CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
		var program = new Module(File.ReadAllBytes(a[0]));
		var file = new Module(File.ReadAllBytes(a[1]));
		string[] arguments = { "hello", "world" }, environment = { "LANG=en" };
		Func<long> now = () => 1700000000123456789;
		Func<string> core = () => Run(program, write => new Wasi { Arguments = arguments, Environment = environment, Now = now, Write = write }.AddTo(new Imports(), program));
		Func<string> plugin = () => Run(program, write => new WasiPlugin(file) { Arguments = arguments, Environment = environment, Now = now, Write = write }.AddTo(new Imports(), program));
		if (a.Length > 2)
		{
			foreach (var (name, run) in new[] { ("the core", core), ("the plugin", plugin) })
			{
				double best = double.MaxValue;
				for (int i = 0; i < int.Parse(a[2]); i++) { long t = Stopwatch.GetTimestamp(); run(); best = Math.Min(best, (Stopwatch.GetTimestamp() - t) * 1000000.0 / Stopwatch.Frequency); }
				Console.WriteLine("the program with WASI of " + name + ": " + best.ToString("0") + " µs");
			}
			return 0;
		}
		string one = core(), other = plugin();
		Console.WriteLine(one);
		if (one == other) return 0;
		Console.WriteLine("\nThe plugin does it another way:\n" + other);
		return 1;
	}
}
