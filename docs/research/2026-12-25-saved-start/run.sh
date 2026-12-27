#!/usr/bin/env bash
# run.sh [ROUNDS]: the first table of ../2026-12-25-saved-start.md, as il2cpp code. OPT: -O3 or -Os. Needs what ../../../bench/README.md says.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; . "$here/../../../bench/common.sh"; "$bench/unity.sh"
work="$(mktemp -d "$BENCH/build/saved-start.XXXX")"; mkdir "$work/dll" "$work/states"
library "$work/dll" "WASM_SIMD;WASM_EXCEPTIONS;WASM_TAIL_CALLS;WASM_WASI"
{ echo "$here/Start.cs"; echo "$project/docs/research/scripts/published-quickjs/QuickJs.cs"; echo "$project/docs/research/scripts/published-quickjs/IScripts.cs"; echo "$project/tools/scripts/csharp/Utf8.cs"; } > "$work/main.rsp"
app="$(il2cpp saved-start "$work/dll" "@$work/main.rsp" Experimental)"
run "$app" "$("$bench/modules.sh")/quickjs.wasm" "$work/states" "${1:-30}"
