#!/usr/bin/env bash
# size.sh: what the first mark of samples/repairs/Repairs.cs and each more add to a game that has scripts, as IL2CPP code. ARCH and OPT as in bench/README.md, LEVEL: what Unity strips.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; export ARCH="${ARCH:-arm64}" OPT="${OPT:--Os}"; . "$here/../../bench/common.sh"
ticks="WASM_SIGNATURES;WASM_GUESTS"; out="$(mktemp -d "$BENCH/build/dll.XXXX")"; library "$out" "$ticks"
size() { # MARKS [UNMARKED]: bytes, and compressed
  python3 "$here/many.py" "$1" > "$out/Many$1.cs"
  { echo "-define:$ticks${2:+;$2}"; generator; echo "$here/Size.cs"; echo "$out/Many$1.cs"; [ -n "${2:-}" ] || echo "$here/../../samples/repairs/Repairs.cs"; } > "$out/size.rsp"
  size_of "$(il2cpp "repairs-size$1${2:-}" "$out" "@$out/size.rsp" "${LEVEL:-Experimental}")" | tail -1 | awk '{ print $1 + $2, $3 + $4 }'
}
one="$(size 1)"; bare="$(size 1 UNMARKED)"; many="$(size 1000)"; more="$(size 1000 UNMARKED)"
read -r a b c d e f g h <<< "$one $bare $many $more"
echo "the first mark: $((a - c)) bytes, $((b - d)) zipped"; echo "each more: $(((e - g - a + c) / 999)) bytes, $(((f - h - b + d) / 999)) zipped"
