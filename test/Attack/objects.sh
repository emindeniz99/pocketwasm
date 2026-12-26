#!/usr/bin/env bash
# objects.sh: garbage collection and typed references by hand. BIN: the folder that build.sh printed, or APP: that of il2cpp.sh.
set -euo pipefail
. "$(dirname "$0")/common.sh"; out="$(mktemp -d "$work/objects.XXXX")"
for f in "$here"/programs/objects/*.wat; do wasm-tools parse "$f" -o "$out/$(basename "$f" .wat).wasm"; done
if [ -n "${APP:-}" ]; then "$APP/app" objects "$out" "$here/known.txt"; else dotnet "${BIN:-$cache/bin/attack}/attack.dll" objects "$out" "$here/known.txt"; fi
