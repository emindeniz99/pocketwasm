#!/usr/bin/env bash
# own-files.sh: what files for one's own programs add to a game that runs programs already, zipped, for a game that uses System.IO itself and for one that does not: plugins/files/RealFolder.cs, and a class with [Guest] that has Save and Load. LEVELS: Minimal, High or both. What it needs and where it builds: README.md.
set -euo pipefail
. "$(dirname "$0")/common.sh"
export ARCH="${ARCH:-arm64}" OPT="${OPT:--Os}"; "$bench/unity.sh"; [ "$ARCH" = x64 ] || "$bench/arm64.sh"
out="$(mktemp -d "$BENCH/build/own-files.XXXX")"; generator > /dev/null
none="WASM_NO_SIMD;WASM_NO_RELAXED_SIMD;WASM_NO_EXCEPTIONS;WASM_NO_TAIL_CALLS;WASM_NO_FUNCTION_REFERENCES;WASM_NO_GC;WASM_NO_WASI;WASM_NO_LOADER;WASM_NO_JOIN;WASM_NO_PIECES;WASM_NO_MEMORIES;WASM_NO_TRACES;WASM_NO_FILES;WASM_NO_GUEST_SCRIPTS"
one() { # LEVEL DEFINES
  local dll ticks="$none"; dll="$(mktemp -d "$BENCH/build/dll.XXXX")"; [[ "$2" != *WASM_GUESTS* ]] || ticks+=";WASM_GUESTS"; if [[ "$2" == *SHORT* ]]; then { echo '#define NO_LISTS'; cat "$project/plugins/files/RealFolder.cs"; } > "$out/$1.$2.cs"; else cp "$project/plugins/files/RealFolder.cs" "$out/$1.$2.cs"; fi; library "$dll" "$ticks"
  { echo "-define:$2;$ticks"; [[ "$2" != *WASM_GUESTS* ]] || generator; echo "$bench/programs/OwnFiles.cs"; [[ "$2" != *REAL* ]] || echo "$out/$1.$2.cs"; } > "$dll/main.rsp"
  read -r _ _ zipped metadata <<< "$(size_of "$(il2cpp own-files "$dll" "@$dll/main.rsp" "$1")")"; echo $((zipped + metadata))
}
kinds=(NONE IO "REAL" "IO;REAL" "REAL;SHORT" "IO;REAL;SHORT" LIST "WASM_GUESTS" "IO;WASM_GUESTS" "GUEST;WASM_GUESTS" "IO;GUEST;WASM_GUESTS")
for level in ${LEVELS:-Minimal High}; do for what in "${kinds[@]}"; do while [ "$(jobs -rp | wc -l)" -ge 2 ]; do wait -n; done; one "$([ "$level" = High ] && echo Experimental || echo "$level")" "$what" > "$out/$level.$what" & done; done; wait
echo "| $ARCH, $OPT, bytes zipped | $(for level in ${LEVELS:-Minimal High}; do printf '%s | with System.IO already | ' "$level"; done)"; echo "|---|---:|---:|---:|---:|"
row() { # TEXT WHAT WITHOUT
  local line="| $1 |" level io; for level in ${LEVELS:-Minimal High}; do for io in "" "IO;"; do line+=" $(($(cat "$out/$level.$io$2") - $(cat "$out/$level.${io:+$io}$3" 2> /dev/null || cat "$out/$level.IO"))) |"; done; done; echo "$line"
}
row "RealFolder.cs" REAL NONE; row "RealFolder.cs with NO_LISTS" "REAL;SHORT" NONE; row "Save and Load in a class with [Guest]" "GUEST;WASM_GUESTS" WASM_GUESTS
for level in ${LEVELS:-Minimal High}; do echo "$level: System.IO for saves $(($(cat "$out/$level.IO") - $(cat "$out/$level.NONE"))), Directory.GetFiles $(($(cat "$out/$level.LIST") - $(cat "$out/$level.NONE")))"; done
