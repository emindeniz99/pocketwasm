#!/usr/bin/env bash
# run.sh [ARGUMENTS]: the official tests of the Component Model and those of the folder own, whole and in slices. TICKS: defines, such as WASM_NO_VALIDATOR. ARGUMENTS: -v for the words of errors that differ, names of files.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; cache="${TESTS:-$HOME/.cache/pocketwasm-tests}"; ticks="${TICKS:-}"
tests="$(python3 "$here/prepare.py")"; out="$cache/bin/components-$(echo "$ticks" | sha256sum | cut -c1-10)"
mkdir -p "$out"; dotnet build "$here" -c Release -v q -nologo -clp:NoSummary "-p:Ticks=\"${ticks// /;}\"" -o "$out" > "$out.txt" || { grep -m 10 error "$out.txt" | sort -u; exit 1; }
[ $# -eq 0 ] || { dotnet "$out/components.dll" "$tests" -known "$here/known.txt" "$@"; exit; }
dotnet "$out/components.dll" bombs | tail -1
# Each in a process of its own: one of them once ended it, and others ran for hours or filled the memory.
for one in itself chain tuples records results borrowed given-up given-up-start thief thief-alone giver long-import long-import-of-a-type long-label module-types long-start long-link many-imports many-exports many-types many-parameters long-interface long-functions; do DOTNET_GCHeapHardLimit=0x40000000 timeout 60 dotnet "$out/components.dll" hostile "$tests-own/hostile" $one || { echo "FAILED hostile $one"; exit 1; }; done
[[ "$ticks" = *WASM_NO_ASYNC* ]] || dotnet "$out/components.dll" host "$tests-own/host.wasm"
dotnet "$out/components.dll" "$tests-own" -words
SLICES=7 dotnet "$out/components.dll" "$tests" -known "$here/known.txt"
dotnet "$out/components.dll" "$tests" -known "$here/known.txt"
