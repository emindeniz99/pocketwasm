// What a saved start gives QuickJS with a library of a game: app quickjs.wasm FOLDER ROUNDS. The best of ROUNDS, in milliseconds. run.sh makes it.
using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using PocketWasm;
using PocketWasm.Samples;

static class Program
{
	static double Best(int rounds, Action f)
	{
		double best = double.MaxValue;
		for (int i = 0; i < rounds; i++)
		{
			if (i % 8 == 0) GC.Collect();
			long t = Stopwatch.GetTimestamp();
			f();
			best = Math.Min(best, (Stopwatch.GetTimestamp() - t) * 1000.0 / Stopwatch.Frequency);
		}
		return best;
	}

	// Classes with methods, and a list of objects, as rules of a game have them.
	static string Library(int classes)
	{
		var b = new StringBuilder("const all = [];\n");
		for (int i = 0; i < classes; i++)
			b.Append("class Item").Append(i).Append(" {\n\tconstructor(price, level) { this.price = price; this.level = level; this.tags = ['a', 'b', 'c" + i + "']; }\n\tget cost() { return Math.round(this.price * (1 + this.level / 10)); }\n"
				+ "\tcanBuy(player) { if (player.gold < this.cost) return `needs ${this.cost - player.gold} more`; return player.level >= this.level; }\n\tbuy(player) { const r = this.canBuy(player); if (r !== true) throw new Error(r); player.gold -= this.cost; player.items.push(this); }\n}\n")
				.Append("for (let i = 0; i < 10; i++) all.push(new Item").Append(i).Append("(i * 10, i));\n");
		return b.ToString();
	}

	static int Main(string[] a)
	{
		CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
		byte[] file = File.ReadAllBytes(a[0]);
		int rounds = int.Parse(a[2]);
		Console.WriteLine("module read and checked " + Best(rounds, () => new Module(file)).ToString("0.0") + " ms, not checked " + Best(rounds, () => new Module(file, false)).ToString("0.0") + " ms");
		var module = new Module(file);
		Console.WriteLine("| library | start | first start, which saves | saved start | file | a script after a start | after a saved one |\n|---|---:|---:|---:|---:|---:|---:|");
		foreach (int classes in new[] { 0, 10, 100, 400 })
		{
			string library = Library(classes), path = Path.Combine(a[1], "quickjs" + classes);
			QuickJs scripts = null;
			Func<Imports> imports = () => { scripts = new QuickJs(); scripts.Give("log", x => null); Imports i = scripts.AddTo(new Imports { MissingFunctionsTrap = true }); new Wasi().AddTo(i, module); return i; };
			Action<Instance> first = x => { x.Call("_initialize"); scripts.First(x); scripts.Run(library); };
			Func<Store> store = () => new Store();
			Action script = () => { if ((double)scripts.Run("all.reduce((s, x) => s + x.cost, 0)") < 0) throw new Exception(); };
			Action plain = () => { Imports i = imports(); var x = new Instance(module, i, store()); first(x); };
			double normal = Best(rounds, plain), normalScript = double.MaxValue, savedScript = double.MaxValue;
			for (int i = 0; i < rounds; i++) { plain(); normalScript = Math.Min(normalScript, Best(1, script)); }
			int version = 0;
			double saving = Best(rounds, () => { var s = new SavedStart(path, ++version); s.Start(module, imports(), store, first); if (s.WasSaved || s.NotSaved != null) throw new Exception("not a first start"); });
			var saved = new SavedStart(path, version);
			Instance on = null;
			Action again = () => { on = saved.Start(module, imports(), store, first); if (!saved.WasSaved) throw new Exception("not a saved start"); };
			double next = Best(rounds, again);
			for (int i = 0; i < rounds; i++) { again(); scripts.Use(on); savedScript = Math.Min(savedScript, Best(1, script)); }
			Console.WriteLine("| " + (library.Length / 1000.0).ToString("0") + " KB | " + normal.ToString("0.0") + " | " + saving.ToString("0.0") + " | " + next.ToString("0.0") + " | " + (new FileInfo(Directory.GetFiles(a[1], "quickjs" + classes + ".*")[0]).Length / 1000) + " KB | " + normalScript.ToString("0.0") + " | " + savedScript.ToString("0.0") + " |");
		}
		return 0;
	}
}
