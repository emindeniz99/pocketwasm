#!/usr/bin/env bash
# make.sh PROJECT: writes a Unity project with a small app that fills the disk of a phone to the last byte, deletes and saves there, ends, starts again, and gives the room back. PROJECT is a new folder. unity/Trial/run.sh builds, starts and reads it as it does with its own app, whose place on the phone it takes:
#   SERIAL=... UNITY=... unity/Trial/run.sh android PROJECT OUT        DEVICE=... TEAM=... UNITY=... unity/Trial/run.sh ios PROJECT OUT
# ONLY FOR A PHONE THAT NOBODY NEEDS MEANWHILE. It writes as much as is free, once: some minutes, and other apps find no room for so long; iOS may throw away what it can load again. When the app is ended for good in the middle, start it again or remove it: the room comes back with it.
# A Mac does not need this: ../by-hand.sh mac takes a small APFS disk in a file.
set -euo pipefail
case "${1:-}" in ''|-*) sed -n '2,/^set/s/^# \?//p' "$0" | sed '$d'; exit 2 ;; esac
here="$(cd "$(dirname "$0")" && pwd)"; project="$(cd "$here/../../.." && pwd)"; [ ! -e "$1" ] || { echo "$1 is there already" >&2; exit 1; }
mkdir -p "$1/Assets/Trial/Editor" "$1/Assets/Resources" "$1/Packages"; to="$(cd "$1" && pwd)"
"$project/unity/stage.sh" "$to/Packages/com.emindeniz99.csharp-wasm-core" > /dev/null
cp "$here/Phone.cs" "$here/../FullDisk.cs" "$here/../App.cs" "$project/test/Safety/Build.cs" "$to/Assets/Trial/"; cp "$project/unity/Trial/Editor/TrialBuild.cs" "$to/Assets/Trial/Editor/"; cp "$project/plugins/files/files.wasm" "$to/Assets/Resources/"
# The script that builds the app reads its symbols here. This one needs none.
echo "WASM_TRIAL" > "$to/Assets/Trial/defines.txt"
printf '{ "dependencies": { "com.unity.modules.androidjni": "1.0.0", "com.unity.modules.imgui": "1.0.0" } }\n' > "$to/Packages/manifest.json"
echo "$to"
