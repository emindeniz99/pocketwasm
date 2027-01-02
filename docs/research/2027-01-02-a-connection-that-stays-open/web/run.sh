#!/usr/bin/env bash
# run.sh: Web.cs with WebSockets.jslib in Playwright's Chromium, against ../server.mjs. It needs what bench/web.sh brings.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; . "$here/../../../../bench/common.sh"; "$bench/unity.sh"; "$bench/web.sh"
export WEB=js OPT=-O3 CHECKS=off LINK="--js-library $here/../WebSockets.jslib --js-library $here/frames.jslib"
work="$(mktemp -d "$BENCH/build/run.XXXX")"; trap 'kill "${server:-}" 2> /dev/null; rm -r "${work:?}"' EXIT
wasm-tools parse "$here/../door.wat" -o "$work/door.wasm"
node "$here/../server.mjs" > "$work/ports" & server=$!
until [ -s "$work/ports" ]; do sleep 0.1; done; read -ra ports < "$work/ports"
mkdir "$work/dll"; library "$work/dll" NONE
{ echo "-define:BROWSER"; echo "$here/Web.cs"; echo "$here/../WebSockets.cs"; } > "$work/run.rsp"
app="$(il2cpp web "$work/dll" "@$work/run.rsp" Minimal)"; cp "$work/door.wasm" "$app/Data/"
code=0; node "$here/page.mjs" "$app" "ws://127.0.0.1:${ports[2]}/game" || code=$?; rm -r "${app:?}"; exit $code
