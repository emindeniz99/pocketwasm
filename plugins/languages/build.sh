#!/usr/bin/env bash
# build.sh: puts bridge.wat and sides.wat as bytes into Bridge.cs and SideModules.cs. Needs wasm-tools.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"
put() { # WAT CS
  local bytes; bytes="$(${WASM_TOOLS:-wasm-tools} parse "$here/$1" | ${WASM_TOOLS:-wasm-tools} strip --all | base64 -w0)"
  sed -i "s|const string Bytes = \".*\";|const string Bytes = \"$bytes\";|" "$here/$2"; echo "$2: ${#bytes} characters"
}
put bridge.wat Bridge.cs; put sides.wat SideModules.cs
