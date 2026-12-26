#!/usr/bin/env bash
# build.sh: puts bridge.wat, hold.wat and sides.wat as bytes into Bridge.cs and SideModules.cs. Needs wasm-tools.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"
put() { # WAT CS N: the Nth place for bytes in this file
  local bytes; bytes="$(${WASM_TOOLS:-wasm-tools} parse "$here/$1" | ${WASM_TOOLS:-wasm-tools} strip --all | base64 -w0)"
  python3 -I - "$here/$2" "$3" "$bytes" <<'P'
import re, sys
path, n, new = sys.argv[1], int(sys.argv[2]), sys.argv[3]
text = open(path, encoding="utf-8").read()
place = list(re.finditer(r'(const string Bytes =\s*")[^"]*(";)', text))[n - 1]
open(path, "w", encoding="utf-8", newline="\n").write(text[:place.start()] + place[1] + new + place[2] + text[place.end():])
P
  echo "$1 in $2: ${#bytes} characters"
}
put bridge.wat Bridge.cs 1; put hold.wat Bridge.cs 2; put sides.wat SideModules.cs 1
