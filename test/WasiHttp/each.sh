#!/usr/bin/env bash
# each.sh FOLDER: runs what run.sh made with the program APP, on .NET, Mono or as one of il2cpp. REAL=real: also with a server.
set -uo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; o="$1"; code=0; before="$here/before"; two="$o/wasi2http.wasm" three="$o/wasi2.wasm $o/wasi3.wasm $o/http3.wasm"
$APP rules || code=1
for one in fields request response; do $APP run fake "$o/http-$one.wasm" "$o/nothing.txt" $three || code=1; done
# The plugins of today in an app without answers in pieces. In the loop, those of before that in an app of today: they ask for whole answers.
[ ! -f "$o/asks2.wasm" ] || { $APP run before "$o/asks2.wasm" "$o/asks-before.txt" "$two" || code=1; $APP run before "$o/asks3.wasm" "$o/asks-before.txt" $three || code=1; }
for how in fake ${REAL:-}; do
  [ ! -f "$o/asks2.wasm" ] || { $APP run $how "$o/asks2.wasm" "$o/asks-before.txt" "$before/wasi2http.wasm" || code=1; $APP run $how "$o/asks3.wasm" "$o/asks-before.txt" "$o/wasi2.wasm" "$o/wasi3.wasm" "$before/http3.wasm" || code=1; }
  [ ! -f "$o/pieces2.wasm" ] || { $APP run $how "$o/pieces2.wasm" "$here/programs/rust/pieces.txt" "$two" || code=1; $APP run $how "$o/pieces3.wasm" "$here/programs/rust/pieces.txt" $three || code=1; }
  [ ! -f "$o/asks2.wasm" ] || { $APP run $how "$o/asks2.wasm" "$here/programs/rust/asks.txt" "$two" || code=1; $APP run $how "$o/asks3.wasm" "$here/programs/rust/asks.txt" $three || code=1; }
  [ ! -f "$o/asks-js.wasm" ] || $APP run $how "$o/asks-js.wasm" "$here/programs/js/asks.txt" "$two" || code=1
done
[ ! -f "$o/asks2.wasm" ] || { $APP damage "${COUNT:-300}" 1 "$o/asks2.wasm" "$two" || code=1; $APP damage "${COUNT:-300}" 2 "$o/asks3.wasm" $three || code=1; }
[ $code = 0 ] && echo "http: all right${NOT:+. NOT TRIED: $NOT}"
exit $code
