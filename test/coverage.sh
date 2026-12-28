#!/usr/bin/env bash
# coverage.sh [-only TEXT]: which lines and branches of Tiny do the tests take? Tiny is the core with the parts that unity/Editor/WasmSettings.cs gives a game at first, and the component for Unity. A table by file. Some two minutes with 4 cores.
# The core is built once, and Coverage/Program.cs writes into it what says where it was. All tests of check.sh that can run with these parts run on that core, side by side: official and random modules, damaged ones, attacks, the loader, WASI, the Unity package in the editor and in a player.
# A condition with && and || is several branches, and a comparison that is stored or returned has to be both true and false. Ends with 1 when a place is not taken and Coverage/why.txt has no reason for it, when a reason there is not needed, or when a test fails.
# -only TEXT: the runs with TEXT in their name. TICKS: other parts. Needs what check.sh needs.
set -euo pipefail
case "${1:-}" in -only | "") ;; *) sed -n '2,/^set/s/^# \?//p' "$0" | sed '$d'; exit 2 ;; esac
here="$(cd "$(dirname "$0")" && pwd)"; command -v wasm-tools > /dev/null || export PATH="$PATH:$HOME/.cache/tools/cargo/bin"
exec python3 "$here/Coverage/coverage.py" "$@"
