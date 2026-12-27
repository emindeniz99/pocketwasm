# pauses.sh NAME DEFINES: Pauses.cs with this core, as app-NAME. Its module is ../frame/game.kt, built as tools/lower/README.md shows; for a core with WASM_LOWERED translate it first.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; P="${P:-$here/../../../..}"; . "$P/bench/common.sh"; export OPT="${OPT:--O3}"
dll="$(mktemp -d "$BENCH/build/dll.XXXX")"; library "$dll" "$2"; main="$here/Pauses-$1.cs"; { case "$2" in *WASM_LOWERED*) echo '#define WASM_LOWERED';; esac; cat "$here/Pauses.cs"; } > "$main"
ln -sfn "$(il2cpp "pauses-$1" "$dll" "$main" Minimal)" "$here/app-$1"
