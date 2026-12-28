#!/usr/bin/env bash
# il2cpp.sh [LEVEL...]: run.sh as a program that Unity's linker and il2cpp make for Linux, with each stripping level, or with those that are named as UnityLinker calls them: Minimal, Conservative (Low), Aggressive (Medium), Experimental (High). What it needs and where it writes: ../../bench/README.md.
# UnityEngine is Unity/Unity.cs, for a program without the player has no scene. strip.sh looks at what the linker leaves of the real one.
# LINKXML= : without the link.xml of the sample, to see what goes.
# TICKS as in ../il2cpp.sh. CHECKS=off as there: a write to a wrong place would show.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; core="$here/../.."; . "$core/bench/common.sh"; "$bench/unity.sh" >&2
[ $# -gt 0 ] || set -- Minimal Conservative Aggressive Experimental
files="$(FILL=1 "$here/run.sh" | tail -1)"; dll="$(mktemp -d "$BENCH/build/dll.XXXX")"; ticks="${TICKS-WASM_SIGNATURES};WASM_GUESTS"
library "$dll" "$ticks"; csc "$dll" -target:library "-out:$dll/UnityEngine.CoreModule.dll" "$here/Unity/Unity.cs"
# The game is an assembly of its own here, which the linker strips as it strips a game. The sample is in that of the tests, which stays whole.
csc "$dll" -target:library "-out:$dll/Assembly-CSharp.dll" "$here/Game.cs"
{ echo "-define:$ticks"; generator; echo "$core/unity/Samples/OpenDoor/OpenDoor.cs"; echo "$here/../AttackAround/Tests.cs"; echo "$here/Program.cs"; } > "$dll/door.rsp"
code=0
for level in "$@"; do
  app="$(il2cpp "open-door-$level" "$dll" "@$dll/door.rsp" "$level" ${LINKXML-"$core/unity/Samples/OpenDoor/link.xml"})"
  timeout 300 "$app/app" ${SPEED:+speed} "$files" > "$files/$level.txt" 2>&1 || code=1; echo "$level: $(tail -30 "$files/$level.txt")"
done
exit $code
