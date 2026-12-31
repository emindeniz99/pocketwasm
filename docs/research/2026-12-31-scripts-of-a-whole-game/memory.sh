#!/usr/bin/env bash
# memory.sh ENGINE.wasm...: Held.cs as a program that Unity's il2cpp makes for x64, for each engine in a process of its own. What it needs: bench/README.md.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; . "$here/../../../bench/common.sh"; "$bench/unity.sh" >&2
dll="$(mktemp -d "$BENCH/build/dll.XXXX")"; library "$dll" "$(python3 "$project/unity/parts.py" tiny);WASM_GUESTS"; app="$(il2cpp held "$dll" "$here/Held.cs" Minimal)"
for one in "$@"; do run "$app" "$(realpath "$one")"; done
