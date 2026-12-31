#!/usr/bin/env bash
# zone.sh: the bytes of the time zone in an IL2CPP program for ARM64 with Android's -Os, zipped, and what the program says. Needs what bench/size.sh needs.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; export ARCH="${ARCH:-arm64}" OPT="${OPT:--Os}"
. "$here/../../../bench/common.sh"; dll="$(mktemp -d "$BENCH/build/dll.XXXX")"
# The functions of bench want a library beside the program: one with nothing in it.
csc "$dll" -target:library "-out:$dll/PocketWasm.dll" "$bench/programs/Empty.cs"
for level in Minimal Experimental; do
  for with in NONE NOW OFFSET "NOW;OFFSET"; do
    { echo "-define:$with"; echo "$here/Zone.cs"; } > "$dll/main.rsp"; out="$(il2cpp zone "$dll" "@$dll/main.rsp" "$level")"
    read -r _ _ code metadata <<< "$(size_of "$out")"
    echo "$level, $with: $((code + metadata)) bytes zipped, says $(TZ=America/New_York run "$out" 2>&1 | tr '\n' ' ')"
  done
done
