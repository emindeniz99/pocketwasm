#!/usr/bin/env bash
# run.sh FOLDER: engines for scripts as IL2CPP code on one core, best with nothing else running. FOLDER has their files, as the scripts beside this one make them. TIMES: 3. ONLY: a part of the names. OPT: -O3.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; . "$here/../../../../bench/common.sh"; "$bench/unity.sh"; export OPT="${OPT:--O3}"; from="$(cd "$1" && pwd)"
work="$(mktemp -d "$BENCH/engines.XXXX")"; mkdir "$work/none"; "$project/plugins/wasi/build.sh" "$work/wasi.wasm" > /dev/null; library "$work" ""; app="$(il2cpp engines "$work" "$here/Engines.cs" Minimal)"
{ echo -n "const GAMES = "; cat "$bench/programs/games.js" "$here/driver.js"; } > "$work/games.js"
one() { [[ "$1" == *"${ONLY:-}"* && -f "$2" ]] || return 0; for i in $(seq "${TIMES:-3}"); do taskset -c "$(($(nproc) - 1))" "$app/app" "$@"; done; }
one micropython "$from/micropython-O2.wasm" "$here/games.py"
one pocketpy "$from/pocketpy-O2.wasm" "$here/games.py"
one monty "$from/monty.wasm" "$here/games.py"
# cpython/build.sh: bare, with the usual modules imported, and as tools/started leaves it. The one of the internet is a program with files.
one cp-bare "$from/cp-entry.wasm" "$here/games.py"
one cp-usual "$from/cp-entry.wasm" "$here/games.py"
one cp-started "$from/cp-started.wasm" "$here/games.py"
one cpython "$from/cpython.wasm" "$here/games.py" "$work/wasi.wasm" "$from/cp" python -S /script
for f in "$from"/lua*.wasm; do one "$(basename "$f" .wasm)" "$f" "$here/games.lua" "$work/wasi.wasm" "$work/none" lua /script; done
one quickjs "$from/quickjs.wasm" "$work/games.js" "$work/wasi.wasm" "$work/none" qjs --std /script
