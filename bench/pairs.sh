#!/usr/bin/env bash
# pairs.sh [ONLY]: which two instructions of the register code run one after the other, over the programs of programs/Loads.cs, in percent of all: what is worth an instruction of its own. "goes on": the second one reads what the first one wrote.
# It counts on .NET with a changed copy of the core, so it needs no quiet machine and says nothing about time.
set -euo pipefail
. "$(dirname "$0")/common.sh"; modules="$(JZ=1 "$bench/modules.sh")"
copy="$(mktemp -d "$BENCH/build/pairs.XXXX")"; cp -r "$bench/../src" "$copy/"; mkdir "$copy/app"; cp "$bench/programs/Loads.cs" "$bench/programs/Ours.cs" "$copy/app/"
cat > "$copy/src/PocketWasm/Pairs.cs" <<'C'
namespace PocketWasm
{
	public static class Pairs
	{
		public static readonly long[] Count = new long[0x800 * 0x800 * 2];
		static int was = 0x7FF, wrote = -1;
		// The rare ones have their number in the bits behind Op.Rare.
		internal static void Add(long i)
		{
			int op = (byte)i == Op.Rare ? (int)(i >> 8) & 0x7FF : (byte)i;
			Count[(was * 0x800 + op) * 2 + (wrote >= 0 && (Cell.A(i) == wrote || Cell.B(i) == wrote) ? 1 : 0)]++;
			was = op; wrote = Cell.D(i);
		}
	}
}
C
python3 "$project/tools/find_code.py" "$copy/src/PocketWasm/Interpreter.cs" "long i = Cell.At(c, pc++);" "long i = Cell.At(c, pc++); Pairs.Add(i);"
PYTHONPATH="$project/tools" python3 - "$copy/app/Loads.cs" <<'P'
import sys
from find_code import replace
loads = sys.argv[1]
s = open(loads).read()
s = replace(s, "int rounds, Func<double> f) {", "int rounds, Func<double> f) {\n\t\trounds = 1;")
s = replace(s, "static int Main(string[] a)", """static int Main(string[] a)
	{
		int code = Loads(a);
		var all = PocketWasm.Pairs.Count; double sum = 0; foreach (long n in all) sum += n;
		var names = new Dictionary<int, string>();
		foreach (var f in typeof(PocketWasm.Instance).Assembly.GetType("PocketWasm.Op").GetFields(System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)) if (f.GetRawConstantValue() is int v) names[v] = f.Name; // those of the register code come last
		Func<int, string> name = op => { for (int k = op; k > op - 12 && k >= 0; k--) if (names.TryGetValue(k, out string x)) return k == op ? x : x + "+" + (op - k); return "0x" + op.ToString("X"); };
		var one = new double[0x800]; for (int i = 0; i < all.Length; i++) one[i / 2 % 0x800] += all[i];
		var order = new int[0x800]; for (int i = 0; i < order.Length; i++) order[i] = i; Array.Sort(order, (x, y) => one[y].CompareTo(one[x]));
		Console.Error.WriteLine("| one | % |\\n|---|---:|"); for (int i = 0; i < 40; i++) Console.Error.WriteLine("| " + name(order[i]) + " | " + (one[order[i]] / sum * 100).ToString("F1") + " |");
		var places = new List<int>(); for (int i = 0; i < all.Length; i += 2) if (all[i] + all[i + 1] > sum / 400) places.Add(i);
		places.Sort((x, y) => (all[y] + all[y + 1]).CompareTo(all[x] + all[x + 1]));
		Console.Error.WriteLine("\\n| first | second | % | goes on |\\n|---|---|---:|---:|"); foreach (int i in places) Console.Error.WriteLine("| " + name(i / 2 / 0x800) + " | " + name(i / 2 % 0x800) + " | " + ((all[i] + all[i + 1]) / sum * 100).ToString("F1") + " | " + (all[i + 1] / sum * 100).ToString("F1") + " |");
		return code;
	}

	static int Loads(string[] a)""")
open(loads, "w").write(s)
P
cat > "$copy/app/app.csproj" <<'X'
<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><InvariantGlobalization>true</InvariantGlobalization></PropertyGroup><ItemGroup><ProjectReference Include="../src/PocketWasm/PocketWasm.csproj" /></ItemGroup></Project>
X
dotnet build "$copy/app" -c Release -v q -nologo -clp:NoSummary -o "$copy/out" > "$copy/log" || { grep -m 5 error "$copy/log"; exit 1; }
dotnet "$copy/out/app.dll" "$modules/plain.wasm" "$modules/quickjs-alone.wasm" "$bench/programs/games.js" ${1:+"$1"} 2>&1 > /dev/null # only what it says on the second stream
