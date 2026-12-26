#!/usr/bin/env bash
# run.sh [js]: builds the plugin in Rust, or the one in JavaScript, and runs the game with it. Rust needs the target wasm32-unknown-unknown and wasm-tools, JavaScript Node 22 and the network.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; cache="${TESTS:-$HOME/.cache/csharp-wasm-core-tests}/component-sample"; mkdir -p "$cache"
if [ "${1:-rust}" = js ]; then
  [ -d "$cache/node_modules" ] || npm install --silent --prefix "$cache" @bytecodealliance/jco@1.44.0 @bytecodealliance/componentize-js@0.25.1
  (cd "$cache" && npx jco componentize "$here/shop.js" --wit "$here/wit" -n plugin --disable all -o "$cache/shop-js.wasm" > /dev/null); plugin="$cache/shop-js.wasm"
else
  # This target knows nothing of WASI, so the plugin needs only what the game gives.
  cargo build -q --release --target wasm32-unknown-unknown --target-dir "$cache/rust" --manifest-path "$here/plugin/Cargo.toml"; plugin="$cache/shop.wasm"
  wasm-tools component new "$cache/rust/wasm32-unknown-unknown/release/shop.wasm" -o "$plugin"
fi
echo "the plugin has $(wc -c < "$plugin") bytes, zipped $(gzip -9c "$plugin" | wc -c)"
dotnet build "$here" -c Release -v q -nologo -clp:NoSummary -o "$cache/game" > "$cache/build.txt" || { grep -m 10 error "$cache/build.txt" | sort -u; exit 1; }
dotnet "$cache/game/component.dll" "$plugin"
