#!/usr/bin/env bash
# run.sh: the plugin for WASI with the official tests, and the C# functions below it. FILL=1: only fills a folder, and prints the arguments of the program.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; cache="${TESTS:-$HOME/.cache/csharp-wasm-core-tests}"; mkdir -p "$cache"
tests="$(python3 "$here/prepare.py")"; out="$(mktemp -d "$cache/wasi.XXXX")"; mkdir "$out/files"
"$here/../../plugins/wasi/build.sh" "$out/wasi.wasm"
arguments=("$tests" "$out/wasi.wasm" "$out/files" -known "$here/known.txt")
[ -z "${FILL:-}" ] || { echo "${arguments[*]}"; exit 0; }
dotnet build "$here" -c Release -v q -nologo -clp:NoSummary "-p:Ticks=\"${TICKS:-}\"" -o "$out/program" > "$out/build.txt" || { grep -m 10 error "$out/build.txt" | sort -u; exit 1; }
# A file of more than 1 GB is one that finds no room. The runtime must be told that the signal for it means nothing.
trap '' XFSZ; ulimit -f 1048576
dotnet "$out/program/wasi.dll" "${arguments[@]}"
