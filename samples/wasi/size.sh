#!/usr/bin/env bash
# size.sh: what a game for ARM64 with Android's -Os and stripping High downloads for WASI: with the part of the core, and with the plugin. Zipped, as ../../bench/size.sh measures. Needs what ../../bench/README.md says.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; . "$here/../../bench/common.sh"; "$bench/unity.sh"; "$bench/arm64.sh"; export ARCH=arm64 OPT=-Os
work="$(mktemp -d "$BENCH/build/wasi.XXXX")"; "$here/build.sh" "$work/wasi.wasm"
cat > "$work/Main.cs" <<'C'
using System;
using System.IO;
using WasmCore;
static class Program
{
	static void Main(string[] a)
	{
		if (a.Length == 0) return;
		var program = new Module(File.ReadAllBytes(a[0]));
		var imports = new Imports().Add("game", "say", "ii:i", c => { Console.WriteLine(c.Text(0)); return 1; });
#if WASM_WASI
		new Wasi { Arguments = a, Write = (stream, bytes) => Console.WriteLine(bytes.Length) }.AddTo(imports, program);
#elif PLUGIN
		new WasmCore.Samples.WasiPlugin(new Module(File.ReadAllBytes(a[1]))) { Arguments = a, Write = (stream, bytes) => Console.WriteLine(bytes.Length) }.AddTo(imports, program);
#endif
		try { Console.WriteLine(new Instance(program, imports, new Store(new Limits { Fuel = 1000000 })).Call("run", 41)); }
		catch (WasmTrap e) { Console.WriteLine(e.Kind + " " + e.Message); }
	}
}
C
bytes() { # a symbol: the program and its metadata, zipped
  mkdir "$work/$1"; library "$work/$1" "$1"
  { echo "-define:$1"; echo "$work/Main.cs"; [ "$1" != PLUGIN ] || echo "$here/WasiPlugin.cs"; } > "$work/$1.rsp"
  size_of "$(il2cpp "wasi-$1" "$work/$1" "@$work/$1.rsp" Experimental)" | awk '{ print $3 + $4 }'
}
none=$(bytes NONE)
echo "the part of the core: $(($(bytes WASM_WASI) - none))"
echo "the C# for the plugin: $(($(bytes PLUGIN) - none))"
echo "wasi.wasm: $(wc -c < "$work/wasi.wasm"), zipped $(gzip -9c "$work/wasi.wasm" | wc -c)"
