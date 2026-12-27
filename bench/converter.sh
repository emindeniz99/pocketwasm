#!/usr/bin/env bash
# converter.sh: what the C# of the component converter (plugins/components/host/ComponentTasks.cs and ConvertedComponent.cs) adds to a Unity game that already runs modules with WASI in slices and has stacks, zipped. The whole files, also what the game does not call: the linker takes nothing out of code that stands in the game. ARCH: arm64 (without it) or x64. LEVELS: "High Minimal". OPT: -Os.
set -euo pipefail
. "$(dirname "$0")/common.sh"
LEVELS="${LEVELS:-High Minimal}"; export ARCH="${ARCH:-arm64}" OPT="${OPT:--Os}"; "$bench/unity.sh"; [ "$ARCH" = x64 ] || "$bench/arm64.sh"
host="$project/plugins/components/host"; out="$(mktemp -d "$BENCH/build/converter.XXXX")"
core="WASM_NO_VALIDATOR;WASM_NO_SIMD;WASM_NO_RELAXED_SIMD;WASM_NO_EXCEPTIONS;WASM_NO_TAIL_CALLS;WASM_NO_FUNCTION_REFERENCES;WASM_NO_GC;WASM_NO_LOADER;WASM_NO_JOIN;WASM_NO_PIECES;WASM_NO_MEMORIES;WASM_NO_TRACES"
one() { # LEVEL DEFINE FILES...
  local dll level="$1"; dll="$(mktemp -d "$BENCH/build/dll.XXXX")"; library "$dll" "$core"; [ "$level" != High ] || level=Experimental
  { echo "-define:$2;$core"; printf '%s\n' "${@:3}" "$bench/programs/Convert.cs"; } > "$dll/main.rsp"
  read -r _ _ zipped metadata <<< "$(size_of "$(il2cpp convert "$dll" "@$dll/main.rsp" "$level")")"; echo $((zipped + metadata))
}
for level in $LEVELS; do
  one "$level" NONE > "$out/$level.NONE" & one "$level" KNOWN "$host/ComponentTasks.cs" > "$out/$level.KNOWN" & one "$level" VALUES "$host/ComponentTasks.cs" "$host/ConvertedComponent.cs" > "$out/$level.VALUES" & wait
done
echo "| $ARCH, $OPT, bytes | $(sed 's/ / | /g' <<< "$LEVELS") |"; echo "|---|---:|---:|"
for row in "ComponentTasks.cs, for known types|KNOWN" "with ConvertedComponent.cs, for any type|VALUES"; do echo "| ${row%|*} |$(for level in $LEVELS; do printf ' %s |' $(($(cat "$out/$level.${row#*|}") - $(cat "$out/$level.NONE"))); done)"; done
