#!/usr/bin/env bash
# meta.sh FROM TO: random functions in five forms that must agree (gen.py), in the core, and the plain form in node against the core.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; work="${TMPDIR:-/tmp}/second-review-gen"; mkdir -p "$work"
for ((s = $1; s < $2; s++)); do
  [ -f "$work/$s-long.wasm" ] && continue
  python3 "$here/gen.py" "$s" "$work"
  for f in plain vars deep both long; do wasm-tools parse "$work/$s-$f.wat" -o "$work/$s-$f.wasm"; rm "$work/$s-$f.wat"; done
done
"$here/run.sh" meta "$work" "$1" "$2"
node "$here/meta.mjs" "$work" "$1" "$2"
