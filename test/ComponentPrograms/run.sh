#!/usr/bin/env bash
# run.sh [START...]: programs for WASI 0.2 and 0.3 with the plugins of plugins/components. At its end it names the official tests of 0.3 that it leaves out. FILL=1: only makes the files, and prints the arguments of the program.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; cache="${TESTS:-$HOME/.cache/pocketwasm-tests}"; mkdir -p "$cache"
tests="$(python3 "$here/prepare.py")"; out="$(mktemp -d "$cache/programs.XXXX")"; mkdir "$out/files"
build="$here/../../plugins/components/build.sh"
"$build" wasi3 "$out/wasi3.wasm" & one=$!; "$build" wasi2 "$out/wasi2.wasm"; wait $one; "$build" sockets3 "$out/sockets3.wasm"
# The official tests of 0.3 want their folder to have this name. Not beside the other wasi3: the first time both would download the same files.
FLAGS='-DROOT="fs-tests.dir"' "$build" wasi3 "$out/tests.wasm"
arguments=("$tests" "$out/wasi2.wasm" "$out/wasi3.wasm" "$out/tests.wasm" "$out/files" -known "$here/known.txt" "$@")
# The tests of sockets want IPv6 too.
[ -f /proc/net/if_inet6 ] || [ "$(uname)" != Linux ] || { clang -shared -fPIC "$here/../Sockets/six.c" -o "$out/six.so" -ldl; export LD_PRELOAD="$out/six.so"; echo "no IPv6 here: version 4 stands for it"; }
[ -z "${FILL:-}" ] || { echo "${arguments[*]}"; exit 0; }
dotnet build "$here" -c Release -v q -nologo -clp:NoSummary "-p:Ticks=\"${TICKS:-}\"" -o "$out/program" > "$out/build.txt" || { grep -m 10 error "$out/build.txt" | sort -u; exit 1; }
dotnet "$out/program/programs.dll" "${arguments[@]}"
[ $# -gt 0 ] || dotnet "$out/program/programs.dll" "${arguments[@]:0:5}" damage 1000 1
# Last, for test/check.sh shows the last line.
[ $# -gt 0 ] || { sed 's/^/left out: /' "$tests/left-out.txt"; echo "left out of the official tests of WASI 0.3: $(grep -c . "$tests/left-out.txt" || true), named above. $(grep -c ' runs nowhere' "$tests/left-out.txt" || true) of them run nowhere"; }
