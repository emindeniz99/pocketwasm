#!/usr/bin/env bash
# size.sh: the table of ../../2026-12-27-one-way-for-scripts.md: what each of the two ways to run scripts adds to the game Main.cs, program and metadata, each zipped. ARCH: arm64 (without it) or x64. OPT: -Os. What it needs: bench/README.md. Nothing that it builds may be published.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; . "$here/../../../../bench/common.sh"; export ARCH="${ARCH:-arm64}" OPT="${OPT:--Os}"; "$bench/unity.sh" >&2; [ "$ARCH" = x64 ] || "$bench/arm64.sh" >&2
one() { # NONE, QUICK or HOST, and the level
  local ticks=NONE dll; [ "$1" != HOST ] || ticks="WASM_GUESTS;WASM_NO_GUEST_PLUGINS"; dll="$(mktemp -d "$BENCH/build/dll.XXXX")"; library "$dll" "$ticks"
  { echo "-define:$1;$ticks"; [ "$1" != HOST ] || generator; echo "$here/Main.cs"; [ "$1" != QUICK ] || printf '%s\n' "$here"/../published-quickjs/{QuickJs,IScripts}.cs "$project/tools/scripts/csharp/Utf8.cs"; } > "$dll/main.rsp"
  size_of "$(il2cpp two-ways "$dll" "@$dll/main.rsp" "$2")"
}
for level in Experimental Minimal; do
  out="$(mktemp -d "$BENCH/build/said.XXXX")"; for way in NONE QUICK HOST; do one $way $level > "$out/$way" & done; wait
  read -r _ _ z0 y0 < "$out/NONE"
  for way in QUICK HOST; do read -r _ _ z y < "$out/$way"; echo "$level $way: $((z + y - z0 - y0)) bytes, $((y - y0)) of it metadata"; done
done
