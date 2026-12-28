#!/usr/bin/env bash
# run.sh CASE: the programs about saved files (full, left, busy, shared, twice, crash, dirs, round; objects with TICKS=WASM_NO_GC). Needs the SDK of .NET 10 and wasm-tools.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; out="${TMPDIR:-/tmp}/second-review-out/disk-$(echo "${TICKS-}" | sha256sum | cut -c1-8)"
mkdir -p "$out/wasm"; export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1 REVIEW="$out/wasm"
for f in "$here"/*.wat; do wasm-tools parse "$f" -o "$out/wasm/$(basename "${f%.wat}").wasm"; done
dotnet build "$here/disk.csproj" -c Release -v q -nologo -clp:NoSummary -o "$out" -p:Ticks="${TICKS-}" -p:BaseIntermediateOutputPath="$out/obj/" > "$out.log" 2>&1 || { grep -m 10 error "$out.log" >&2; exit 1; }
dotnet "$out/r2.dll" "$@"
