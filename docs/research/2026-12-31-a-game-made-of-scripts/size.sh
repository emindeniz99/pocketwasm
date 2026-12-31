#!/usr/bin/env bash
# size.sh: what the host of the sample Script Games adds to an app that runs scripts already: a game for ARM64 with Android's -Os, by the il2cpp of Unity 6000.0, machine code and metadata, each zipped. Unity's own C++ is not in it.
# LEVELS: Minimal and Experimental, which Unity calls High. What it needs: bench/README.md. Some minutes.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; . "$here/../../../bench/common.sh"; export ARCH=arm64 OPT=-Os; "$bench/unity.sh"; "$bench/arm64.sh"
work="$(mktemp -d "$BENCH/build/games.XXXX")"; trap 'rm -rf "$work"' EXIT; dll="$work/dll"; mkdir -p "$dll/engine"
ticks="$(python3 "$project/unity/parts.py" tiny);WASM_GUESTS;WASM_NO_GUEST_PLUGINS;WASM_SECOND_SWITCH"
"$project/unity/stage.sh" "$work/package" > /dev/null
for one in CoreModule SharedInternalsModule UnityWebRequestModule TextRenderingModule AudioModule InputLegacyModule JSONSerializeModule; do cp "$UNITY/PlaybackEngines/LinuxStandaloneSupport/Variations/il2cpp/Managed/UnityEngine.$one.dll" "$dll/engine/"; done
ONLY=package TICKS="$ticks" KINDS=player "$project/unity/unity-csc.sh" "$UNITY" "$work/package" "$work/csc" > /dev/null; mv "$work"/csc/player/PocketWasm*.dll "$dll/"
of() { # NAME LEVEL DEFINES: zipped bytes. The code of the app stays whole, as in Unity below the level High
  { echo "-define:WASM;$ticks;$3"; echo "-analyzer:$work/package/Runtime/Analyzers/PocketWasm.Guests.Generator.dll"; echo "$project/unity/Size/Program.cs"; [ "$1" = without ] || sources "$work/package/Samples~/ScriptGames" | grep -v /Checks.cs; } > "$work/$1.rsp"
  local out; out="$(il2cpp "games-$1" "$dll" "@$work/$1.rsp" "$2")"; size_of "$out" | awk '{ print $3 + $4 }'; rm -r "${out:?}"
}
for level in ${LEVELS:-Minimal Experimental}; do
  a=$(of without "$level" NONE); b=$(of with "$level" NONE); c=$(of live "$level" DEVELOPMENT_BUILD)
  echo "$level: without the host $a, with it $((b - a)) more, and with Live Link of a development build $((c - b)) more"
done
for one in "$project"/unity/Samples/ScriptGames/Resources/*.txt "$project"/plugins/guests/engines/*.wasm; do echo "$(basename "$one"): $(wc -c < "$one") bytes, zipped $(gzip -9c "$one" | wc -c)"; done
