using System.Diagnostics;
using System.Globalization;
using System.Text;
using WasmCore;

// to-csharp MODULE.wasm OUT.cs [-class NAME] [-when SYMBOLS] [-only LIST | -profile FILE [-share PERCENT]]     LIST: a file with numbers of functions, or 12,40-50
// to-csharp -many FOLDER OUT [SEED]                          for the tests: every module of a folder, and a class Attached that finds the right one. SEED: only about half of the functions
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
if (args.Length < 2)
{
    Console.Error.WriteLine(
        "to-csharp MODULE.wasm OUT.cs [-class NAME] [-when SYMBOLS] [-only LIST | -profile FILE [-share PERCENT]]\n  SYMBOLS: such as \"MY_FAST && UNITY_IOS\". The file is empty without them.\n  LIST: numbers of functions, such as 12,40-50, or a file with them.\n  FILE: what Instance.Profile() gave in a build with WASM_PROFILE. The functions in which most steps ran are written, until they make PERCENT of all, 99 without it.\n  What is not chosen is interpreted."
    );
    return 2;
}

if (args[0] == "-many")
    return Many(args[1], args[2], args.Length > 3 ? int.Parse(args[3]) : 0);

string name = "Compiled" + new string(Path.GetFileNameWithoutExtension(args[0]).Where(char.IsLetterOrDigit).ToArray());
HashSet<int>? only = null;
string? profile = null,
    when = null;
double share = 99;
for (int i = 2; i + 1 < args.Length; i += 2)
    if (args[i] == "-class")
        name = args[i + 1];
    else if (args[i] == "-when")
        when = args[i + 1];
    else if (args[i] == "-only")
        only = Numbers(args[i + 1]);
    else if (args[i] == "-profile")
        profile = args[i + 1];
    else if (args[i] == "-share")
        share = double.Parse(args[i + 1]);
    else
    {
        Console.Error.WriteLine("what is " + args[i] + "?");
        return 2;
    }
try
{
    if (profile != null)
    {
        byte[] file = File.ReadAllBytes(args[0]);
        if (File.ReadLines(profile).FirstOrDefault() != "module " + Reader.Sum(file, file.Length))
        {
            Console.Error.WriteLine(
                $"{profile} is not of this module: its functions have other numbers. Play the game with {args[0]} and WASM_PROFILE once more"
            );
            return 1;
        }
        var steps = File.ReadLines(profile)
            .Skip(1)
            .Select(l => l.Split(' '))
            .Select(p => (Function: int.Parse(p[0]), Steps: double.Parse(p[1])))
            .OrderByDescending(x => x.Steps)
            .ToList();
        double want = steps.Sum(x => x.Steps) * share / 100;
        only = [];
        foreach (var one in steps)
        {
            if (want <= 0)
                break;
            only.Add(one.Function);
            want -= one.Steps;
        }
    }
    var watch = Stopwatch.StartNew();
    var writer = new Writer(new Module(File.ReadAllBytes(args[0])), name, only);
    string text = writer.Write("WasmCore", when);
    File.WriteAllText(args[1], text);
    Console.WriteLine(
        $"{writer.Written} functions, {writer.Bytes} bytes of code: {text.Length} characters of C# in {watch.Elapsed.TotalSeconds:F1} s"
    );
    foreach (var why in writer.Left.GroupBy(x => x.Value))
        Console.WriteLine($"interpreted, {why.Key}: {why.Count()}");
    return 0;
}
catch (WasmTrap e)
{
    Console.Error.WriteLine($"{args[0]}: {e.Kind}, {e.Message}");
    return 1;
}

static HashSet<int> Numbers(string list)
{
    var r = new HashSet<int>();
    if (File.Exists(list))
        list = File.ReadAllText(list);
    foreach (string one in list.Split([',', ' ', '\n', '\r', '\t'], StringSplitOptions.RemoveEmptyEntries))
    {
        string[] p = one.Split('-');
        for (int i = int.Parse(p[0]); i <= int.Parse(p[^1]); i++)
            r.Add(i);
    }
    return r;
}

static int HashCode(int x, int y, int z)
{
    uint h = (uint)(x * 73856093 ^ y * 19349663 ^ z * 83492791);
    h ^= h >> 15;
    h *= 0x2C1B3C6D;
    h ^= h >> 13;
    return (int)h;
}

static int Many(string folder, string to, int seed)
{
    Directory.CreateDirectory(to);
    var seen = new HashSet<(int, ulong)>();
    var cases = new StringBuilder();
    int functions = 0,
        left = 0;
    foreach (
        string file in Directory.GetFiles(folder, "*.wasm", SearchOption.AllDirectories).Order(StringComparer.Ordinal)
    )
    {
        byte[] bytes = File.ReadAllBytes(file);
        if (!seen.Add((bytes.Length, Compiled.Sum(bytes))))
            continue;
        Module module;
        try
        {
            module = new Module(bytes);
        }
        catch (WasmTrap)
        {
            continue;
        }
        string name = "W" + seen.Count;
        var writer = new Writer(
            module,
            name,
            seed == 0
                ? null
                : Enumerable
                    .Range(0, module.Items[0].Length)
                    .Where(i => (uint)HashCode(seen.Count, i, seed) % 2 == 0)
                    .ToHashSet()
        );
        string text = writer.Write("WasmCore");
        functions += writer.Written;
        left += writer.Left.Count;
        if (writer.Written == 0)
            continue;
        File.WriteAllText(Path.Combine(to, name + ".cs"), "// " + Path.GetRelativePath(folder, file) + "\n" + text);
        cases.Append($"\t\t\t\tcase 0x{Compiled.Sum(bytes):X}: {name}.Attach(module); break;\n");
    }
    File.WriteAllText(
        Path.Combine(to, "Attached.cs"),
        "namespace WasmCore\n{\n\tstatic class Attached\n\t{\n\t\tpublic static void To(Module module)\n\t\t{\n\t\t\tswitch (Compiled.Sum(module.Bytes))\n\t\t\t{\n"
            + cases
            + "\t\t\t}\n\t\t}\n\t}\n}\n"
    );
    Console.WriteLine($"{functions} functions as C#, {left} interpreted");
    return 0;
}
