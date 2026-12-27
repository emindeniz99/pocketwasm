#!/usr/bin/env bash
# glue.sh: what each file of plugins/languages and plugins/extism adds to a Unity game that already runs WASI modules with every part of the core that they need, zipped; and what each of plugins/components/host adds to one that runs components. ARCH: arm64 (without it) or x64. LEVELS: "High Minimal". OPT: -Os. ONLY: a part of the names, such as Wasi. SMALL=1: in a small app, whose core has WASM_LOWERED and none of the parts of 3.0.
set -euo pipefail
. "$(dirname "$0")/common.sh"
LEVELS="${LEVELS:-High Minimal}"; export ARCH="${ARCH:-arm64}" OPT="${OPT:--Os}"; "$bench/unity.sh"; [ "$ARCH" = x64 ] || "$bench/arm64.sh"
one() { # LEVEL DEFINE FILES...
  local dll more=""; dll="$(mktemp -d "$BENCH/build/dll.XXXX")"; [[ "$2" != *WASM_COMPONENTS ]] || more=";WASM_COMPONENTS"
  if [ -n "${SMALL:-}" ]; then library "$dll" "WASM_LOWERED;WASM_NO_SIMD;WASM_NO_RELAXED_SIMD;WASM_NO_EXCEPTIONS;WASM_NO_TAIL_CALLS;WASM_NO_FUNCTION_REFERENCES;WASM_NO_GC;WASM_NO_MEMORIES;WASM_NO_SNAPSHOTS;WASM_NO_JOIN;WASM_NO_TRACES;WASM_NO_SERVICES"; set -- "$1" "$2;WASM_LOWERED;WASM_NO_GC" "${@:3}"
  else library "$dll" "WASM_NO_SIMD;WASM_NO_RELAXED_SIMD;WASM_NO_TAIL_CALLS;WASM_NO_LOADER;WASM_NO_JOIN;WASM_NO_PIECES$([ -n "$more" ] || echo ";WASM_NO_SERVICES;WASM_NO_MEMORIES")$more"; fi
  { echo "-define:$2"; for f in "${@:3}"; do echo "$project/plugins/$f.cs"; done; echo "$bench/programs/Glue.cs"; } > "$dll/main.rsp"
  read -r _ _ zipped metadata <<< "$(size_of "$(il2cpp glue "$dll" "@$dll/main.rsp" "$1")")"; echo $((zipped + metadata))
}
l=languages h=components/host; echo "| $ARCH, $OPT | $(sed 's/ / | /g' <<< "${LEVELS:-High Minimal}") |"; echo "|---|---:|---:|"
linker() { [ "$1" = High ] && echo Experimental || echo "$1"; }
out="$(mktemp -d "$BENCH/build/glue.XXXX")"
jobs=(); for level in ${LEVELS:-High Minimal}; do
  jobs+=("none|$level|NONE" "components|$level|NONE;WASM_COMPONENTS"); for line in "AssemblyScript|ASSEMBLYSCRIPT $l/AssemblyScript $l/Numbers" "MoonBit|MOONBIT $l/MoonBit" "Emscripten|EMSCRIPTEN $l/Emscripten $l/Calls" "Dart|DART $l/Dart $l/Bridge $l/JsStrings $l/Numbers $l/Calls" "TeaVM|TEAVM $l/TeaVm $l/Bridge $l/JsStrings $l/Calls" "SideModules|SIDES $l/SideModules $l/Calls" "Extism|EXTISM extism/Extism" "WasiHttp|HTTP;WASM_COMPONENTS $h/WasiHttp" "WasiKeyValue|VALUES;WASM_COMPONENTS $h/WasiKeyValue" "WasiConfig|CONFIG;WASM_COMPONENTS $h/WasiConfig" "WasiLogging|LOGGING;WASM_COMPONENTS $h/WasiLogging"; do jobs+=("${line%%|*}|$level|${line#*|}"); done
done
# Three at a time: each compiles C++ with several processes of its own.
for job in "${jobs[@]}"; do
  while [ "$(jobs -rp | wc -l)" -ge 3 ]; do wait -n; done
  IFS='|' read -r name level what <<< "$job"; [[ -z "${SMALL:-}" || "$what" != *WASM_COMPONENTS* ]] || continue; case $name in none | components) ;; *"${ONLY:-}"*) ;; *) continue ;; esac; read -ra what <<< "$what"; one "$(linker "$level")" "${what[@]}" > "$out/$name.$level" &
done; wait
for name in AssemblyScript MoonBit Emscripten Dart TeaVM SideModules Extism WasiHttp WasiKeyValue WasiConfig WasiLogging; do
  [ -s "$out/$name.${LEVELS%% *}" ] || [ -z "${ONLY:-}${SMALL:-}" ] || continue
  before=none; [[ $name != Wasi* ]] || before=components
  row="| $name |"; for level in ${LEVELS:-High Minimal}; do row="$row $(($(cat "$out/$name.$level") - $(cat "$out/$before.$level"))) |"; done; echo "$row"
done
