#!/usr/bin/env bash
# run.sh: the sample on .NET, or with IL2CPP=1 as a program of Unity's il2cpp (../../bench/README.md says what that needs). Needs rustc with the target wasm32-wasip1, clang with lld and the SDK of .NET 10.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; cache="${TESTS:-$HOME/.cache/csharp-wasm-core-tests}"; mkdir -p "$cache"; out="$(mktemp -d "$cache/files.XXXX")"; mkdir "$out/data"
rustc -C opt-level=s -C strip=symbols --target wasm32-wasip1 -o "$out/scores.wasm" "$here/scores.rs"; "$here/../../plugins/wasi/build.sh" "$out/wasi.wasm"; files="$here/../../plugins/files/files.wasm"
echo "scores.wasm: $(wc -c < "$out/scores.wasm") bytes, wasi.wasm: $(wc -c < "$out/wasi.wasm"), zipped $(gzip -9c "$out/wasi.wasm" | wc -c), files.wasm: $(wc -c < "$files"), zipped $(gzip -9c "$files" | wc -c)"
if [ -n "${IL2CPP:-}" ]; then
  . "$here/../../bench/common.sh"; "$bench/unity.sh" >&2; export OPT="${OPT:--O3}"
  dll="$(mktemp -d "$BENCH/build/dll.XXXX")"; library "$dll" ""; echo "$here/Program.cs" > "$dll/main.rsp"
  run "$(il2cpp files "$dll" "@$dll/main.rsp" Minimal)" "$out/scores.wasm" "$out/wasi.wasm" "$files" "$out/data"
else
  dotnet build "$here" -c Release -v q -nologo -clp:NoSummary -o "$out/program" > "$out/build.txt" || { grep -m 10 error "$out/build.txt" | sort -u; exit 1; }
  dotnet "$out/program/files.dll" "$out/scores.wasm" "$out/wasi.wasm" "$files" "$out/data"
fi
