#!/usr/bin/env bash
# size.sh [NAME=TICKS | NAME=TICKS@FOLDER ...]: what the core adds to an IL2CPP program for Linux with stripping level High (LEVELS: "High Minimal" for both, Minimal is Unity's default for IL2CPP): program and metadata, each zipped (zlib 9), less the same program with empty classes.
#   Without arguments: the core alone, with the validator, and with each part. -O3 is what il2cpp's release builds take, -Os what a small Android build takes. SHORT=1: only the first two and the last two: tiny, which is what cannot come from a server later, and everything. OPTS: some of "-O3 -Os". ARCH: x64, or arm64 as phones have.
# FOLDER: this core from another checkout. A line of the default list is the core with the validator and that part. SNAPSHOT: the program saves and restores a state. SAVED_START: it starts from a file. MAIN: another program than Size.cs, with EMPTY beside it.
# The first time downloads Unity's files (unity.sh) and compiles the runtime, some minutes. Nothing in $BENCH may be published.
set -euo pipefail
. "$(dirname "$0")/common.sh"
"$bench/unity.sh"; [ "${ARCH:-x64}" = x64 ] || "$bench/arm64.sh"
none="WASM_NO_VALIDATOR;WASM_NO_SIMD;WASM_NO_RELAXED_SIMD;WASM_NO_EXCEPTIONS;WASM_NO_TAIL_CALLS;WASM_NO_FUNCTION_REFERENCES;WASM_NO_GC;WASM_NO_WASI;WASM_NO_LOADER;WASM_NO_PAUSE;WASM_NO_JOIN;WASM_NO_SERVICES;WASM_NO_PIECES;WASM_NO_MEMORIES;WASM_NO_TRACES;WASM_NO_SNAPSHOTS;WASM_NO_STACKS"
with() { local r="$none;"; for one in "$@"; do r="${r/WASM_NO_$one;/}"; done; echo "${r%;}"; } # the defines that leave only these parts
if [ $# -eq 0 ]; then v="$(with VALIDATOR)"
  set -- "the core=$none" "with the validator=$v" "and SIMD=$(with VALIDATOR SIMD)" "and relaxed SIMD=$(with VALIDATOR SIMD RELAXED_SIMD)" "and exceptions=$(with VALIDATOR EXCEPTIONS)" "and tail calls=$(with VALIDATOR TAIL_CALLS)" \
    "and typed references=$(with VALIDATOR FUNCTION_REFERENCES)" "and garbage collection=$(with VALIDATOR FUNCTION_REFERENCES GC)" "and saving a state=$(with VALIDATOR SNAPSHOTS);SNAPSHOT" "and a saved start=$(with VALIDATOR SNAPSHOTS);SAVED_START" "and WASI=$(with VALIDATOR WASI)" "and objects and proposals=$(with VALIDATOR FUNCTION_REFERENCES GC);WASM_PROPOSALS" "and services=$(with VALIDATOR SERVICES)" "and memory in pieces=$(with VALIDATOR PIECES)" "and modules of tools/lower=$(with VALIDATOR PIECES);WASM_LOWERED" "and modules of tools/lower with values=$(with VALIDATOR PIECES);WASM_LOWERED;WASM_LOWERED_VALUES" "and other memories=$(with VALIDATOR MEMORIES)" "and pausing=$(with VALIDATOR PAUSE)" "and stacks=$(with VALIDATOR STACKS)" "and stack switching=$(with VALIDATOR FUNCTION_REFERENCES GC EXCEPTIONS STACKS);WASM_SWITCHING" "and all that it needs=$(with VALIDATOR FUNCTION_REFERENCES GC EXCEPTIONS STACKS)" "and atomics=$(with VALIDATOR PAUSE);WASM_ATOMICS" "and joining=$(with VALIDATOR JOIN)" "and the loader=$(with VALIDATOR LOADER)" \
    "and the calls of a trap=$(with VALIDATOR TRACES)" "and components=$(with VALIDATOR PAUSE);WASM_COMPONENTS" "and components for WASI=$(with VALIDATOR PAUSE SERVICES MEMORIES);WASM_COMPONENTS" "and those without async=$(with VALIDATOR PAUSE SERVICES MEMORIES);WASM_COMPONENTS;WASM_NO_ASYNC" "and functions as C#=$v;WASM_COMPILED" "and the loader with signatures=$(with VALIDATOR LOADER);WASM_SIGNATURES" "tiny=$(with VALIDATOR SERVICES PAUSE STACKS LOADER PIECES)" "everything=WASM_SIGNATURES;SNAPSHOT"
  [ -z "${SHORT:-}" ] || set -- "$1" "$2" "${@: -2}"
fi
measure() { # TICKS, empty: the columns of size_of
  local dll ticks="${1%@*}" from=""; dll="$(mktemp -d "$BENCH/build/dll.XXXX")"; [[ "$1" != *@* ]] || from="${1#*@}"
  if [ -n "${2:-}" ]; then csc "$dll" -target:library "-out:$dll/WasmCore.dll" "${EMPTY:-$bench/programs/Empty.cs}"
  elif [ -n "$from" ]; then (project="$(cd "$from" && pwd)"; library "$dll" "$ticks"); else library "$dll" "$ticks"; fi
  # The program itself only knows these three, so the other lines share one empty program.
  { echo "-define:NONE;$(tr ';' '\n' <<< "$ticks" | grep -E 'WASI|LOADER|PAUSE|JOIN|SERVICES|SIGNATURES|SNAPSHOT|SAVED_START|TRACES|STACKS|COMPONENTS|LOWERED' | tr '\n' ';')"; echo "${MAIN:-$bench/programs/Size.cs}"; } > "$dll/main.rsp"
  size_of "$(il2cpp size "$dll" "@$dll/main.rsp" "$level")"
}
for LEVEL in ${LEVELS:-High}; do case $LEVEL in High) level=Experimental ;; Minimal) level=Minimal ;; *) level=$LEVEL ;; esac
for OPT in ${OPTS:--O3 -Os}; do
  export OPT
  echo "| ${ARCH:-x64}, $OPT, stripping $LEVEL | adds, zipped | of it metadata | machine code |"; echo "|---|---:|---:|---:|"
  for one in "$@"; do
    read -r code0 metadata0 zipped0 zipped_metadata0 <<< "$(measure "${one#*=}" empty)"
    read -r code metadata zipped zipped_metadata <<< "$(measure "${one#*=}")"
    [ -n "${zipped_metadata0:-}" ] && [ -n "${zipped_metadata:-}" ] || { echo "no number for ${one%%=*}, see above" >&2; exit 1; }
    printf "| %s | %d | %d | %d |\n" "${one%%=*}" $((zipped + zipped_metadata - zipped0 - zipped_metadata0)) $((zipped_metadata - zipped_metadata0)) $((code - code0))
  done
done
done
