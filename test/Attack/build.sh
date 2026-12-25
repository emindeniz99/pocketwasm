#!/usr/bin/env bash
# build.sh: builds the program with all parts of the core for .NET, and prints its folder.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; cache="${TESTS:-$HOME/.cache/csharp-wasm-core-tests}"; mkdir -p "$cache"; out="$cache/bin/attack"
dotnet build "$here" -c Release -v q -nologo -clp:NoSummary "-p:Ticks=\"${TICKS:-WASM_SIMD;WASM_EXCEPTIONS;WASM_TAIL_CALLS;WASM_WASI;WASM_LOADER;WASM_SIGNATURES}\"" -o "$out" > "$cache/build-attack.txt" || { grep -m 10 error "$cache/build-attack.txt" | sort -u >&2; exit 1; }
echo "$out"
