#!/usr/bin/env bash
# run.sh FOLDER: engines for scripts as IL2CPP code on one core, best with nothing else running. FOLDER has their files, as the scripts beside this one make them. TIMES: 3. ONLY: a part of the names. OPT: -O3. WEB=wasm: in Chromium, as a game for WebGL, after bench/web.sh.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; . "$here/../../../../bench/common.sh"; "$bench/unity.sh"; export OPT="${OPT:--O3}"; from="$(cd "$1" && pwd)"
work="$(mktemp -d "$BENCH/engines.XXXX")"; mkdir "$work/none"; "$project/plugins/wasi/build.sh" "$work/wasi.wasm" > /dev/null; library "$work" ""; app="$(il2cpp engines "$work" "$here/Engines.cs" Minimal)"
{ echo -n "const GAMES = "; cat "$bench/programs/games.js" "$here/driver.js"; } > "$work/games.js"
one() { [[ "$1" == *"${ONLY:-}"* && -f "$2" ]] || return 0; for i in $(seq "${TIMES:-3}"); do play "$@"; done; }
play() { if [ -n "${WEB:-}" ]; then node "$bench/web.mjs" "$app" --files "$from" --files "$here" --files "$work" -- "$@"; else taskset -c "$(($(nproc) - 1))" "$app/app" "$@"; fi; }
one micropython "$from/micropython-O2.wasm" "$here/games.py"
one pocketpy "$from/pocketpy-O2.wasm" "$here/games.py"
one monty "$from/monty.wasm" "$here/games.py"
# What plugins/guests/build.sh makes: Python before its start, after tools/started, and from a saved start; and Lua. The Python of the internet is a program with files.
for kind in bare saved; do one "python-$kind" "$from/guests-python-bare.wasm" "$here/games.py"; done
one python-started "$from/guests-python.wasm" "$here/games.py"
one guests-lua "$from/guests-lua.wasm" "$here/games.lua"
one guests-quickjs "$from/guests-quickjs.wasm" "$work/games.js"
one cpython "$from/cpython.wasm" "$here/games.py" "$work/wasi.wasm" "$from/cp" python -S /script
for f in "$from"/lua*.wasm; do one "$(basename "$f" .wasm)" "$f" "$here/games.lua" "$work/wasi.wasm" "$work/none" lua /script; done
one quickjs "$from/quickjs.wasm" "$work/games.js" "$work/wasi.wasm" "$work/none" qjs --std /script
