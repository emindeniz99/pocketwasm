#!/usr/bin/env bash
# build.sh APP1 APP2 MODULES OUT: the plugin for each version of the app, the event, and the module with constants.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; core="$here/../../.."; out="$4"; . "$core/plugins/guests/tools.sh"; export NODE_NO_WARNINGS=1; mkdir -p "$out"
for v in 1 2; do
  mkdir -p "$out/wit$v"; app=$([ $v = 1 ] && echo "$1" || echo "$2"); dotnet "$app/joined.dll" files "$out/wit$v"; "$WIT_BINDGEN" c "$out/wit$v/shop.wit" -w guest --out-dir "$out/wit$v" > /dev/null
  "$WASI/bin/clang" --target=wasm32-wasip1 -mexec-model=reactor -Os -s -Wl,--export=__stack_pointer -I "$out/wit$v" "$here/plugin.c" "$out/wit$v/guest.c" "$out/wit$v/guest_component_type.o" -o "$out/shop$v.wasm"
done
node "$core/tools/scripts/build.mjs" "$here/../money/money.ts" --game "$core/samples/scripts/game.d.ts" -o "$out/money.wasm" > /dev/null
"$WASM_TOOLS" parse "$here/constants.wat" -o "$out/constants.wasm"; cp "$3"/{lua,quickjs}.wasm "$out/"
