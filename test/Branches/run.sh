#!/usr/bin/env bash
# run.sh: the branches of the core that no other test takes, one by one: test/coverage.sh finds them. TICKS: the parts. FILL=1: only makes the modules and prints their folder. Needs wasm-tools.
# "memory" runs alone with a heap that ends at 512 MB, so that .NET says that it has no more.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; cache="${TESTS:-$HOME/.cache/csharp-wasm-core-tests}"; mkdir -p "$cache"; out="$(mktemp -d "$cache/branches.XXXX")"
command -v wasm-tools > /dev/null || PATH="$PATH:$HOME/.cache/tools/cargo/bin"
for f in "$here"/*.wat; do wasm-tools parse "$f" -o "$out/$(basename "$f" .wat).wasm"; done
[ -z "${FILL:-}" ] || { echo "$out"; exit; }
dotnet build "$here" -c Release -v q -nologo -clp:NoSummary "-p:Ticks=\"${TICKS:-}\"" -o "$out/program" > "$out/build.txt" || { grep -m 10 error "$out/build.txt" | sort -u; exit 1; }
DOTNET_GCHeapHardLimit=0x20000000 dotnet "$out/program/branches.dll" "$out" memory
dotnet "$out/program/branches.dll" "$out"
