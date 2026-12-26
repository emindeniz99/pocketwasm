#!/usr/bin/env bash
# run.sh [NAME]: attacks on the file system of plugins, plugins/files with the class Services, against known.txt. NAME: only the tests with this in their name, and what each known fault says. CORE: another checkout. FUZZ="KINDS SEED ROUNDS": random programs beside a dictionary, as long as you like; Model.cs has the kinds.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; core="$(cd "${CORE:-$here/../..}" && pwd)"; export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
cache="${TESTS:-$HOME/.cache/csharp-wasm-core-tests}"; mkdir -p "$cache"; out="$(mktemp -d "$cache/attackfiles.XXXX")"; mkdir "$out/files"
dotnet build "$here" -c Release -v q -nologo -clp:NoSummary "-p:Core=$core" -o "$out/program" > "$out/build.txt" || { grep -m 10 error "$out/build.txt" | sort -u >&2; exit 1; }
files="$core/plugins/files/files.wasm"
[ -z "${FUZZ:-}" ] || { dotnet "$out/program/files.dll" "$files" fuzz $FUZZ; exit; }
dotnet "$out/program/files.dll" "$files" tests "$out/files" "$here/known.txt" "$@"
