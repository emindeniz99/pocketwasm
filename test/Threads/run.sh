#!/usr/bin/env bash
# run.sh: a program of Rust that is made for threads (wasm32-wasip1-threads), on the core with WASM_ATOMICS. Needs rustc, and brings that target of it.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; cache="${TESTS:-$HOME/.cache/csharp-wasm-core-tests}"; mkdir -p "$cache"; out="$(mktemp -d "$cache/threads.XXXX")"
rustup target add wasm32-wasip1-threads 2> /dev/null
rustc --target wasm32-wasip1-threads -O "$here/program.rs" -o "$out/program.wasm"
dotnet build "$here" -c Release -v q -nologo -clp:NoSummary "-p:Ticks=\"${TICKS:-WASM_ATOMICS}\"" -o "$out" > "$out/build.txt" || { grep -m 10 error "$out/build.txt" | sort -u; exit 1; }
dotnet "$out/threads.dll" "$out/program.wasm"
