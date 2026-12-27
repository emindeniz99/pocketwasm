#!/usr/bin/env bash
# build.sh OUT_FOLDER: makes the tool, which then needs only Node 22: started.wasm (1.1 MB) and start.mjs. Needs cargo with the target wasm32-unknown-unknown.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; mkdir -p "$1"; out="$(cd "$1" && pwd)"; cache="${TESTS:-$HOME/.cache/csharp-wasm-core-tests}/started"; mkdir -p "$cache"
cargo build -q --release --locked --target wasm32-unknown-unknown --target-dir "$cache/rust" --manifest-path "$here/Cargo.toml"
cp "$cache/rust/wasm32-unknown-unknown/release/started.wasm" "$here/start.mjs" "$here/scripts.mjs" "$out/"
