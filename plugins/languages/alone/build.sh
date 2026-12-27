#!/usr/bin/env bash
# build.sh OUT_FOLDER: makes the tool alone.mjs with what it needs beside it. Needs cargo with the target wasm32-unknown-unknown, wasm-tools, and clang with lld.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; mkdir -p "$1"; out="$(cd "$1" && pwd)"; cache="${TESTS:-$HOME/.cache/csharp-wasm-core-tests}/alone"; mkdir -p "$cache"
tool="$cache/tool-$(cksum <<< "$here" | cut -d" " -f1)" # A folder for each clone, for two of them can build at the same time.
cargo build -q --release --locked --target wasm32-unknown-unknown --target-dir "$tool" --manifest-path "$here/Cargo.toml"
wasm-tools print --name-unnamed "$tool/wasm32-unknown-unknown/release/alone.wasm" > "$out/numbers.wat"; "$here/../../wasi/build.sh" "$cache/wasi.wasm"; wasm-tools print --name-unnamed "$cache/wasi.wasm" > "$out/wasi.wat"; cp "$here/host.wat" "$here/alone.mjs" "$out/"
