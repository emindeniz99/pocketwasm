#!/usr/bin/env bash
# size.sh [NAME=TICKS | NAME=TICKS@FOLDER ...]: what the core adds to an IL2CPP program for Linux with stripping level High: program and metadata, each zipped (zlib 9), less the same program with empty classes.
#   Without arguments: the core alone, with the validator, and with each part. -O3 is what il2cpp's release builds take, -Os what a small Android build takes. OPTS: some of "-O3 -Os". LEVEL: Minimal, or High without it. ARCH: x64, or arm64 as phones have.
# FOLDER: this core from another checkout. A line of the default list is the core with the validator and that part. SNAPSHOT: the program saves and restores a state. MAIN: another program than Size.cs, with EMPTY beside it.
# The first time downloads Unity's files (unity.sh) and compiles the runtime, some minutes. Nothing in $BENCH may be published.
set -euo pipefail
. "$(dirname "$0")/common.sh"
"$bench/unity.sh"; [ "${ARCH:-x64}" = x64 ] || "$bench/arm64.sh"
if [ $# -eq 0 ]; then set -- "core=WASM_NO_VALIDATOR" "with the validator=" "and SIMD=WASM_SIMD" "and exceptions=WASM_EXCEPTIONS" "and tail calls=WASM_TAIL_CALLS" "and references to functions=WASM_FUNCTION_REFERENCES" "and garbage collection=WASM_FUNCTION_REFERENCES;WASM_GC" "and SIMD, relaxed=WASM_SIMD;WASM_RELAXED_SIMD" "and saving a state=SNAPSHOT" "and WASI=WASM_WASI" "and the loader=WASM_LOADER" "with all of them=WASM_SIMD;WASM_RELAXED_SIMD;WASM_EXCEPTIONS;WASM_TAIL_CALLS;WASM_FUNCTION_REFERENCES;WASM_GC;WASM_WASI;WASM_LOADER;SNAPSHOT"; fi
measure() { # TICKS, empty: the columns of size_of
  local dll ticks="${1%@*}" from=""; dll="$(mktemp -d "$BENCH/build/dll.XXXX")"; [[ "$1" != *@* ]] || from="${1#*@}"
  if [ -n "${2:-}" ]; then csc "$dll" -target:library "-out:$dll/WasmCore.dll" "${EMPTY:-$bench/programs/Empty.cs}"
  elif [ -n "$from" ]; then (project="$(cd "$from" && pwd)"; library "$dll" "$ticks"); else library "$dll" "$ticks"; fi
  # The program itself only knows these three, so the other lines share one empty program.
  { echo "-define:NONE;$(tr ';' '\n' <<< "$ticks" | grep -E 'WASI|LOADER|SNAPSHOT' | tr '\n' ';')"; echo "${MAIN:-$bench/programs/Size.cs}"; } > "$dll/main.rsp"
  size_of "$(il2cpp size "$dll" "@$dll/main.rsp" "${LEVEL:-Experimental}")"
}
for OPT in ${OPTS:--O3 -Os}; do
  export OPT
  echo "| ${ARCH:-x64}, $OPT, stripping $([ "${LEVEL:-Experimental}" = Experimental ] && echo High || echo "$LEVEL") | adds, zipped | of it metadata | machine code |"; echo "|---|---:|---:|---:|"
  for one in "$@"; do
    read -r code0 metadata0 zipped0 zipped_metadata0 <<< "$(measure "${one#*=}" empty)"
    read -r code metadata zipped zipped_metadata <<< "$(measure "${one#*=}")"
    printf "| %s | %d | %d | %d |\n" "${one%%=*}" $((zipped + zipped_metadata - zipped0 - zipped_metadata0)) $((zipped_metadata - zipped_metadata0)) $((code - code0))
  done
done
