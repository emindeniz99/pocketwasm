#!/usr/bin/env bash
# run.sh: the sample on .NET, or with IL2CPP=1 as a program of Unity's il2cpp (../../bench/README.md says what that needs). Needs clang with lld and the SDK of .NET 10.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; cache="${TESTS:-$HOME/.cache/csharp-wasm-core-tests}"; mkdir -p "$cache"; out="$(mktemp -d "$cache/joins.XXXX")"
"$here/build.sh" "$out/tiny.wasm"; echo "tiny.wasm: $(wc -c < "$out/tiny.wasm") bytes"
if [ -n "${IL2CPP:-}" ]; then
  . "$here/../../bench/common.sh"; "$bench/unity.sh" >&2; export OPT="${OPT:--O3}"
  dll="$(mktemp -d "$BENCH/build/dll.XXXX")"; library "$dll" ""; echo "$here/Program.cs" > "$dll/main.rsp"
  run "$(il2cpp joins "$dll" "@$dll/main.rsp" Minimal)" "$out/tiny.wasm" 10
else
  dotnet build "$here" -c Release -v q -nologo -clp:NoSummary -o "$out/program" > "$out/build.txt" || { grep -m 10 error "$out/build.txt" | sort -u; exit 1; }
  dotnet "$out/program/joins.dll" "$out/tiny.wasm" 10
fi
