#!/usr/bin/env bash
# translation.sh: how long QuickJS waits for the translation of its functions, as IL2CPP code for x64 (ARCH=arm64 runs in qemu, whose times say nothing). It adds counters to a copy of the core. ../docs/research says what came out.
set -euo pipefail
. "$(dirname "$0")/common.sh"; "$bench/unity.sh"; modules="$("$bench/modules.sh")"
copy="$(mktemp -d "$BENCH/build/translation.XXXX")"; cp -r "$bench/../src" "$copy/"
cat > "$copy/src/WasmCore/Counters.cs" <<'C'
namespace WasmCore
{
	public static class Counters { public static long Ticks, Functions, Instructions; }
	public sealed partial class Instance
	{
		public int TranslateAll()
		{
			int n = 0;
			for (int i = Module.Imported[0]; i < Items[0].Length; i++) { var f = (Function)Items[0][i]; if (f.Code == null) { Store.Fuel = 1L << 60; Store.Translate(f); n++; } }
			return n;
		}
	}
	public sealed partial class Store { internal void Translate(Function f) { Compile(f); } }
}
C
sed -i 's/^\t\t\tc\.Compile(f);$/\t\t\tlong from = System.Diagnostics.Stopwatch.GetTimestamp(); c.Compile(f); Counters.Ticks += System.Diagnostics.Stopwatch.GetTimestamp() - from; Counters.Functions++; Counters.Instructions += f.Code.Length;/' "$copy/src/WasmCore/Interpreter.cs"
grep -q "Counters.Ticks" "$copy/src/WasmCore/Interpreter.cs"
dll="$(mktemp -d "$BENCH/build/dll.XXXX")"; (project="$copy"; library "$dll" ""); echo "$bench/programs/Translation.cs" > "$dll/main.rsp"
export OPT="${OPT:--O3}"; run "$(il2cpp translation "$dll" "@$dll/main.rsp" Minimal)" "$modules/quickjs-alone.wasm" "$bench/programs/games.js"
