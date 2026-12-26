#!/usr/bin/env bash
# run.sh [FILE...]: the official tests of 3.0 and of three proposals, each module translated by tools/lower, on a core that has none of these parts. known.txt says which may fail, and why.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; cache="${TESTS:-$HOME/.cache/csharp-wasm-core-tests}"; mkdir -p "$cache/lower"
command -v wasm-tools > /dev/null || export PATH="$PATH:$HOME/.cache/tools/cargo/bin"
cargo build -q --release --locked --target-dir "$cache/lower/tool" --manifest-path "$here/../../tools/lower/Cargo.toml"; lower="$cache/lower/tool/release/lower"
out="$(mktemp -d "$cache/lower/run.XXXX")"; ticks="WASM_LOWERED;WASM_NO_SIMD;WASM_NO_RELAXED_SIMD;WASM_NO_EXCEPTIONS;WASM_NO_TAIL_CALLS;WASM_NO_FUNCTION_REFERENCES;WASM_NO_GC;WASM_NO_MEMORIES"
dotnet build "$here/../Spec" -c Release -v q -nologo -clp:NoSummary "-p:Ticks=\"$ticks\"" -o "$cache/bin/spec-lowered" > "$out/build.txt" || { grep -m 10 error "$out/build.txt" | sort -u; exit 1; }
code=0; versions="3.0 wide-arithmetic custom-page-sizes compact-import-section"; [ $# -eq 0 ] || versions=3.0
for version in $versions; do
  python3 "$here/../Spec/prepare.py" "$version"
  python3 "$here/prepare.py" "$lower" "$cache/tests-$version" "$out/lowered-$version" "$@" > "$out/$version.txt" || { cat "$out/$version.txt"; code=1; }
  dotnet "$cache/bin/spec-lowered/spec.dll" "$out/lowered-$version" -lowered -known "$here/known.txt" "$@" || code=1
done
exit $code
