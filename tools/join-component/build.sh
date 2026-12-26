#!/usr/bin/env bash
# build.sh OUT_FOLDER: makes the tool as WebAssembly, so that it runs with Node on any computer: join-component.wasm (3.3 MB, 1 with gzip) and join.mjs. Needs cargo with the target wasm32-wasip1.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; out="$1"; cache="${TESTS:-$HOME/.cache/csharp-wasm-core-tests}/join"; mkdir -p "$out" "$cache"
cargo build -q --release --locked --target wasm32-wasip1 --target-dir "$cache/tool" --manifest-path "$here/Cargo.toml"
cp "$cache/tool/wasm32-wasip1/release/join-component.wasm" "$here/join.mjs" "$out/"
