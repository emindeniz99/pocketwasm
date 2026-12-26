#!/usr/bin/env bash
# stacks.sh: Stacks and paused calls that go on in any order: thousands of them against what each gives alone, misuse, limits, and the price of many. BIN: a program that build.sh made, or APP: one of il2cpp.sh.
set -euo pipefail
. "$(dirname "$0")/common.sh"; out="$(mktemp -d "$work/stacks.XXXX")"
for f in "$here"/programs/stacks/*.wat; do wasm-tools parse "$f" -o "$out/$(basename "$f" .wat).wasm"; done
if [ -n "${APP:-}" ]; then core=("$APP/app"); else core=(dotnet "${BIN:-$cache/bin/attack}/attack.dll"); fi
"${core[@]}" stacks "$out" "$here/known.txt"
