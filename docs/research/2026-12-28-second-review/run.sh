#!/usr/bin/env bash
# run.sh NAME [ARGUMENTS]: builds the programs of the second review for .NET and runs one. Needs the SDK of .NET 10 and wasm-tools. TICKS: defines for the core, such as "WASM_NO_GC;WASM_NO_SIMD".
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; out="${TMPDIR:-/tmp}/second-review-out/$(echo "${TICKS-}" | sha256sum | cut -c1-8)"
mkdir -p "$out"; export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1 REVIEW="$here"
dotnet build "$here/r2.csproj" -c Release -v q -nologo -clp:NoSummary -o "$out" -p:Ticks="${TICKS-}" -p:BaseIntermediateOutputPath="$out/obj/" > "$out.log" 2>&1 || { grep -m 10 error "$out.log" >&2; exit 1; }
dotnet "$out/r2.dll" "$@"
