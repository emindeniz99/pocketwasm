#!/usr/bin/env bash
# build.sh OUT_FOLDER: makes the tool, which then needs only Node 18: lower.wasm and lower.mjs. Needs cargo with the target wasm32-unknown-unknown. With wasm-opt (its place in WASM_OPT, or in the PATH) the file is some 15 % smaller.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; mkdir -p "$1"; out="$(cd "$1" && pwd)"; cache="${TESTS:-$HOME/.cache/csharp-wasm-core-tests}/lower"; mkdir -p "$cache"
# A folder for each clone, for two of them can build at the same time.
tool="$cache/tool-$(cksum <<< "$here" | cut -d" " -f1)"
cargo build -q --release --locked --lib --target wasm32-unknown-unknown --target-dir "$tool" --manifest-path "$here/Cargo.toml"
made="$tool/wasm32-unknown-unknown/release/lower.wasm"; opt="${WASM_OPT:-$(command -v wasm-opt || true)}"
if [ -n "$opt" ]; then "$opt" -Oz --converge --enable-bulk-memory --enable-nontrapping-float-to-int --enable-sign-ext --enable-mutable-globals --enable-multivalue --enable-reference-types "$made" -o "$out/lower.wasm"
else cp "$made" "$out/lower.wasm"; fi
cp "$here/lower.mjs" "$out/"
