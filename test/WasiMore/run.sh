#!/usr/bin/env bash
# run.sh: wasi:config, wasi:keyvalue and wasi:logging with the files of plugins/components/host, and two programs in Rust. FILL=1: only makes the files, and prints the arguments of the program.
# Needs what plugins/components/build.sh needs, and cargo with the target wasm32-wasip2: without it all of this is NOT TRIED.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; cache="${TESTS:-$HOME/.cache/pocketwasm-tests}"; out="$(mktemp -d "$cache/more.XXXX")"
# The drafts, each by its commit.
draft() { # NAME COMMIT
  local wit="$cache/wasi-$1-$2" new
  [ -d "$wit" ] || { new="$(mktemp -d "$cache/wit.XXXX")"; git init -q "$new"; git -C "$new" fetch -q --depth 1 "https://github.com/WebAssembly/wasi-$1.git" "$2"; git -C "$new" checkout -q FETCH_HEAD; python3 -I -c 'import os, sys; os.rename(*sys.argv[1:])' "$new" "$wit" 2> /dev/null || [ -d "$wit" ]; }
  mkdir -p "$out/rust/wit/$1"; cp "$wit"/wit/*.wit "$out/rust/wit/$1/"
}
cp -r "$here/rust" "$out/"
draft config f5bf419bf12ef6e4f942438d36d59136a10c781b; draft keyvalue aa972c86e4294b97908b8d24d5950cc525ace7a6; draft logging d31c41d0d9eed81aabe02333d0025d42acf3fb75
"$here/../../plugins/components/build.sh" wasi2 "$out/wasi2.wasm"
(cd "$out/rust"; CARGO_TARGET_DIR="$cache/more-rust" cargo build -q --release --locked --target wasm32-wasip2) 2> "$out/rust.txt" || { tail -5 "$out/rust.txt" | cut -c1-300 >&2; echo "NOT TRIED: config, values and log, because Rust did not build the programs"; exit 0; }
cp "$cache/more-rust/wasm32-wasip2/release/"{keeps,limits}.wasm "$out/"; mkdir "$out/lies"; python3 "$here/lies.py" "$out/lies"; wasm-tools parse "$here/hoards.wat" -o "$out/hoards.wasm"
arguments=("$out/wasi2.wasm" "$out/keeps.wasm" "$here/keeps.txt" "$out/limits.wasm" "$here/limits.txt" "$out/hoards.wasm" "$out/lies")
[ -z "${FILL:-}" ] || { echo "${arguments[*]}"; exit 0; }
dotnet build "$here" -c Release -v q -nologo -clp:NoSummary -o "$out/program" > "$out/build.txt" || { grep -m 10 error "$out/build.txt" | sort -u; exit 1; }
dotnet "$out/program/wasimore.dll" "${arguments[@]}"
