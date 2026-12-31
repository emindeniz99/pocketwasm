#!/usr/bin/env bash
# run.sh [il2cpp]: the C# of the models at each call that changes the disk, four minutes. STEP=1: all places of the second trouble, too, some fifteen. il2cpp: the same as a program that Unity's il2cpp makes, and two copies of the game at a time, which only that build can get wrong; bench/README.md says what it needs.
set -uo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; core="$(cd "${CORE:-$here/../..}" && pwd)"; out="$("$here/build.sh")" || exit 1; code=0; app=(dotnet "$out/bin/play.dll")
if [ "${1:-}" = il2cpp ]; then
  . "$core/bench/common.sh"; "$bench/unity.sh" >&2; export OPT="${OPT:--O3}"; dll="$(mktemp -d "$BENCH/build/dll.XXXX")"; echo '[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("app")]' > "$dll/friend.cs"; mkdir "$dll/core"
  csc "$dll/core" -target:library -define:WASM_SIGNATURES "-out:$dll/core/PocketWasm.dll" "$dll/friend.cs" "$core"/src/PocketWasm/*.cs "$core"/tools/scripts/csharp/*.cs >&2 || exit 1
  { echo "-define:IL2CPP;WASM_SIGNATURES"; grep -v -e /src/PocketWasm/ -e /scripts/csharp/ "$out/sources.txt"; } > "$dll/play.rsp"
  folder="$(il2cpp proof "$dll/core" "@$dll/play.rsp" Minimal)" || exit 1; app=("$folder/app"); export SILENT=1
fi
# A second copy of the game, on a computer: it would write over what the first one saves.
home="$(mktemp -d "$out/two.XXXX")"; "${app[@]}" hold "$home" 3000 > "$home/first" & sleep 1; second="$("${app[@]}" hold "$home" 1)"; wait
[ "$(cat "$home/first"), $second" = "has it, is kept out" ] && echo "two copies: the second one is kept out" || { echo "WRONG two copies: the first $(cat "$home/first"), the second $second"; code=1; }
APP="${app[*]}" python3 "$here/disk.py" "$out" || code=1
exit $code
