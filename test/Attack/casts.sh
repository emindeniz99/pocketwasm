#!/usr/bin/env bash
# casts.sh [COUNT] [SEED]: COUNT modules for each of three processes, full of casts and jumps that depend on types, in V8 and in the core, at once and in slices. BIN, APP: see smith.sh.
set -euo pipefail
. "$(dirname "$0")/common.sh"; count="${1:-1500}"; seed="${2:-1}"; out="$(mktemp -d "$work/casts.XXXX")"
if [ -n "${APP:-}" ]; then core=("$APP/app"); else core=(dotnet "${BIN:-$cache/bin/attack}/attack.dll"); fi
one() {
  mkdir "$out/$1"; python3 "$here/casts.py" "$count" $((seed * 10 + $1)) "$out/$1" > "$out/$1.txt"; node --experimental-wasm-exnref "$here/smith.mjs" "$out/$1.txt" > "$out/$1.v8"
  (cd "$(dirname "${core[-1]}")" && "${core[@]}" smith "$out/$1.v8" && PAUSE=1 "${core[@]}" smith "$out/$1.v8") > "$out/$1.log"
}
pids=(); for i in 1 2 3; do one $i & pids+=($!); done
code=0; for p in "${pids[@]}"; do wait "$p" || code=1; done
cut -c1-700 "$out"/*.log | grep -v '^  '; echo "$out"; exit $code
