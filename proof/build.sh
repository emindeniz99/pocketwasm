#!/usr/bin/env bash
# build.sh FOLDER: the core of Tiny by Unity's compiler, as il2cpp gets it, and its IL as JSON: FOLDER/tiny.json, and FOLDER/phone.json with the main loop of phones. SYMBOLS: other ones in place of Tiny's. What it needs: bench/README.md.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; mkdir -p "$1"; out="$(cd "$1" && pwd)"
. "$here/../bench/common.sh"; "$bench/unity.sh"
symbols="${SYMBOLS:-$(python3 "$project/unity/parts.py" tiny)}"
dotnet build "$here/dump" -c Release -v q -nologo -clp:"ErrorsOnly;NoSummary" -o "$BENCH/dump" > /dev/null
library "$out/tiny" "$symbols"; library "$out/phone" "$symbols;WASM_SECOND_SWITCH"
for one in tiny phone; do dotnet "$BENCH/dump/dump.dll" "$out/$one/WasmCore.dll" > "$out/$one.json"; done
