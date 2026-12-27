#!/usr/bin/env bash
# run.sh: the sample on .NET, or with IL2CPP=1 as a program of Unity's il2cpp (../../bench/README.md says what that needs). Needs the SDK of .NET 10 and clang with lld; the part with a file also wasi-sdk.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; cache="${TESTS:-$HOME/.cache/csharp-wasm-core-tests}"; mkdir -p "$cache"; out="$(mktemp -d "$cache/sqlite.XXXX")"
sqlite="$(python3 "$here/../ready/get.py" sqlite)"; "$here/../../plugins/wasi/build.sh" "$out/wasi.wasm"; files="$here/../../plugins/files/files.wasm"
ours="$out/sqlite.wasm"; code=0; "$here/build.sh" "$ours" || code=$?; [ $code = 0 ] || { [ $code = 3 ] || exit 1; echo "NOT TRIED: a database in a file, which needs wasi-sdk"; ours=none; }
if [ -n "${IL2CPP:-}" ]; then
  . "$here/../../bench/common.sh"; "$bench/unity.sh" >&2; export OPT="${OPT:--O3}"
  dll="$(mktemp -d "$BENCH/build/dll.XXXX")"; library "$dll" ""; printf '%s\n' "$here/Program.cs" "$here/Sqlite.cs" "$here/../ready/Emscripten.cs" > "$dll/main.rsp"
  run "$(il2cpp sqlite "$dll" "@$dll/main.rsp" Minimal)" "$sqlite" "$ours" "$out/wasi.wasm" "$files" "$out/data"
else
  dotnet build "$here" -c Release -v q -nologo -clp:NoSummary "-p:Ticks=\"${TICKS:-}\"" -o "$out/program" > "$out/build.txt" || { grep -m 10 error "$out/build.txt" | sort -u; exit 1; }
  dotnet "$out/program/sqlite.dll" "$sqlite" "$ours" "$out/wasi.wasm" "$files" "$out/data"
fi
