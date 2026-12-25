#!/usr/bin/env bash
# bench.sh: what scripts cost a game, as IL2CPP programs: the bytes of the C# classes, and times. Needs what ../../bench/README.md says, and scriptc's folder installed.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; scripts="$(cd "$here/.." && pwd)"; . "$scripts/../../bench/common.sh"; "$bench/unity.sh" >&2
export NODE_NO_WARNINGS=1; out="$(mktemp -d "$BENCH/build/scripts.XXXX")"
measure() { # TICKS, defines: what size_of prints
  local dll; dll="$(mktemp -d "$BENCH/build/dll.XXXX")"; library "$dll" "$1"
  { echo "-define:$1${2:+;$2}"; echo "$here/Size.cs"; [ -z "${2:-}" ] || { echo "$scripts/csharp/Script.cs"; case "$2" in JZ) echo "$scripts/csharp/JzScript.cs" ;; *) echo "$scripts/csharp/ScriptcScript.cs" ;; esac; }; } > "$dll/main.rsp"
  size_of "$(il2cpp scripts-size "$dll" "@$dll/main.rsp" Experimental)"
}
for OPT in ${OPTS:--O3 -Os}; do export OPT; for one in "JZ=WASM_EXCEPTIONS" "SCRIPTC=WASM_WASI"; do
  read -r code0 _ z0 m0 <<< "$(measure "${one#*=}")"; read -r code _ z m <<< "$(measure "${one#*=}" "${one%%=*}")"
  echo "$OPT ${one%%=*}: the class adds $((z + m - z0 - m0)) bytes zipped, machine code $((code - code0))"
done; done
node "$scripts/build.mjs" "$scripts/test/values/values.ts" -o "$out/jz.wasm" >&2; node "$scripts/scriptc/build.mjs" "$scripts/test/values/values.ts" -o "$out/scriptc.wasm" >&2; node "$scripts/build.mjs" "$scripts/../../samples/scripts/offer.ts" -o "$out/offer.wasm" >&2
dll="$(mktemp -d "$BENCH/build/dll.XXXX")"; ticks="WASM_EXCEPTIONS;WASM_WASI"; library "$dll" "$ticks"
{ echo "-define:$ticks"; ls "$scripts"/csharp/*.cs; echo "$here/Speed.cs"; } > "$dll/speed.rsp"
export OPT=-O3; run "$(il2cpp scripts-speed "$dll" "@$dll/speed.rsp" Experimental)" "$out/jz.wasm" "$out/scriptc.wasm" "$out/offer.wasm"
