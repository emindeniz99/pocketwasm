#!/usr/bin/env bash
# components.sh COMP_FOLDER [SEED]: components at random, here and in wasmtime (WASMTIME, 52 or newer) or wasm-tools, side by side, about three minutes. COMP_FOLDER is what build.sh prints. Prints each kind of difference with its shortest example.
# both: commands for streams, futures, sets and tasks of two instances. threads: four threads of one task. values: values, texts and lists with places and lengths that lie, and a realloc that lies. names: imports and exports with odd names.
set -uo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; bin="$1"; seed="${2:-1}"; dll="$bin/comp/bin/comp.dll"; out="$(mktemp -d "$bin/compare.XXXX")"; code=0
for name in both threads; do
  { dotnet "$dll" async "$bin/components" "$name" "$out/$name.wast" "$seed" 400 | tail -1; python3 "$here/scripts/wasmtime.py" "$out/$name.wast" 500; } > "$out/$name.txt" 2>&1 &
done
{ python3 "$here/scripts/values.py" "$out/values" "$seed" 1500; python3 "$here/scripts/compare.py" "$dll" "$out/values"; } > "$out/values.txt" 2>&1 &
python3 "$here/scripts/names.py" "$dll" "$out/names" "$seed" 3000 > "$out/names.txt" 2>&1 &
wait; for name in both threads values names; do echo "== $name"; cut -c1-500 "$out/$name.txt"; done
