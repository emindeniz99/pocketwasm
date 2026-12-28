#!/usr/bin/env bash
# run.sh [2.0|3.0|own|lime1|PROPOSAL] [ARGUMENTS]: the official tests with .NET, those of the folder own, or those that a proposal adds: custom-page-sizes, and with TICKS=WASM_PROPOSALS compact-import-section and wide-arithmetic, with TICKS=WASM_ATOMICS threads. TICKS: defines, such as "WASM_NO_VALIDATOR WASM_NO_TAIL_CALLS". ARGUMENTS: -v or -table for a line about each file, names of files.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; cache="${TESTS:-$HOME/.cache/csharp-wasm-core-tests}"; ticks="${TICKS:-}"
version=3.0; case "${1:-}" in 2.0|3.0|own|lime1|custom-page-sizes|compact-import-section|wide-arithmetic|threads) version=$1; shift ;; esac
python3 "$here/prepare.py" "$version"
out="${WASM_OBJ:-$cache}/bin/spec-$(echo "$ticks" | sha256sum | cut -c1-10)"
mkdir -p "$out"; dotnet build "$here" -c Release -v q -nologo -clp:NoSummary "-p:Ticks=\"${ticks// /;}\"" -o "$out" > "$out.txt" || { grep -m 10 error "$out.txt" | sort -u; exit 1; }
dotnet "$out/spec.dll" "$cache/tests-$version" -known "$here/known.txt" "$@"
