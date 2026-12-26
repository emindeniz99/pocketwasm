#!/usr/bin/env bash
# run.sh BROWSER compare|edge|costs: Trial.cs in a browser: chromium, jsc, webkitgtk. CALLS: KB for all calls, 8192 without it. Needs wasm-tools, and a rustc with wasm32-wasip1.
set -euo pipefail
here="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"; . "$here/../../../bench/common.sh"; modules="$("$bench/modules.sh")"
wasm-tools parse "$here/trial.wat" -o "$modules/trial.wasm"; rustc --target wasm32-wasip1 -O -C strip=symbols "$here/wasi.rs" -o "$modules/wasi.wasm"
app="$("$here/build.sh" 2> "$BENCH/build/trial.log" | tail -1)"; [ -n "$app" ] || { tail -5 "$BENCH/build/trial.log"; exit 1; }
# A container may not give V8 the signals that it waits for: there compare and edge need checks that are written out. Speed is measured without them.
[ "$2" = costs ] || set -- "$1" "$2" --flag --js-flags=--wasm-enforce-bounds-checks
browser="$1" what="$2"; shift 2; node "$bench/web.mjs" "$app" --browser "$browser" --stack "${CALLS:-8192}" "$@" --files "$modules" -- "$what" "$modules"
