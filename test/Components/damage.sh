#!/usr/bin/env bash
# damage.sh [COUNT] [SEED]: COUNT damaged components for each of four processes, then the check's verdict on 3,000 of them against that of wasm-tools. FOLDER with what differs is printed.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; cache="${TESTS:-$HOME/.cache/csharp-wasm-core-tests}"; count="${1:-20000}"; seed="${2:-1}"
"$here/run.sh" binary_binary > /dev/null; tests="$cache/components"; out="$(mktemp -d "$cache/damage-components.XXXX")"
pids=(); for k in 1 2 3 4; do dotnet "$cache/bin/components-/components.dll" damage "$tests" "$count" $((seed * 10 + k)) & pids+=($!); done
code=0; for p in "${pids[@]}"; do wait "$p" || code=1; done
dotnet "$cache/bin/components-/components.dll" damage "$tests" 3000 "$seed" "$out" > /dev/null || code=1
python3 -I "$here/compare.py" "$out" || code=1
exit $code
