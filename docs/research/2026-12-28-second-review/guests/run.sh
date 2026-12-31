#!/usr/bin/env bash
# run.sh a|c ARGUMENTS: the programs about src/PocketWasm.Guests. a: script FILE.wat [use], plug SEED COUNT, ask, fuzz base.wat SEED COUNT. c, with the real QuickJS: replay, objects, js. Needs the SDK of .NET 10 and wasm-tools.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; out="${TMPDIR:-/tmp}/second-review-out/guests-$1"
mkdir -p "$out"; export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1 CORE="$here/../../../.."
dotnet build "$here/$1/$1.csproj" -c Release -v q -nologo -clp:NoSummary -o "$out" > "$out.log" 2>&1 || { grep -m 10 error "$out.log" >&2; exit 1; }
cd "$here/$1"; dotnet "$out/$1.dll" "${@:2}"
