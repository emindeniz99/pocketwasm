#!/usr/bin/env bash
# ticks.sh [COUNT]: builds with fewer parts: modules of wasm-smith without and with the optional parts, where a module either does what V8 says or is refused as Malformed, and the hand-made modules. CORE: see build.sh. ALSO: more sets of parts, with a space between.
set -euo pipefail
. "$(dirname "$0")/common.sh"; count="${1:-1500}"; out="$(mktemp -d "$work/ticks.XXXX")"; export MISSING=1
export CARGO_TARGET_DIR="$work/smith-target"; cargo build -q --release --manifest-path "$here/smith/Cargo.toml"
"$CARGO_TARGET_DIR/release/smith" 901 "$count" plain > "$out/plain.txt"; "$CARGO_TARGET_DIR/release/smith" 902 "$count" > "$out/full.txt"
for f in plain full; do node --experimental-wasm-exnref --stack-size=3900 "$here/smith.mjs" "$out/$f.txt" > "$out/$f.v8"; done
one() { # PARTS
  local app name="${1//;/ }"
  app="$(TICKS="$1" "$here/build.sh")" || { echo "WRONG [$name] does not build"; return 1; }
  { for f in plain full; do dotnet "$app/attack.dll" smith "$out/$f.v8" && dotnet "$app/attack.dll" more "$out/$f.txt"; done; dotnet "$app/attack.dll" hosts "$here/known.txt"; dotnet "$app/attack.dll" memory "$here/known.txt"; dotnet "$app/attack.dll" new "$here/known.txt"; } > "$out/$name.log" 2>&1 || true
  echo "[$name] $(grep -cE ' 0 (differ|wrong)[, ]|, 0 wrong$' "$out/$name.log") of 7 right"; grep -E -A2 'WRONG|DIFFERS|Unhandled|REPAIRED' "$out/$name.log" | cut -c1-300 | head -8 || true
  [ "$(grep -cE ' 0 (differ|wrong)[, ]|, 0 wrong$' "$out/$name.log")" = 7 ]
}
without() { local s=WASM_SIGNATURES p; for p; do s="$s;WASM_NO_$p"; done; echo "$s"; }
vectors=(SIMD RELAXED_SIMD) objects=(GC FUNCTION_REFERENCES)
sets=("" "$(without "${vectors[@]}")" "$(without EXCEPTIONS)" "$(without TAIL_CALLS)" "$(without RELAXED_SIMD)" "$(without GC)" "$(without "${objects[@]}")" "WASM_NO_WASI;WASM_NO_LOADER" "$(without VALIDATOR)"
  "$(without VALIDATOR "${vectors[@]}" EXCEPTIONS TAIL_CALLS "${objects[@]}")" "$(without "${vectors[@]}" EXCEPTIONS TAIL_CALLS "${objects[@]}")" "$(without EXCEPTIONS "${objects[@]}")" "$(without PIECES)" "$(without MEMORIES)" "$(without JOIN PAUSE SERVICES)" "$(without PIECES MEMORIES)" "$(without VALIDATOR MEMORIES)" "WASM_SIGNATURES;WASM_PROPOSALS" "WASM_SIGNATURES;WASM_ATOMICS" ${ALSO:-})
code=0; for ((i = 0; i < ${#sets[@]}; i += 4)); do pids=(); for s in "${sets[@]:i:4}"; do one "$s" & pids+=($!); done; for p in "${pids[@]}"; do wait "$p" || code=1; done; done
echo "$out"; exit $code
