using System.Diagnostics;
using System.Globalization;
using System.Text;
using WasmCore;

// to-csharp MODULE.wasm OUT.cs [-class NAME] [-only LIST]     LIST: a file with numbers of functions, or 12,40-50
// to-csharp -many FOLDER OUT                                  for the tests: every module of a folder, and a class Attached that finds the right one
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
if (args.Length < 2) { Console.Error.WriteLine("to-csharp MODULE.wasm OUT.cs [-class NAME] [-only LIST]\n  LIST: numbers of functions, such as 12,40-50, or a file with them. What is not on it is interpreted."); return 2; }

if (args[0] == "-many") return Many(args[1], args[2]);

string name = "Compiled" + new string(Path.GetFileNameWithoutExtension(args[0]).Where(char.IsLetterOrDigit).ToArray());
HashSet<int>? only = null;
for (int i = 2; i + 1 < args.Length; i += 2)
	if (args[i] == "-class") name = args[i + 1];
	else if (args[i] == "-only") only = Numbers(args[i + 1]);
	else { Console.Error.WriteLine("what is " + args[i] + "?"); return 2; }
try
{
	var watch = Stopwatch.StartNew();
	var writer = new Writer(new Module(File.ReadAllBytes(args[0])), name, only);
	string text = writer.Write("WasmCore");
	File.WriteAllText(args[1], text);
	Console.WriteLine($"{writer.Written} functions, {writer.Bytes} bytes of code: {text.Length} characters of C# in {watch.Elapsed.TotalSeconds:F1} s");
	foreach (var why in writer.Left.GroupBy(x => x.Value)) Console.WriteLine($"interpreted, {why.Key}: {why.Count()}");
	return 0;
}
catch (WasmTrap e) { Console.Error.WriteLine($"{args[0]}: {e.Kind}, {e.Message}"); return 1; }

static HashSet<int> Numbers(string list)
{
	var r = new HashSet<int>();
	if (File.Exists(list)) list = File.ReadAllText(list);
	foreach (string one in list.Split([',', ' ', '\n', '\r', '\t'], StringSplitOptions.RemoveEmptyEntries))
	{
		string[] p = one.Split('-');
		for (int i = int.Parse(p[0]); i <= int.Parse(p[^1]); i++) r.Add(i);
	}
	return r;
}

static int Many(string folder, string to)
{
	Directory.CreateDirectory(to);
	var seen = new HashSet<(int, ulong)>();
	var cases = new StringBuilder();
	int functions = 0, left = 0;
	foreach (string file in Directory.GetFiles(folder, "*.wasm", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
	{
		byte[] bytes = File.ReadAllBytes(file);
		if (!seen.Add((bytes.Length, Compiled.Sum(bytes)))) continue;
		Module module;
		try { module = new Module(bytes); } catch (WasmTrap) { continue; }
		string name = "W" + seen.Count;
		var writer = new Writer(module, name, null);
		string text = writer.Write("WasmCore");
		functions += writer.Written; left += writer.Left.Count;
		if (writer.Written == 0) continue;
		File.WriteAllText(Path.Combine(to, name + ".cs"), "// " + Path.GetRelativePath(folder, file) + "\n" + text);
		cases.Append($"\t\t\t\tcase 0x{Compiled.Sum(bytes):X}: {name}.Attach(module); break;\n");
	}
	File.WriteAllText(Path.Combine(to, "Attached.cs"), "namespace WasmCore\n{\n\tstatic class Attached\n\t{\n\t\tpublic static void To(Module module)\n\t\t{\n\t\t\tswitch (Compiled.Sum(module.Bytes))\n\t\t\t{\n" + cases + "\t\t\t}\n\t\t}\n\t}\n}\n");
	Console.WriteLine($"{functions} functions as C#, {left} interpreted");
	return 0;
}
