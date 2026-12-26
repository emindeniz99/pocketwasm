#!/usr/bin/env bash
# build.sh: puts bridge.wat as bytes into Bridge.cs. Needs wasm-tools.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"
bytes="$(${WASM_TOOLS:-wasm-tools} parse "$here/bridge.wat" | ${WASM_TOOLS:-wasm-tools} strip --all | base64 -w0)"
sed -i "s|const string Bytes = \".*\";|const string Bytes = \"$bytes\";|" "$here/Bridge.cs"
echo "${#bytes} characters"
