#!/usr/bin/env bash
# build.sh quickjs OUT.wasm [BRIDGE.c]: QuickJS-ng 0.19.0 as its makers publish it, and quickjs.c, our half.
# build.sh quickjs-fast OUT.wasm [BRIDGE.c]: the same with quickjs.patch, two changes in QuickJS itself. Scripts take 18 % less time.
# build.sh lua OUT.wasm: Lua 5.5.1 from lua.org with lua.patch, which gives a number that is none the same text on each device, and lua.c.
# build.sh python OUT.wasm: CPython 3.15.3 with python.c, started: python/build.sh, some minutes the first time.
# Brings its tools and sources, each by its hash: tools.sh.
set -euo pipefail
[ "${1:-}" != python ] || exec "$(dirname "$0")/python/build.sh" "$2"
here="$(cd "$(dirname "$0")" && pwd)"; . "$here/tools.sh"; work="$(mktemp -d "${TMPDIR:-/tmp}/guests.XXXX")"
trap 'rm -r "$work"' EXIT
case "${1:-}" in
  quickjs | quickjs-fast)
    out="$2"; cp "$QUICKJS"/*.[ch] "$work/"; name="the original"
    [ "$1" = quickjs ] || { patch -s -p1 -F0 -d "$work" < "$here/quickjs.patch"; name="fast: changed by quickjs.patch"; }
    # Without NDEBUG QuickJS checks itself at each step, for who works on it. -Os with this limit for inlining takes the steps of -O2 and has 9 KB less, zipped; a higher limit gives 25 KB more for one step in a hundred. Scripts can go 228,000 bytes deep.
    "$WASI/bin/clang" --target=wasm32-wasip1 -mexec-model=reactor -Os -mllvm -inline-threshold=75 -DNDEBUG -D_GNU_SOURCE "-DENGINE=\"$name\"" -fvisibility=hidden -w -include "$here/quickjs-settings.h" -I "$work" -I "$here" "$work"/{quickjs,dtoa,libregexp,libunicode}.c "${3:-$here/quickjs.c}" -Wl,--strip-all,-z,stack-size=1048576 -o "$work/one.wasm"
    # The same code in fewer bytes. Of wasm-opt's ways to make it faster --rse alone does, by half a step in a hundred; its levels -O1 to -O4 make it slower here.
    "$BINARYEN/wasm-opt" "$work/one.wasm" --duplicate-function-elimination --rse --vacuum --coalesce-locals --reorder-locals --memory-packing --strip-producers --enable-bulk-memory --enable-sign-ext --enable-mutable-globals --enable-nontrapping-float-to-int --enable-multivalue --enable-reference-types -o "$out"
    echo "$out: $(wc -c < "$out") bytes" ;;
  lua)
    out="$2"; cp "$LUA"/*.[ch] "$work/"; patch -s -p1 -F0 -d "$work" < "$here/lua.patch"
    files=(); for one in lapi lcode lctype ldebug ldo ldump lfunc lgc llex lmem lobject lopcodes lparser lstate lstring ltable ltm lundump lvm lzio lauxlib lbaselib lcorolib lmathlib lstrlib ltablib lutf8lib; do files+=("$work/$one.c"); done
    # Lua allows 200 calls of C inside of each other, which need more than the 64 KB that clang gives.
    # Lua leaves a function with longjmp when something fails; clang makes exceptions of WebAssembly 3.0 of it.
    "$WASI/bin/clang" --target=wasm32-wasip1 -mexec-model=reactor "${LUA_OPT:--O2}" -fvisibility=hidden -w -include "$here/lua-settings.h" -I "$work" -I "$here" -mllvm -wasm-enable-sjlj -mllvm -wasm-use-legacy-eh=false "${files[@]}" "$here/lua.c" -lsetjmp -Wl,--strip-all,-z,stack-size=524288 -o "$work/lua.wasm"
    # The same speed and 4 KB less to download.
    "$BINARYEN/wasm-opt" "$work/lua.wasm" -all --disable-compact-imports -O3 --strip-debug --strip-producers -o "$work/small.wasm"
    # And tools/lower makes ordinary code of the exceptions, for a new project has not that part of the core. The file gets 4 KB larger, a game without the part 8 KB smaller, and scripts are as fast.
    "$here/../../tools/lower/build.sh" "$work/lower" >&2; node "$work/lower/lower.mjs" "$work/small.wasm" "$out" >&2; "$WASM_TOOLS" validate --features=wasm2 "$out"
    echo "$out: $(wc -c < "$out") bytes" ;;
  *) sed -n '2,6s/^# //p' "$0"; exit 2 ;;
esac
