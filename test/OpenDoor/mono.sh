#!/usr/bin/env bash
# mono.sh: run.sh on Mono, which Unity's editor uses in a version of its own. What it needs: ../mono.sh.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; core="$here/../.."; files="$(FILL=1 "$here/run.sh" | tail -1)"; out="$files/mono"; mkdir "$out"; library=/usr/lib/mono/4.5
sdk="$(dirname "$(realpath "$(command -v dotnet)")")"; csc="$(find "$sdk"/sdk -path '*/Roslyn/bincore/csc.dll' | sort -V | tail -1)"; generator="$(. "$core/bench/common.sh"; generator)"
compile() { dotnet "$csc" -nologo -noconfig -nostdlib -optimize+ -langversion:9.0 -warn:0 "-define:ENABLE_MONO;NET_4_6;MONO;WASM_SIGNATURES;WASM_GUESTS" -r:$library/mscorlib.dll -r:$library/System.dll -r:$library/System.Core.dll "$@" >&2; }
compile -target:library "-out:$out/UnityEngine.CoreModule.dll" "$here/Unity/Unity.cs"
compile -target:library "-out:$out/PocketWasm.dll" "$core"/src/PocketWasm/*.cs "$core"/src/PocketWasm.Guests/*.cs
for door in small large; do more=(); [ $door = small ] || more=(-define:DOOR_LARGE "$core/unity/Samples/OpenDoorLarge/OpenDoorMore.cs" "$here/Large.cs"); mkdir "$out/$door"; cp "$out"/*.dll "$out/$door/"
  compile "-r:$out/UnityEngine.CoreModule.dll" "-r:$out/PocketWasm.dll" "$generator" "-out:$out/$door/Assembly-CSharp.exe" "$core/unity/Samples/OpenDoor/OpenDoor.cs" "$here/../AttackAround/Tests.cs" "$here"/{Game,Program}.cs ${more[@]+"${more[@]}"}
  echo -n "$door: "; mono "$out/$door/Assembly-CSharp.exe" ${SPEED:+speed} "$files"; done
