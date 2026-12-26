#!/usr/bin/env bash
# run.sh [OUT] [SEED]: builds the converters, runs check.py against known.txt, a minute. RANDOM_ONES=1: also 6,000 components at random in four ways and 60,000 damaged ones, five minutes; these print kinds of differences and judge nothing, because each fault of known.txt shows there again.
# WASMTIME: wasmtime 52 or newer. Needs what the two build.sh of the converters need, wasm-tools 1.264, Python 3 and .NET 10.
set -uo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; mkdir -p "${1:-${TMPDIR:-/tmp}/attack-join}"; out="$(cd "${1:-${TMPDIR:-/tmp}/attack-join}" && pwd)"; seed="${2:-1}"; built="$("$here/build.sh")" || exit 1; code=0
python3 "$here/check.py" "$built" "$out" "$here/known.txt" || code=1
[ -n "${RANDOM_ONES:-}" ] || exit $code
python3 "$here/resources.py" "$out/resources-$seed" "$seed" 4000; python3 "$here/compare.py" "$built" "$out/resources-$seed" | cut -c1-300
python3 "$here/../AttackAround/scripts/values.py" "$out/values-$seed" "$seed" 2000 | tail -1; python3 "$here/compare.py" "$built" "$out/values-$seed" | cut -c1-300
mkdir -p "$out/base" "$out/damaged"; cp "$out"/cases/*.wasm "$out/base/"; for f in "$out"/resources-"$seed"/*50_*.wasm "$out"/values-"$seed"/*50.wasm; do cp "$f" "$out/base/"; done
cd "$out/damaged" || exit 1; for i in 1 2 3; do dotnet "$built/convert/bin/convert.dll" damage "$built/join.wasm" "$out/base" "$((seed * 10 + i))" 20000 > "$i.txt" & done; wait; cut -c1-260 1.txt 2.txt 3.txt
exit $code
