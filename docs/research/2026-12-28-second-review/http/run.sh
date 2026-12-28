#!/usr/bin/env bash
# run.sh a CASE | b [full]: a is WasiHttp with a transport of its own (urls empty spam noservers atonce handles held waits uri; empty needs curl and port 18765), b is one shared Module against a new one each (2 to 4 minutes). Both are the Tiny build; "b full" is the whole core. Needs the SDK of .NET 10 and wasm-tools.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; out="${TMPDIR:-/tmp}/second-review-out/http-$1"; mkdir -p "$out"
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
ticks="$(cat "$here/a/ticks.txt")"; [ "${2:-}" = full ] && ticks=
dotnet build "$here/$1/r2.csproj" -c Release -v q -nologo -clp:NoSummary -o "$out" -p:Ticks="$ticks" > "$out.log" 2>&1 || { grep -m 10 error "$out.log" >&2; exit 1; }
cd "$out"; for f in "$here/$1"/*.wat; do wasm-tools parse "$f" -o "$(basename "${f%.wat}").wasm"; done
if [ "$1" = a ]; then dotnet r2.dll "${@:2}"; else dotnet r2.dll; fi
