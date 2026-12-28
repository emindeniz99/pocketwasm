#!/usr/bin/env bash
# run.sh: what marked methods cost as IL2CPP code: the time of a call that nobody repairs, with 0 and 1,000 of them, the time of a repaired one, and the bytes of each mark in the app. ARCH: x64 (without it) or arm64 for the sizes. OPT: -O3 (without it) or -Os. TICKS: more symbols.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; . "$here/../../../bench/common.sh"; "$bench/unity.sh" >&2; [ "${ARCH:-x64}" = x64 ] || "$bench/arm64.sh" >&2
command -v wasm-tools > /dev/null || export PATH="$PATH:$HOME/.cache/tools/cargo/bin"
out="$(mktemp -d "$BENCH/build/repairs.XXXX")"; ticks="WASM_GUESTS;WASM_NO_SIMD;WASM_NO_RELAXED_SIMD${TICKS:+;$TICKS}"; dll="$out/dll"; library "$dll" "$ticks"
cp "$here"/../../../plugins/guests/engines/*.wasm "$out/"
wasm-tools parse -o "$out/cost.wasm" - <<< '(module (memory (export "memory") 1) (func (export "guest:repairs/repairs#priced-price") (param i32 i32) (result i32) local.get 0 local.get 1 i32.add))'
sum() { read -r code meta zipped metadata <<< "$(size_of "$1")"; echo "$((code + meta)) $((zipped + metadata))"; }
program() { # COUNT marked|plain
  python3 "$here/many.py" "$1" "$2" > "$out/$1$2.cs"
  { echo "-define:$ticks"; generator; echo "$here/Cost.cs"; echo "$out/$1$2.cs"; echo "$here/../../../samples/repairs/Repairs.cs"; } > "$out/$1$2.rsp"
  il2cpp "repairs-$1$2" "$dll" "@$out/$1$2.rsp" "${LEVEL:-Experimental}"
}
first() { # what one marked method and Repairs.cs add to a game that has scripts and a plugin
  { echo "-define:$ticks${1:+;$1}"; generator; echo "$here/Size.cs"; [ -z "$1" ] || echo "$here/../../../samples/repairs/Repairs.cs"; } > "$out/size$1.rsp"; il2cpp "repairs-first$1" "$dll" "@$out/size$1.rsp" "${LEVEL:-Experimental}"; }
[ -n "${TICKS:-}" ] || { with="$(first REPAIRS)"; without="$(first "")"; read -r a b <<< "$(sum "$with")"; read -r c d <<< "$(sum "$without")"; echo "the first mark, ${ARCH:-x64}: $((a - c)) bytes, $((b - d)) zipped"; }
some="$(program 1000 marked)"; none="$(program 1000 plain)"; read -r a b <<< "$(sum "$some")"; read -r c d <<< "$(sum "$none")"
echo "each mark, ${ARCH:-x64}: $(((a - c) / 1000)) bytes, $(((b - d) / 1000)) zipped"
[ "${ARCH:-x64}" = x64 ] || exit 0
run "$none" | sed 's/^/without marks: /'; run "$some" "$out"
