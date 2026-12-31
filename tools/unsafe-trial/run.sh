#!/usr/bin/env bash
# run.sh [speed|loops|tests]: what pointers in place of arrays bring to the main loop. It makes a copy of the project in $BENCH/unsafe, writes the pointers into it (pointers.py), and leaves the core alone.
# speed: all programs of bench/speed.sh: safe with one block of memory, safe with pieces, pointers, wasm3 in C. loops: three loops from instruction to instruction (Threaded.cs), as il2cpp code; OPT=-O0 shows what happens when clang makes no jump of the last call.
# tests: the official tests with pointers on .NET, and a test for each check (checks.py).
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; . "$here/../../bench/common.sh"; "$bench/unity.sh" >&2
copy="$BENCH/unsafe"; rm -rf "$copy"; mkdir -p "$copy/src/PocketWasm"
for d in bench test; do cp -r "$project/$d" "$copy/$d"; done; find "$copy" -name obj -prune -exec rm -rf {} +
python3 "$here/pointers.py" "$project/src/PocketWasm" "$copy/src/PocketWasm"
sed 's#<LangVersion>9.0</LangVersion>#&<AllowUnsafeBlocks>true</AllowUnsafeBlocks>#' "$project/src/PocketWasm/PocketWasm.csproj" > "$copy/src/PocketWasm/PocketWasm.csproj"
sed -i 's/-langversion:9.0/-langversion:9.0 -unsafe/' "$copy/bench/common.sh"
case "${1:-speed}" in
  speed)
    # NAME=FOLDER+TICKS: a checkout with other parts.
    python3 - "$copy/bench/speed.sh" <<'PY'
import sys
t = open(sys.argv[1]).read(); i = t.index("    *=*) adaptor"); j = t.index("\n", i)
open(sys.argv[1], "w").write(t[:i] + '    *=*) folder="${one#*=}"; ticks=""; case "$folder" in *+*) ticks="${folder#*+}"; folder="${folder%+*}" ;; esac; adaptor="$bench/programs/Ours.cs"; (project="$(cd "$folder" && pwd)"; library "$dll" "$ticks") ;;' + t[j:])
PY
    ORDERS="${ORDERS:-2}" "$copy/bench/speed.sh" "safe=$project+WASM_NO_PIECES" "pieces=$project" "pointers=$copy+WASM_NO_PIECES" wasm3 ;;
  loops)
    cp "$here/Threaded.cs" "$copy/src/PocketWasm/"; . "$copy/bench/common.sh"; export OPT="${OPT:--O3}"
    dll="$(mktemp -d "$BENCH/build/dll.XXXX")"; library "$dll" WASM_NO_PIECES; app="$(il2cpp unsafe-loops "$dll" "$here/Program.cs" Minimal)"
    taskset -c "$(($(nproc) - 1))" "$app/app" "$("$bench/modules.sh")/plain.wasm" ;;
  tests)
    for v in 2.0 3.0 own; do TICKS="WASM_NO_PIECES WASM_UNSAFE" "$copy/test/Spec/run.sh" "$v" | tail -1; done
    python3 "$here/checks.py" "$copy" ;;
esac
