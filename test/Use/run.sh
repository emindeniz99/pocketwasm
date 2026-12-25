#!/usr/bin/env bash
# run.sh: snapshots, WASI, the loader, a plugin in Rust, QuickJS, Lua. Needs rustc with the targets wasm32-wasip1 and wasm32-unknown-unknown, node, and what bench/modules.sh downloads.
# FILL=1: only fills the folder that the program reads, and prints it.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; cache="${TESTS:-$HOME/.cache/csharp-wasm-core-tests}"; mkdir -p "$cache"
out="$(mktemp -d "$cache/use.XXXX")"
modules="$("$here/../../bench/modules.sh")"
# Wycheproof, by commit.
vectors="$cache/ed25519-cb2308fa.json"
[ -f "$vectors" ] || curl -sSfo "$vectors" https://raw.githubusercontent.com/C2SP/wycheproof/cb2308fa39a7451e03405ef4796d62dc9924d82d/testvectors_v1/ed25519_test.json
rustc -O --target wasm32-wasip1 -o "$out/hello.wasm" "$here/programs/hello.rs"
rustc -O --target wasm32-unknown-unknown --crate-type cdylib -o "$out/plugin.wasm" "$here/programs/plugin.rs"
"$here/../../samples/wasi/build.sh" "$out/wasi.wasm"
cp "$modules/quickjs.wasm" "$modules/lua.wasm" "$out/"
node "$here/make.mjs" "$vectors" "$out/plugin.wasm" "$out"
[ -z "${FILL:-}" ] || { echo "$out"; exit 0; }
dotnet build "$here" -c Release -v q -nologo -clp:NoSummary '-p:Ticks="WASM_SIMD;WASM_EXCEPTIONS;WASM_TAIL_CALLS;WASM_WASI;WASM_LOADER;WASM_SIGNATURES"' -o "$out/program" > "$out/build.txt" || { grep -m 10 error "$out/build.txt" | sort -u; exit 1; }
dotnet "$out/program/use.dll" "$out"
