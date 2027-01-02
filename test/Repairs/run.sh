#!/usr/bin/env bash
# run.sh: samples/repairs/Repairs.cs with the game and the script of docs/repairs.md, and each way to go wrong. FILL=1: only fills the folder for test/il2cpp.sh. MANY: so many marked functions more.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; core="$here/../.."; cache="${TESTS:-$HOME/.cache/pocketwasm-tests}"; mkdir -p "$cache"; out="$(mktemp -d "$cache/repairs.XXXX")"
awk '$0 == "```csharp Shop.cs" { on = 1; next } /^```/ { on = 0 } on' "$core/docs/repairs.md" > "$out/Shop.cs"; awk '$0 == "```ts" { on = 1; next } /^```/ { on = 0 } on' "$core/docs/repairs.md" | node -p 'require("module").stripTypeScriptTypes(require("fs").readFileSync(0, "utf8"))' > "$out/page.js"
python3 "$here/many.py" "${MANY:-3}" > "$out/Many.cs"; cp "$core"/plugins/guests/engines/{quickjs,lua}.wasm "$out/"; "${WASM_TOOLS:-wasm-tools}" parse "$here/fixes.wat" -o "$out/fixes.wasm"
[ -z "${FILL:-}" ] || { echo "$out"; exit; }
dotnet build "$here" "-p:Made=$out" -c Release -v q -nologo -clp:NoSummary -o "$out/program" > "$out/build.txt" || { grep -m 10 error "$out/build.txt" | sort -u >&2; exit 1; }
dotnet "$out/program/repairs.dll" "$out" "$@"
