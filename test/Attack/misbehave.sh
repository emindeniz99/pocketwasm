#!/usr/bin/env bash
# misbehave.sh: the hand-made modules, with .NET, or with il2cpp when APP names the folder that il2cpp.sh printed. The parts run side by side, and "steps" alone after them, because it measures time.
set -euo pipefail
. "$(dirname "$0")/common.sh"
if [ -n "${APP:-}" ]; then core=("$APP/app"); else core=(dotnet "${BIN:-$cache/bin/attack}/attack.dll"); fi
cd "$(dirname "${core[-1]}")"; out="$(mktemp -d "$work/misbehave.XXXX")"; code=0; pids=()
for part in hosts slow memory; do "${core[@]}" $part "$here/known.txt" > "$out/$part.txt" 2>&1 & pids+=($!); done
for p in "${pids[@]}"; do wait "$p" || code=1; done
"${core[@]}" steps "$here/known.txt" > "$out/steps.txt" 2>&1 || code=1
for part in hosts slow memory steps; do echo "== $part"; cut -c1-600 "$out/$part.txt"; done
exit $code
