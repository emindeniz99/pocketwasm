#!/usr/bin/env bash
# python.sh FOLDER: puts python.wasm and python-bare.wasm (before its start) there, for the tests. CPython takes minutes and 500 MB the first time, so WITH_PYTHON=1 allows that; else they come only when they are there from before. They are made again when their sources change.
set -euo pipefail
guests="$(cd "$(dirname "$0")" && pwd)/../../plugins/guests"; from="${TESTS:-$HOME/.cache/csharp-wasm-core-tests}/guests-python"; mkdir -p "$from"
[ -f "$from/python.wasm" ] || [ -n "${WITH_PYTHON:-}" ] || { echo "LEFT OUT Python: WITH_PYTHON=1 builds it once, some minutes and 500 MB" >&2; exit 0; }
[ -f "$from/python.wasm" ] && [ -z "$(find "$guests/python" "$guests/guest.h" "$guests/tools.sh" -newer "$from/python.wasm" -type f)" ] || BARE="$from/python-bare.wasm" "$guests/build.sh" python "$from/python.wasm" >&2
cp "$from"/python*.wasm "$1/"
