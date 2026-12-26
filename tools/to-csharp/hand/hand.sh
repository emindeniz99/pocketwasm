#!/usr/bin/env bash
# hand.sh: hand.wat and Hand.cs as il2cpp code for Linux. Needs what bench/README.md of the project says, and wabt.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; . "$here/../../../bench/common.sh"; "$bench/unity.sh" >&2
wat2wasm "$here/hand.wat" -o "$BENCH/hand.wasm"
dll="$(mktemp -d "$BENCH/build/dll.XXXX")"; library "$dll" ""
app="$(il2cpp hand "$dll" "$here/Hand.cs" Minimal)"; echo "$app" >&2
taskset -c 1 "$app/app" "$BENCH/hand.wasm"
