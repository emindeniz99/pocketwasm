#!/usr/bin/env bash
# shapes.sh: what the ways to hold objects of WebAssembly's garbage collection cost under IL2CPP: programs/Shapes.cs, for docs/objects.md.
set -euo pipefail
. "$(dirname "$0")/common.sh"
"$bench/unity.sh"; dll="$(mktemp -d "$BENCH/build/dll.XXXX")"
app="$(il2cpp shapes "$dll" "$bench/programs/Shapes.cs" Minimal)"
(cd "$app" && taskset -c "${CPU:-$(($(nproc) - 1))}" ./app)
