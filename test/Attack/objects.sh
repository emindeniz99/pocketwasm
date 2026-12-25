#!/usr/bin/env bash
# objects.sh: garbage collection and typed references by hand. BIN: a program that build.sh made with TICKS that have WASM_GC, or APP: one of il2cpp.sh.
set -euo pipefail
. "$(dirname "$0")/common.sh"; out="$(mktemp -d "$work/objects.XXXX")"
for f in "$here"/programs/objects/*.wat; do wasm-tools parse "$f" -o "$out/$(basename "$f" .wat).wasm"; done
if [ -n "${APP:-}" ]; then "$APP/app" objects "$out" "$here/known.txt"; else dotnet "$BIN/attack.dll" objects "$out" "$here/known.txt"; fi
