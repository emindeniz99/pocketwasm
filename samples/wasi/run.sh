#!/usr/bin/env bash
# run.sh: a program in Rust that prints, reads and asks the clock, with the WASI of the core and with the plugin wasi.c. Needs the SDK of .NET 10, clang with wasm-ld, and rustc with the target wasm32-wasip1.
# IL2CPP=1: as a program that Unity's il2cpp makes, with the times of both; it needs what ../../bench/README.md says.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; project="$here/../.."; mkdir -p "$HOME/.cache/csharp-wasm-core-tests"; out="$(mktemp -d "$HOME/.cache/csharp-wasm-core-tests/wasi.XXXX")"
"$here/build.sh" "$out/wasi.wasm"
rustc -O --target wasm32-wasip1 -o "$out/hello.wasm" "$project/test/Use/programs/hello.rs"
if [ -n "${IL2CPP:-}" ]; then
  . "$project/bench/common.sh"; "$bench/unity.sh"; mkdir "$out/dll"; library "$out/dll" WASM_WASI
  printf '%s\n' "$here/Program.cs" "$here/WasiPlugin.cs" > "$out/main.rsp"
  run "$(il2cpp wasi "$out/dll" "@$out/main.rsp" Experimental)" "$out/hello.wasm" "$out/wasi.wasm" 2000
  exit
fi
dotnet build "$here" -c Release -v q -nologo -clp:NoSummary '-p:Ticks="WASM_WASI"' -o "$out/program" > "$out/build.txt" || { grep -m 10 error "$out/build.txt" | sort -u; exit 1; }
dotnet "$out/program/wasi.dll" "$out/hello.wasm" "$out/wasi.wasm"
