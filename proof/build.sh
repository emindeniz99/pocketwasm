#!/usr/bin/env bash
# build.sh FOLDER: the core of Tiny by Unity's compiler, as il2cpp gets it, and its IL as JSON: FOLDER/tiny.json, and FOLDER/phone.json with the main loop of phones. SYMBOLS: other ones in place of Tiny's. FROM: another folder with src/PocketWasm, for plant.py. ONLY: tiny or phone. What it needs: bench/README.md.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; mkdir -p "$1"; out="$(cd "$1" && pwd)"
. "$here/../bench/common.sh"; "$bench/unity.sh"
symbols="${SYMBOLS:-$(python3 "$project/unity/parts.py" tiny)}"
[ -z "${FROM:-}" ] || project="$FROM"
dotnet build "$here/dump" -c Release -v q -nologo -clp:"ErrorsOnly;NoSummary" -o "$BENCH/dump" > /dev/null
for one in ${ONLY:-tiny phone}; do library "$out/$one" "$symbols$([ $one = tiny ] || echo ";WASM_SECOND_SWITCH")"; dotnet "$BENCH/dump/dump.dll" "$out/$one/PocketWasm.dll" > "$out/$one.json"; done
