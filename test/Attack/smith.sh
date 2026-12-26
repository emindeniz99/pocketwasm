#!/usr/bin/env bash
# smith.sh [COUNT] [SEED]: COUNT modules of wasm-smith for each of four processes, one of them without the optional parts, in V8 and in the core. Needs cargo. KIND=objects: with garbage collection, KIND=memories: with several memories and addresses of 64 bits too, for a core that has it. BIN: the folder of another build of the program; APP: that of il2cpp.
set -euo pipefail
. "$(dirname "$0")/common.sh"; count="${1:-20000}"; seed="${2:-1}"; out="$(mktemp -d "$work/smith.XXXX")"
NODE=node; flags=(--experimental-wasm-exnref); case "${KIND:-}" in objects | memories) newnode; flags=() ;; esac
export CARGO_TARGET_DIR="$work/smith-target"; cargo build -q --release --manifest-path "$here/smith/Cargo.toml"
if [ -n "${APP:-}" ]; then core=("$APP/app"); else core=(dotnet "${BIN:-$cache/bin/attack}/attack.dll"); fi
one() {
  "$CARGO_TARGET_DIR/release/smith" $((seed * 10 + $1)) "$count" $2 > "$out/$1.txt"; "$NODE" "${flags[@]}" --stack-size=3900 "$here/smith.mjs" "$out/$1.txt" > "$out/$1.v8"
  (cd "$(dirname "${core[-1]}")" && "${core[@]}" smith "$out/$1.v8" && "${core[@]}" more "$out/$1.txt") > "$out/$1.log"
}
ulimit -s 65536 || true
one 0 ${KIND:-plain} & pids=($!); for i in 1 2 3; do one $i "${KIND:-}" & pids+=($!); done
code=0; for p in "${pids[@]}"; do wait "$p" || code=1; done
cut -c1-700 "$out"/*.log; echo "$out"; exit $code
