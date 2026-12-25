#!/usr/bin/env bash
# run.sh [2.0|3.0|own] [ARGUMENTS]: the official tests with .NET, or those of the folder own. TICKS: the parts of the core, such as "WASM_SIMD WASM_TAIL_CALLS". ARGUMENTS: -v or -table for a line about each file, names of files.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; cache="${TESTS:-$HOME/.cache/csharp-wasm-core-tests}"; ticks="${TICKS:-}"
version=3.0; case "${1:-}" in 2.0|3.0|own) version=$1; shift ;; esac
python3 "$here/prepare.py" "$version"
out="$cache/bin/spec-${ticks// /-}"
dotnet build "$here" -c Release -v q -nologo -clp:NoSummary "-p:Ticks=\"${ticks// /;}\"" -o "$out" > "$cache/build.txt" || { grep -m 10 error "$cache/build.txt" | sort -u; exit 1; }
dotnet "$out/spec.dll" "$cache/tests-$version" -known "$here/known.txt" "$@"
