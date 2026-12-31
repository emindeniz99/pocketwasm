#!/usr/bin/env bash
# build.sh: makes typescript.wasm and LICENSES.txt, which the repository has, so that nobody needs Rust. Needs cargo with the target wasm32-unknown-unknown. CHECK=1 writes nothing, and fails when the file in the repository does something else with test/*.ts than the source does now.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; cache="${TESTS:-$HOME/.cache/pocketwasm-tests}/typescript"; mkdir -p "$cache"; target="$cache/target-$(cksum <<< "$here" | cut -d" " -f1)"
. "$here/../../plugins/guests/tools.sh"
# No paths of this computer in the file.
export RUSTFLAGS="--remap-path-prefix=${CARGO_HOME:-$HOME/.cargo}=cargo --remap-path-prefix=$(rustc --print sysroot)=rust --remap-path-prefix=$here=typescript"
cargo build -q --release --locked --target wasm32-unknown-unknown --target-dir "$target" --manifest-path "$here/Cargo.toml"
made="$cache/typescript.wasm"
"$BINARYEN/wasm-opt" -Oz --converge --enable-bulk-memory --enable-nontrapping-float-to-int --enable-sign-ext --enable-mutable-globals --enable-multivalue --enable-reference-types "$target/wasm32-unknown-unknown/release/typescript.wasm" -o "$made"
if [ -n "${CHECK:-}" ]; then node "$here/test/same.mjs" "$here/typescript.wasm" "$made"; exit; fi
cp "$made" "$here/typescript.wasm"; chmod 644 "$here/typescript.wasm"
cargo metadata --format-version 1 --locked --filter-platform wasm32-unknown-unknown --manifest-path "$here/Cargo.toml" | node "$here/licences.mjs" "$(cargo tree --locked --target wasm32-unknown-unknown -e normal --prefix none --format '{p}' --manifest-path "$here/Cargo.toml")" > "$here/LICENSES.txt"
wc -c "$here/typescript.wasm" "$here/LICENSES.txt"
