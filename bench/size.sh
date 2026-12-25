#!/usr/bin/env bash
# size.sh [NAME=TICKS | NAME=TICKS@FOLDER ...]: what the core adds to an IL2CPP program for Linux with stripping level High: program and metadata, each zipped (zlib 9), less the same program with an empty class.
#   Without arguments: the core alone, with the validator, and with each part. -O3 is what il2cpp's release builds take, -Os what a small Android build takes. OPTS: some of "-O3 -Os". ARCH: x64, or arm64 as phones have.
# FOLDER: this core from another checkout. A line of the default list is the core with the validator and that part. MAIN: another program than Size.cs, with EMPTY beside it.
# The first time downloads Unity's files (unity.sh) and compiles the runtime, some minutes. Nothing in $BENCH may be published.
set -euo pipefail
. "$(dirname "$0")/common.sh"
"$bench/unity.sh"; [ "${ARCH:-x64}" = x64 ] || "$bench/arm64.sh"
if [ $# -eq 0 ]; then set -- "core=WASM_NO_VALIDATOR" "with the validator=" "and SIMD=WASM_SIMD" "and exceptions=WASM_EXCEPTIONS" "and tail calls=WASM_TAIL_CALLS" "with all of them=WASM_SIMD;WASM_EXCEPTIONS;WASM_TAIL_CALLS"; fi
measure() { # TICKS or "empty": the columns of size_of
  local dll; dll="$(mktemp -d "$BENCH/build/dll.XXXX")"
  if [ "$1" = empty ]; then csc "$dll" -target:library "-out:$dll/WasmCore.dll" "${EMPTY:-$bench/programs/Empty.cs}"; elif [[ "$1" = *@* ]]; then (project="$(cd "${1#*@}" && pwd)"; library "$dll" "${1%@*}"); else library "$dll" "$1"; fi
  size_of "$(il2cpp size "$dll" "${MAIN:-$bench/programs/Size.cs}" Experimental)"
}
for OPT in ${OPTS:--O3 -Os}; do
  export OPT
  read -r code0 metadata0 zipped0 zipped_metadata0 <<< "$(measure empty)"
  echo "| ${ARCH:-x64}, $OPT, stripping High | adds, zipped | of it metadata | machine code |"; echo "|---|---:|---:|---:|"
  for one in "$@"; do
    read -r code metadata zipped zipped_metadata <<< "$(measure "${one#*=}")"
    printf "| %s | %d | %d | %d |\n" "${one%%=*}" $((zipped + zipped_metadata - zipped0 - zipped_metadata0)) $((zipped_metadata - zipped_metadata0)) $((code - code0))
  done
done
