#!/usr/bin/env bash
# glue.sh: what each file of plugins/languages and plugins/extism adds to a Unity game that already runs WASI modules with every part of the core that they need, zipped. ARCH: arm64 (without it) or x64. LEVELS: "High Minimal". OPT: -Os.
set -euo pipefail
. "$(dirname "$0")/common.sh"
export ARCH="${ARCH:-arm64}" OPT="${OPT:--Os}"; "$bench/unity.sh"; [ "$ARCH" = x64 ] || "$bench/arm64.sh"
one() { # LEVEL DEFINE FILES...
  local dll; dll="$(mktemp -d "$BENCH/build/dll.XXXX")"; library "$dll" "WASM_NO_SIMD;WASM_NO_RELAXED_SIMD;WASM_NO_TAIL_CALLS;WASM_NO_LOADER;WASM_NO_JOIN;WASM_NO_SERVICES;WASM_NO_PIECES;WASM_NO_MEMORIES"
  { echo "-define:$2"; for f in "${@:3}"; do echo "$project/plugins/$f.cs"; done; echo "$bench/programs/Glue.cs"; } > "$dll/main.rsp"
  read -r _ _ zipped metadata <<< "$(size_of "$(il2cpp glue "$dll" "@$dll/main.rsp" "$1")")"; echo $((zipped + metadata))
}
l=languages; echo "| $ARCH, $OPT | $(sed 's/ / | /g' <<< "${LEVELS:-High Minimal}") |"; echo "|---|---:|---:|"
linker() { [ "$1" = High ] && echo Experimental || echo "$1"; }
out="$(mktemp -d "$BENCH/build/glue.XXXX")"
jobs=(); for level in ${LEVELS:-High Minimal}; do
  jobs+=("none|$level|NONE"); for line in "AssemblyScript|ASSEMBLYSCRIPT $l/AssemblyScript $l/Numbers" "MoonBit|MOONBIT $l/MoonBit" "Emscripten|EMSCRIPTEN $l/Emscripten $l/Calls" "Dart|DART $l/Dart $l/Bridge $l/JsStrings $l/Numbers $l/Calls" "TeaVM|TEAVM $l/TeaVm $l/Bridge $l/JsStrings $l/Calls" "SideModules|SIDES $l/SideModules $l/Calls" "Extism|EXTISM extism/Extism"; do jobs+=("${line%%|*}|$level|${line#*|}"); done
done
# Three at a time: each compiles C++ with several processes of its own.
for job in "${jobs[@]}"; do
  while [ "$(jobs -rp | wc -l)" -ge 3 ]; do wait -n; done
  IFS='|' read -r name level what <<< "$job"; read -ra what <<< "$what"; one "$(linker "$level")" "${what[@]}" > "$out/$name.$level" &
done; wait
for name in AssemblyScript MoonBit Emscripten Dart TeaVM SideModules Extism; do
  row="| $name |"; for level in ${LEVELS:-High Minimal}; do row="$row $(($(cat "$out/$name.$level") - $(cat "$out/none.$level"))) |"; done; echo "$row"
done
