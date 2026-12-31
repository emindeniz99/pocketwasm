#!/usr/bin/env bash
# run.sh [COUNT] [SEED]: the n-th array of the core fails, for each n, with COUNT random modules of each kind. Rewrite puts the failure into the machine code of .NET, so the source stays as it is. TICKS: the parts of the core.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; cache="${TESTS:-$HOME/.cache/pocketwasm-tests}"; mkdir -p "$cache"; count=${1:-10}; seed=${2:-1}
out="$(mktemp -d "$cache/nomemory.XXXX")"
build() { dotnet build "$1" -c Release -v q -nologo -clp:NoSummary "${@:3}" -o "$2" > "$out/build.txt" || { grep -m 10 error "$out/build.txt" | sort -u; exit 1; }; }
build "$here/Rewrite" "$out/rewrite"; build "$here" "$out/run" "-p:Ticks=\"${TICKS:-}\""
dotnet "$out/rewrite/rewrite.dll" "$out/run/PocketWasm.dll" "$out/run/Gate.dll" "$out/PocketWasm.dll"; mv "$out/PocketWasm.dll" "$out/run/PocketWasm.dll"
make() { node --experimental-wasm-exnref "$here/../Random/$1" $((seed * 1000 + $2)) "$count" "$3" > "$out/$2.txt"; }
make make.js 1 "simd tail exceptions memories"; make make.js 2 ""; make objects.js 3 "simd exceptions"; make objects.js 4 ""
pids=(); for i in 1 2 3 4; do dotnet "$out/run/nomemory.dll" "$out/$i.txt" 999999 "$here/../../plugins/files/files.wasm" > "$out/$i.log" 2>&1 & pids+=($!); done
code=0; for p in "${pids[@]}"; do wait "$p" || code=1; done
cat "$out"/[1-4].log; exit $code
