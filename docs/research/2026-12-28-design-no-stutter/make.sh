#!/usr/bin/env bash
# make.sh pc: runs Frames.cs as code of Unity's il2cpp on this computer, with the stand-in for Unity, and prints its table. What it needs and where it writes: bench/README.md. Two minutes.
# make.sh PROJECT: writes the Unity project of Frames.cs into a new folder. Then, with Unity 6000.0 or later, and FRAMES_TICKS="$(make.sh ticks)":
#   Unity -batchmode -quit -projectPath PROJECT -buildTarget Android -executeMethod FramesEditor.Prepare
#   FRAMES_ID=org.wasmtest.frames FRAMES_OUT=frames.apk Unity -batchmode -quit -projectPath PROJECT -buildTarget Android -executeMethod FramesEditor.Build
# For an iPad: -buildTarget iOS in both, FRAMES_TEAM and a folder as FRAMES_OUT, and xcodebuild after it. The page beside this folder says how to read the result.
# make.sh ticks: the symbols of a new project with One class for all guests and Saved starts.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; project="${PROJECT:-$(cd "$here/../../.." && pwd)}"; engines="$project/plugins/guests/engines"
ticks="$(python3 "$project/unity/parts.py" tiny);"; for one in WASM_NO_SNAPSHOTS WASM_NO_SAVED_START; do ticks="${ticks/$one;/}"; done; ticks+=WASM_GUESTS
case "${1:?make.sh pc, ticks or PROJECT}" in
ticks) echo "$ticks" ;;
pc)
  . "$project/bench/common.sh"; "$bench/unity.sh" >&2; work="$(mktemp -d "$BENCH/build/frames.XXXX")"; dll="$work/dll"
  "$project/unity/stage.sh" "$work/package" >&2; library "$dll" "$ticks"
  csc "$dll" -target:library "-out:$dll/UnityEngine.CoreModule.dll" "$project/unity/Check/UnityStub.cs"
  echo '[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("app")]' > "$work/friend.cs"
  # shellcheck disable=SC2046 # one argument per file
  csc "$dll" -target:library "-define:$ticks" "-out:$dll/WasmCore.Unity.dll" "$work/friend.cs" $(sources "$work/package/Components")
  { echo "-define:FRAMES_PC;$ticks"; generator; echo "$here/Frames.cs"; echo "$here/Pc.cs"; } > "$work/app.rsp"
  app="$(il2cpp frames "$dll" "@$work/app.rsp" Minimal)"; cp -r "$app/Data" "$work/"; cd "$work"; "$app/app" "$engines" "$here" ;;
*)
  [ ! -e "$1" ] || { echo "$1 is there already" >&2; exit 1; }
  mkdir -p "$1/Assets/Editor" "$1/Assets/Resources" "$1/Packages"; g="$(cd "$1" && pwd)"
  node "$project/unity/stage.mjs" "$g/Packages/com.emindeniz99.csharp-wasm-core" > /dev/null
  cp "$here/Frames.cs" "$g/Assets/"; cp "$here/FramesEditor.cs" "$g/Assets/Editor/"; cp "$engines"/{quickjs,lua}.wasm "$g/Assets/Resources/"
  for one in first.js first.lua; do cp "$here/$one" "$g/Assets/Resources/$one.txt"; done
  echo '{ "dependencies": { "com.unity.modules.imgui": "1.0.0", "com.unity.modules.unitywebrequest": "1.0.0", "com.unity.modules.jsonserialize": "1.0.0" } }' > "$g/Packages/manifest.json"
  echo "$g" ;;
esac
