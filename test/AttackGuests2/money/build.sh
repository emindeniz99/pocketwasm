#!/usr/bin/env bash
# build.sh FOLDER MODULES: the scripts, the plugin and three signed modules. MODULES: where run.sh has lua.wasm and quickjs.wasm.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; core="$here/../../.."; out="$1"; . "$core/plugins/guests/tools.sh"; tools="$core/tools/scripts"; export NODE_NO_WARNINGS=1; all=()
[ -d "$tools/node_modules/jz" ] || npm ci --prefix "$tools" --ignore-scripts --no-audit --no-fund >&2
for f in "$here"/{money,items,weekly}.ts "$core"/samples/scripts/templates/{daily,wheel,hunt}.ts; do node "$tools/build.mjs" "$f" --game "$core/samples/scripts/game.d.ts" -o "$out/$(basename "$f" .ts).wasm" > /dev/null & all+=($!); done
for one in "${all[@]}"; do wait "$one"; done
cp "$core"/samples/scripts/templates/{daily,wheel,hunt}.schema.json "$2"/{lua,quickjs}.wasm "$out/"
"$WASM_TOOLS" parse "$here/raw.wat" -o "$out/raw.wasm"
sign() { node "$core/tools/sign.mjs" "$@"; }
# A key for this run only.
sign new-key "$out/key.pem" > /dev/null; sign public "$out/key.pem" | sed -n 's/^base64://p' | tr -d ' \n' > "$out/key.txt"
for v in 1 2; do sign "$out/key.pem" shop $v "$out/raw.wasm" "$out/shop$v.wasm" > /dev/null; done; sign "$out/key.pem" quiz 1 "$out/raw.wasm" "$out/quiz1.wasm" > /dev/null
