#!/usr/bin/env bash
# build.sh quickjs QUICKJS.wasm OUT.wasm [BRIDGE.c]: joins quickjs.c with the published quickjs.wasm of the npm package quickjs-wasi 3.11.0 (bench/modules.sh brings it). Nothing of QuickJS is compiled.
# build.sh lua OUT.wasm: Lua 5.5.1 from lua.org with lua.c.
# build.sh python OUT.wasm: CPython 3.15.3 with python.c, started: python/build.sh, some minutes the first time.
# Brings its tools and sources, each by its hash: tools.sh.
set -euo pipefail
[ "${1:-}" != python ] || exec "$(dirname "$0")/python/build.sh" "$2"
here="$(cd "$(dirname "$0")" && pwd)"; . "$here/tools.sh"; work="$(mktemp -d "${TMPDIR:-/tmp}/guests.XXXX")"
trap 'rm -r "$work"' EXIT
case "${1:-}" in
  quickjs)
    from="$2" out="$3"
    header="$tools/dl/quickjs-0.18.0.h"; [ -s "$header" ] || curl -sSfL --retry 4 -o "$header" https://raw.githubusercontent.com/quickjs-ng/quickjs/v0.18.0/quickjs.h
    echo "6d3879c856551653a1c64fabe52d6d07dc84e97bac3df45848df626702fc30de  $header" | sha256sum -c --quiet; cp "$header" "$work/quickjs.h"
    # A module that works in the memory and the table of another one, at places that join.mjs chooses.
    "$WASI/bin/clang" --target=wasm32-wasip1 -O2 -fPIC -shared -nostdlib -fvisibility=hidden -Wall -Wno-parentheses -Wno-unused-function -I "$work" -I "$here" "${4:-$here/quickjs.c}" -Wl,--allow-undefined,--strip-all,--no-entry -o "$work/bridge.wasm"
    node "$here/join.mjs" "$from" "$work/bridge.wasm" "$out" "$WASM_TOOLS" "$BINARYEN" "$work" ;;
  lua)
    out="$2"; files=(); for one in lapi lcode lctype ldebug ldo ldump lfunc lgc llex lmem lobject lopcodes lparser lstate lstring ltable ltm lundump lvm lzio lauxlib lbaselib lcorolib lmathlib lstrlib ltablib lutf8lib; do files+=("$LUA/$one.c"); done
    # Lua allows 200 calls of C inside of each other, which need more than the 64 KB that clang gives.
    # Lua leaves a function with longjmp when something fails; clang makes exceptions of WebAssembly 3.0 of it.
    "$WASI/bin/clang" --target=wasm32-wasip1 -mexec-model=reactor "${LUA_OPT:--O2}" -fvisibility=hidden -w -include "$here/lua-settings.h" -I "$LUA" -I "$here" -mllvm -wasm-enable-sjlj -mllvm -wasm-use-legacy-eh=false "${files[@]}" "$here/lua.c" -lsetjmp -Wl,--strip-all,-z,stack-size=524288 -o "$work/lua.wasm"
    # The same speed and 4 KB less to download.
    "$BINARYEN/wasm-opt" "$work/lua.wasm" -all --disable-compact-imports -O3 --strip-debug --strip-producers -o "$out"; "$WASM_TOOLS" validate --features=wasm2,exceptions "$out"
    echo "$out: $(wc -c < "$out") bytes" ;;
  *) sed -n '2,5s/^# //p' "$0"; exit 2 ;;
esac
