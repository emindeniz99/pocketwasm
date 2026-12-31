#!/usr/bin/env bash
# il2cpp.sh [LEVEL...]: run.sh as a program that Unity's linker and il2cpp make for Linux, with the stripping levels Minimal and High (Experimental, as UnityLinker calls it), or with those that are named. What it needs and where it writes: ../../bench/README.md.
# DOORS: "small large" without it. The large one has its own link.xml at each level.
# With High the game is kept by a link.xml, as docs/open-door.md says, and once more it is not: then a guest has to hear that a member is gone.
# UnityEngine is Unity/Unity.cs, for a program without the player has no scene. TICKS and ARCH as in ../il2cpp.sh. WEB=js or WEB=wasm: a program for a browser. CHECKS=off as there: how Unity builds for WebGL, without the checks of null and of arrays.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; core="$here/../.."; . "$core/bench/common.sh"; "$bench/unity.sh" >&2; [ "${ARCH:-x64}" = x64 ] || "$bench/arm64.sh" >&2; [ -z "${WEB:-}" ] || "$bench/web.sh" >&2
[ $# -gt 0 ] || set -- Minimal Experimental
files="$(FILL=1 "$here/run.sh" | tail -1)"; dll="$(mktemp -d "$BENCH/build/dll.XXXX")"; ticks="${TICKS-WASM_SIGNATURES};WASM_GUESTS"
library "$dll" "$ticks"; csc "$dll" -target:library "-out:$dll/UnityEngine.CoreModule.dll" "$here/Unity/Unity.cs" "$core/src/PocketWasm/Checks.cs"
# The game is an assembly of its own here, which the linker strips as it strips a game. The sample is in that of the tests, which stays whole.
csc "$dll" -target:library "-out:$dll/Assembly-CSharp.dll" "$here/Game.cs" "$core/src/PocketWasm/Checks.cs"
files_of() { echo "-define:$ticks"; generator; echo "$core/unity/Samples/OpenDoor/OpenDoor.cs"; echo "$here/../AttackAround/Tests.cs"; echo "$here/Program.cs"; }
files_of > "$dll/small.rsp"; { files_of; echo "-define:DOOR_LARGE"; echo "$core/unity/Samples/OpenDoorLarge/OpenDoorMore.cs"; echo "$here/Large.cs"; } > "$dll/large.rsp"
echo '<linker><assembly fullname="Assembly-CSharp" preserve="all"/></linker>' > "$dll/link.xml"
code=0
one() { # DOOR LEVEL MODE [link.xml]
  local app how; app="$(il2cpp "open-door-$1-$2" "$dll" "@$dll/$1.rsp" "$2" "${4:-}")"
  how=("$app/app"); [ "${ARCH:-x64}" = x64 ] || how=("$BENCH/arm64/usr/bin/qemu-aarch64" -L "$BENCH/arm64/usr/aarch64-linux-gnu" "$app/app"); [ -z "${WEB:-}" ] || how=(node "$bench/web.mjs" "$app" --files "$files" --)
  timeout 900 "${how[@]}" $3 "$files" > "$files/$1-$2$3.txt" 2>&1 || code=1; echo "$1, $2${3:+, $3}: $(tail -30 "$files/$1-$2$3.txt")"
}
for door in ${DOORS:-small large}; do for level in "$@"; do
  if [ $door = large ]; then one large "$level" "${SPEED:+speed}" "$core/unity/Samples/OpenDoorLarge/link.xml"
  elif [ "$level" = Minimal ]; then one small "$level" "${SPEED:+speed}"
  else one small "$level" "${SPEED:+speed}" "$dll/link.xml"; one small "$level" stripped; fi
done; done
exit $code
