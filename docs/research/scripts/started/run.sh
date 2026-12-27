#!/usr/bin/env bash
# run.sh [net|il2cpp] [ROUNDS]: the tables of ../../2026-12-26-started-by-a-tool.md. net: on .NET 10. il2cpp: as code of Unity's il2cpp for x64, OPT is -O3 or -Os. Needs cargo with the target wasm32-unknown-unknown, node, and for il2cpp what bench/README.md says.
# fits FILE...: which modules Wizer takes.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; project="$(cd "$here/../../../.." && pwd)"; cache="${TESTS:-$HOME/.cache/csharp-wasm-core-tests}/started"; mkdir -p "$cache"; how="${1:-net}"; rounds="${2:-30}"
cargo() { command cargo "$1" -q --release --locked --manifest-path "$project/tools/started/Cargo.toml" --target-dir "$cache/rust" "${@:2}"; }
if [ "$how" = fits ]; then shift; cargo build --example fits; exec "$cache/rust/release/examples/fits" "$@"; fi
cargo build --target wasm32-unknown-unknown; started="$cache/rust/wasm32-unknown-unknown/release/started.wasm"; quickjs="$("$project/bench/modules.sh")/quickjs.wasm"; out="$(mktemp -d "$cache/$how.XXXX")"; mkdir "$out/states"
if [ "$how" = il2cpp ]; then
  . "$project/bench/common.sh"; "$bench/unity.sh"; mkdir "$out/dll"; library "$out/dll" "WASM_SIMD;WASM_EXCEPTIONS;WASM_TAIL_CALLS;WASM_WASI"
  printf '%s\n' "$here/Started.cs" "$project/docs/research/scripts/published-quickjs/QuickJs.cs" "$project/docs/research/scripts/published-quickjs/IScripts.cs" "$project/tools/scripts/csharp/Utf8.cs" > "$out/main.rsp"
  app="$(il2cpp started "$out/dll" "@$out/main.rsp" Experimental)"; app() { run "$app" "$@"; }
else
  dotnet build "$here" -c Release -v q -nologo -clp:NoSummary -o "$out/net" > "$out/log.txt" || { grep -m 8 error "$out/log.txt"; exit 1; }; app() { dotnet "$out/net/started.dll" "$@"; }
fi
app "$quickjs" "$started" "$out/states" 1 > /dev/null # writes the libraries
app "$quickjs" "$started" "$out/states" "$rounds"
for one in "$out"/states/*.js; do node "$here/make.mjs" "$started" "$quickjs" "$one" "${one%.js}-node.wasm"; done
echo; echo "with the files that Node made:"; app "$quickjs" "$started" "$out/states" "$rounds"
echo; node -e '
const { readFileSync } = require("fs"), z = require("zlib")
for (const f of process.argv.slice(1)) { const b = readFileSync(f); console.log(f.split("/").pop(), b.length, "bytes, gzip", z.gzipSync(b, { level: 9 }).length + ", Brotli", z.brotliCompressSync(b).length) }' "$started" "$quickjs" "$out"/states/*-node.wasm "$out"/states/*.js
