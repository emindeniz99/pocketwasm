# core.sh FOLDER: copies the core into FOLDER with WASM_COMPILED on in each file, for a program that builds the core itself. A game sets the define instead.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; mkdir -p "$1"
for f in "$here"/../../src/WasmCore/*.cs; do { echo "#define WASM_COMPILED"; cat "$f"; } > "$1/$(basename "$f")"; done
