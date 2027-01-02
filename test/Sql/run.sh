#!/usr/bin/env bash
# run.sh: the class of docs/sql.md as it stands there, over the SQLite of samples/sqlite, asked by a script. Seconds.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; core="$here/../.."; cache="${TESTS:-$HOME/.cache/pocketwasm-tests}"; mkdir -p "$cache"; out="$(mktemp -d "$cache/sql.XXXX")"
sqlite="$(python3 "$core/samples/ready/get.py" sqlite)"
awk '/^```csharp Database.cs/ { on = 1; next } /^```/ { on = 0 } on' "$core/docs/sql.md" > "$out/Database.cs"; awk '/^```ts/ { on = 1; next } /^```/ { on = 0 } on' "$core/docs/sql.md" | node -p 'require("module").stripTypeScriptTypes(require("fs").readFileSync(0, "utf8"))' > "$out/page.js"
dotnet build "$here" "-p:Page=$out/Database.cs" -c Release -v q -nologo -clp:NoSummary -o "$out/bin" > "$out/build.txt" || { grep -m 10 error "$out/build.txt" | sort -u >&2; exit 1; }
dotnet "$out/bin/sql.dll" "$core/plugins/guests/engines/quickjs.wasm" "$sqlite" "$out/page.js"
