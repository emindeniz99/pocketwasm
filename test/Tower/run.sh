#!/usr/bin/env bash
# run.sh: do guests of guests reach the game too? Lua written in JavaScript (Fengari, from npm) runs in QuickJS, and a small Lisp in that Lua.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; cache="${TESTS:-$HOME/.cache/csharp-wasm-core-tests}"; mkdir -p "$cache"; out="$(mktemp -d "$cache/tower.XXXX")"
modules="$("$here/../../bench/modules.sh")"; lua="$cache/fengari-web-0.1.4.tgz"
[ -s "$lua" ] || { curl -sSfL --retry 4 -o "$out/part" https://registry.npmjs.org/fengari-web/-/fengari-web-0.1.4.tgz; mv "$out/part" "$lua"; }
echo "ad9dc3038acf2e2ca0d25ceebcb1607aea4e21892b7bf2b529cf54426f205fdb  $lua" | sha256sum -c --quiet; tar -xzf "$lua" -C "$out" package/dist/fengari-web.js
dotnet build "$here" -c Release -v q -nologo -clp:NoSummary "-p:Ticks=\"${TICKS:-}\"" -o "$out/program" > "$out/build.txt" || { grep -m 10 error "$out/build.txt" | sort -u; exit 1; }
dotnet "$out/program/tower.dll" "$modules/quickjs.wasm" "$out/package/dist/fengari-web.js" "$here/lisp.lua"
