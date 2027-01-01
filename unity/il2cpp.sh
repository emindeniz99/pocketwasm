#!/usr/bin/env bash
# il2cpp.sh [LEVEL..]: the staged package as a program of Unity's linker and il2cpp for Linux x64, and a run of Check/Program.cs in it: with each stripping level, or with those that are named, as
# UnityLinker calls them: Minimal, Conservative (Low), Aggressive (Medium), Experimental (High). The core and the component are DLLs that the linker strips, as in a game; Check/UnityStub.cs stands for UnityEngine.
# TICKS: symbols of the page; without it the game has all parts. new: those of a new project with the tick One class for all guests. What it needs and where it writes: ../bench/README.md.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; . "$here/../bench/common.sh"; "$bench/unity.sh"
[ $# -gt 0 ] || set -- Minimal Conservative Aggressive Experimental
ticks="${TICKS-WASM_SIGNATURES}"; ticks="${ticks:-NONE}"; [ "$ticks" != new ] || ticks="$(python3 "$here/parts.py" tiny);WASM_GUESTS"
work="$(mktemp -d "$BENCH/build/package.XXXX")"; dll="$work/dll"; mkdir -p "$dll"
"$here/stage.sh" "$work/package"; "$here/Check/make.sh" "$work/modules"
# shellcheck disable=SC2046 # one argument per file
csc "$dll" -target:library "-define:$ticks" "-out:$dll/PocketWasm.dll" $(sources "$work/package/Runtime")
csc "$dll" -target:library -define:UNITY_2022_3_OR_NEWER "-out:$dll/UnityEngine.CoreModule.dll" "$here/Check/UnityStub.cs"
echo '[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("app")]' > "$work/friend.cs"
# shellcheck disable=SC2046 # one argument per file
csc "$dll" -target:library "-define:$ticks" "-out:$dll/PocketWasm.Unity.dll" "$work/friend.cs" $(sources "$work/package/Components")
{ echo "-define:UNITY_2022_3_OR_NEWER;WASM_SAMPLE_UI;WASM_SAMPLE_TMP;WASM_SAMPLE_BUNDLES;$ticks"; generator; echo "$here/Check/Program.cs"; sources "$work/package/Editor"; sources "$work/package/Samples~" | grep -v -e /Checks.cs -e /OpenDoor/OpenDoor.cs -e /Windows/Tween.cs; } > "$work/app.rsp"
code=0
for level in "$@"; do
  app="$(il2cpp "package-$level" "$dll" "@$work/app.rsp" "$level")"; mkdir "$work/run-$level"
  cp -r "$app/Data" "$work/run-$level/"
  (cd "$work/run-$level" && timeout 100 "$app/app" "$work/package" "$work/modules") > "$work/$level.txt" 2>&1 || code=1
  echo "$level: $(tail -20 "$work/$level.txt")"
done
exit $code
