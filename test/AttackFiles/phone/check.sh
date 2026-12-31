#!/usr/bin/env bash
# check.sh [FOLDER]: the app of make.sh without a phone. It compiles the project with Unity's compiler and assemblies, for a player and for the editor, and runs FullDisk.cs as a program of Unity's il2cpp for Linux, with the stripping of a player. FOLDER: on a small disk of its own, which is filled; without it a disk of 24 MB in memory. What it needs: bench/README.md.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; . "$here/../../../bench/common.sh"; "$bench/unity.sh" >&2; mkdir -p "$BENCH/build"; work="$(mktemp -d "$BENCH/build/phone.XXXX")"; to="$work/project"; "$here/make.sh" "$to" > /dev/null
package="$to/Packages/com.emindeniz99.pocketwasm"; app="$to/Assets/Trial"; mkdir "$work/none" "$work/editor" "$work/player"; unity=(); while read -r dll; do unity+=("-r:$dll"); done < <(find "$UNITY/Managed/UnityEngine" -name '*.dll')
for one in player:NONE editor:UNITY_EDITOR; do o="$work/${one%:*}"; d="${one#*:}"
  csc "$work/none" -target:library "-define:$d" "-out:$o/PocketWasm.dll" $(sources "$package/Runtime")
  csc "$work/none" -target:library "-define:$d" "-out:$o/PocketWasm.Unity.dll" "${unity[@]}" "-r:$o/PocketWasm.dll" $(sources "$package/Components")
  csc "$work/none" -target:library "-define:$d" "-out:$o/Assembly-CSharp.dll" "${unity[@]}" "-r:$o/PocketWasm.dll" "-r:$o/PocketWasm.Unity.dll" $(sources "$app" | grep -v /Editor/)
done
csc "$work/none" -target:library -define:UNITY_EDITOR "-out:$work/editor/Assembly-CSharp-Editor.dll" "${unity[@]}" "$app/Editor/TrialBuild.cs"; echo "compiles with Unity's assemblies, as a player and in the editor"
dll="$(mktemp -d "$BENCH/build/dll.XXXX")"; csc "$dll" -target:library "-out:$dll/PocketWasm.dll" $(sources "$package/Runtime")
{ echo "$here/Console.cs"; echo "$app/FullDisk.cs"; echo "$app/App.cs"; echo "$app/Build.cs"; } > "$dll/app.rsp"; program="$(OPT=-O3 il2cpp full-disk "$dll" "@$dll/app.rsp" Experimental)"; mkdir "$work/disk"
starts='for start in 1 2 3 4; do code=0; (cd "$1" && ./app "$2" "$3" $start) || code=$?; [ $code = 3 ] || exit $code; done'
if [ $# -gt 0 ]; then bash -c "$starts" - "$program" "$to/Assets/Resources/files.wasm" "$(cd "$1" && pwd)"; else unshare -rm bash -c 'mount -t tmpfs -o size=24m tmpfs "$3" && '"$starts" - "$program" "$to/Assets/Resources/files.wasm" "$work/disk"; fi
