#!/usr/bin/env bash
# remake.sh N: makes before/N out of source/ with the core and the tools of today. Only when a form got another name: docs/versions.md. The folders before it stay, for players have their files.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; core="$here/../.."; to="$here/before/$1"; export NODE_NO_WARNINGS=1
[ ! -e "$to" ] || { echo "before/$1 is there, and it is what players have: take the next number" >&2; exit 1; }
. "$core/plugins/guests/tools.sh"; mkdir -p "$to/modules" "$to/left"; out="$(mktemp -d)"
for f in plain vector outside inside; do "$WASM_TOOLS" parse "$here/source/$f.wat" -o "$to/modules/$f.wasm"; done
"$core/tools/lower/build.sh" "$out"; "$WASM_TOOLS" parse "$here/source/heap.wat" -o "$out/heap.wasm"; node "$out/lower.mjs" "$out/heap.wasm" "$to/modules/heap.wasm"
node "$core/tools/scripts/build.mjs" "$here/source/event.ts" --game "$here/source/game.d.ts" -o "$to/modules/event.wasm"
dotnet build "$here" -c Release -v q -nologo -clp:NoSummary -o "$out/bin"
cp -r "$to/modules" "$out/modules"; cp "$core/plugins/files/files.wasm" "$core"/plugins/guests/engines/*.wasm "$out/modules/"
dotnet "$out/bin/versions.dll" write "$to/left" "$out/modules"
# These need the very engine that wrote them.
for f in lua quickjs; do for i in 0 1; do [ ! -e "$to/left/$f.start.$i" ] || mv "$to/left/$f.start.$i" "$out/"; done; done
