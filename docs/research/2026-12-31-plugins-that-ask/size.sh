#!/usr/bin/env bash
# size.sh BEFORE NOW [LEVELS]: what Tiny adds with the core of two checkouts, ARM64 with -Os, each at four alignments. One more instruction in the front moves the zipped size by up to 450 bytes, up or down, so a single build says little about some hundred bytes.
# Needs what bench/size.sh needs. Prints each build, and the mean of each four.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; core="$here/../../.."; before="$(cd "$1" && pwd)"; now="$(cd "$2" && pwd)"; work="$(mktemp -d)"; trap 'rm -rf "$work"' EXIT
# The parts of Tiny, as bench/size.sh has them.
ticks="WASM_NO_SIMD;WASM_NO_RELAXED_SIMD;WASM_NO_EXCEPTIONS;WASM_NO_TAIL_CALLS;WASM_NO_FUNCTION_REFERENCES;WASM_NO_GC;WASM_NO_WASI;WASM_NO_JOIN;WASM_NO_MEMORIES;WASM_NO_SNAPSHOTS"; lines=()
for which in before now; do for more in 0 1 3 8; do
  to="$work/$which$more"; mkdir "$to"; cp -r "${!which}/src" "$to/"; find "$to" \( -name obj -o -name bin \) -prune -exec rm -rf {} +
  python3 - "$to/src/PocketWasm/Imports.cs" "$more" <<'P'
import sys
file, more = sys.argv[1], int(sys.argv[2]); text = open(file).read(); at = "            made = true;\n"; assert at in text
line = lambda i: "            if (wanted.Min == %d) store.Spend(%d);\n" % (987654 + i * 7919, 13 + i)
open(file, "w").write(text.replace(at, at + "".join(map(line, range(more))), 1))
P
  lines+=("$which$more=$ticks@$to"); done; done
for level in ${3:-High Minimal}; do LEVELS=$level OPTS=-Os ARCH=arm64 "$core/bench/size.sh" "${lines[@]}" | tee "$work/said" | tail -8
  awk -F'|' -v level="$level" '/before[0-9]/ { b += $3 } /now[0-9]/ { n += $3 } END { printf "%s: %d bytes more, zipped, the mean of four\n", level, (n - b) / 4 }' "$work/said"; done
