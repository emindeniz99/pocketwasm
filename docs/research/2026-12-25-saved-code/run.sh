#!/usr/bin/env bash
# run.sh [ROUNDS]: the table of ../2026-12-25-saved-code.md: a copy of the core with core.patch and Trial.cs, as il2cpp code. OPT: -O3 or -Os. Needs what ../../../bench/README.md says, node and npm.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; . "$here/../../../bench/common.sh"; "$bench/unity.sh"
work="$(mktemp -d "$BENCH/build/saved-code.XXXX")"; mkdir "$work/core" "$work/dll" "$work/modules"
cp "$project"/src/WasmCore/*.cs "$here/Trial.cs" "$work/core/"; patch -s "$work/core/Interpreter.cs" "$here/core.patch"
modules="$("$bench/modules.sh")"; cp "$modules/quickjs.wasm" "$modules/lua.wasm" "$project/unity/Samples/Event/Resources/event.wasm" "$work/modules/"
scripts="${SCRIPTS:-$HOME/.cache/csharp-wasm-core-tests/scripts}"; mkdir -p "$scripts"; cp "$project"/tools/scripts/{*.mjs,*.d.ts,lower.wasm,package.json,package-lock.json} "$scripts/"
[ -f "$scripts/node_modules/jz/index.js" ] || (cd "$scripts" && npm ci --ignore-scripts --no-audit --no-fund > /dev/null)
node --no-warnings "$scripts/build.mjs" "$project/samples/scripts/gift.ts" --game "$project/samples/scripts/game.d.ts" -o "$work/modules/gift.wasm" > /dev/null
ticks="WASM_SIMD;WASM_EXCEPTIONS;WASM_TAIL_CALLS;WASM_WASI"
# shellcheck disable=SC2046 # one argument per file
csc "$work/dll" -target:library "-define:$ticks" "-out:$work/dll/WasmCore.dll" $(sources "$work/core")
{ echo "-define:$ticks"; echo "$here/Start.cs"; echo "$project/tools/scripts/csharp/Script.cs"; echo "$project/tools/scripts/csharp/JzScript.cs"; } > "$work/main.rsp"
app="$(il2cpp saved-code "$work/dll" "@$work/main.rsp" Experimental)"
cd "$work"; run "$app" "$work/modules" "${1:-40}"
