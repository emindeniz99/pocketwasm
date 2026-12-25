#!/usr/bin/env bash
# size.sh [NAME=TICKS...]: what the core adds to an IL2CPP program for Linux x64 with stripping level High: program and metadata, each zipped (zlib 9), less the same program with an empty class.
#   Without arguments: the core alone, with the validator, and with each part. -O3 is what il2cpp's release builds take, -Os what a small Android build takes. OPTS: some of "-O3 -Os".
# The first time downloads Unity's files (unity.sh) and compiles the runtime, some minutes. Nothing in $BENCH may be published.
set -euo pipefail
. "$(dirname "$0")/common.sh"
"$bench/unity.sh"
if [ $# -eq 0 ]; then set -- "core=WASM_NO_VALIDATOR" "with the validator="; fi
measure() { # TICKS or "empty": the columns of size_of
  local dll; dll="$(mktemp -d "$BENCH/build/dll.XXXX")"
  if [ "$1" = empty ]; then csc "$dll" -target:library "-out:$dll/WasmCore.dll" "$bench/programs/Empty.cs"; else library "$dll" "$1"; fi
  size_of "$(il2cpp size "$dll" "$bench/programs/Size.cs" Experimental)"
}
for OPT in ${OPTS:--O3 -Os}; do
  export OPT
  read -r code0 metadata0 zipped0 zipped_metadata0 <<< "$(measure empty)"
  echo "| x64, $OPT, stripping High | adds, zipped | of it metadata | machine code |"; echo "|---|---:|---:|---:|"
  for one in "$@"; do
    read -r code metadata zipped zipped_metadata <<< "$(measure "${one#*=}")"
    printf "| %s | %d | %d | %d |\n" "${one%%=*}" $((zipped + zipped_metadata - zipped0 - zipped_metadata0)) $((zipped_metadata - zipped_metadata0)) $((code - code0))
  done
done
