#!/usr/bin/env bash
# run.sh: the programs on .NET, or with IL2CPP=1 as a program of Unity's il2cpp (../../bench/README.md says what that needs). Needs the SDK of .NET 10 and Python 3.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; cache="${TESTS:-$HOME/.cache/csharp-wasm-core-tests}"; mkdir -p "$cache"; out="$(mktemp -d "$cache/ready.XXXX")"
mapfile -t files < <(python3 "$here/get.py" zstd markdown harfbuzz font rapier yoga oniguruma box2d webp recast); [ ${#files[@]} = 10 ] || exit 1
if [ -n "${IL2CPP:-}" ]; then
  . "$here/../../bench/common.sh"; "$bench/unity.sh" >&2; export OPT="${OPT:--O3}"
  dll="$(mktemp -d "$BENCH/build/dll.XXXX")"; library "$dll" ""; ls "$here"/*.cs > "$dll/main.rsp"
  run "$(il2cpp ready "$dll" "@$dll/main.rsp" Minimal)" "${files[@]}"
else
  dotnet build "$here" -c Release -v q -nologo -clp:NoSummary "-p:Ticks=\"${TICKS:-}\"" -o "$out/program" > "$out/build.txt" || { grep -m 10 error "$out/build.txt" | sort -u; exit 1; }
  dotnet "$out/program/ready.dll" "${files[@]}"
fi
