#!/usr/bin/env bash
# check.sh [PROJECT]: the app without a phone. It compiles the project of make.sh with Unity's compiler and assemblies, as for a player and as in the editor. Then it runs the app as a program of Unity's il2cpp for Linux with StandIn.cs in the place of the engine,
# and starts it again whenever it ends itself, as run.sh does. The report is in the folder that it prints. Ten minutes. What it needs: bench/README.md. PROJECT: one that make.sh wrote before.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; . "$here/../../bench/common.sh"; "$bench/unity.sh" >&2; work="$(mktemp -d "$BENCH/build/trial.XXXX")"
to="${1:-$work/project}"; [ $# -gt 0 ] || "$here/make.sh" "$to"
defines="$(cat "$to/Assets/Trial/defines.txt")"; package="$to/Packages/com.emindeniz99.pocketwasm"; app="$to/Assets/Trial"
unity=(); while read -r dll; do unity+=("-r:$dll"); done < <(find "$UNITY/Managed/UnityEngine" -name '*.dll')
# As a player, then as the editor, where nothing of the trial is there but the script that builds it.
compile() { # NAME DEFINES
  local o="$work/$1"; mkdir -p "$o"
  csc "$work/none" -target:library "-define:$2" "-out:$o/PocketWasm.dll" $(sources "$package/Runtime")
  csc "$work/none" -target:library "-define:$2" "-out:$o/PocketWasm.Unity.dll" "${unity[@]}" "-r:$o/PocketWasm.dll" $(sources "$package/Components")
  csc "$work/none" -target:library "-define:$2" "-out:$o/Assembly-CSharp.dll" "${unity[@]}" "-analyzer:$package/Runtime/Analyzers/PocketWasm.Guests.Generator.dll" "-r:$o/PocketWasm.dll" "-r:$o/PocketWasm.Unity.dll" $(sources "$app" | grep -v /Editor/)
}
mkdir "$work/none"; compile player "$defines"; compile editor UNITY_EDITOR
csc "$work/none" -target:library -define:UNITY_EDITOR "-out:$work/editor/Assembly-CSharp-Editor.dll" "${unity[@]}" "$app/Editor/TrialBuild.cs"
echo "compiles with Unity's assemblies, as a player and in the editor"
[ -z "${ONLY_COMPILE:-}" ] || exit 0

# The app and its stand-in as one program, with the package as a DLL beside it, as in a game.
dll="$(mktemp -d "$BENCH/build/dll.XXXX")"; csc "$dll" -target:library "-define:$defines" "-out:$dll/PocketWasm.dll" $(sources "$package/Runtime")
{ echo "-define:$defines;TRIAL"; echo "-main:StandIn"; echo "-analyzer:$package/Runtime/Analyzers/PocketWasm.Guests.Generator.dll"; sources "$package/Components" | grep -v -e /Checks.cs -e /Tooltip.cs; echo "$here/StandIn.cs"; echo "$here/../Check/UnityStub.cs"; sources "$app" | grep -v /Editor/; } > "$dll/app.rsp"
program="$(OPT=-O3 il2cpp trial "$dll" "@$dll/app.rsp" Experimental)"; mkdir "$work/run"; cp -r "$program/Data" "$work/run/"
report="$work/run/persistent/trial"
# As much stack as the main thread of iOS has. A thread gets the same: IL2CPP asks for another size on iOS only.
ulimit -s 1024
# small.sh: a test of files sets a limit for its own process, and Linux would end the app for it. No phone lets it do that.
for start in $(seq 12); do
  (cd "$work/run" && timeout "${MOST:-900}" "$here/../../test/Sockets/six.sh" "$here/../../test/Wasi/small.sh" "$program/app" "$to") 2>> "$work/run/errors.txt" || true
  [ "$(tail -1 "$report/state.txt" 2> /dev/null)" != end ] || break
done
cat "$report/report.txt"; cat "$work/run/errors.txt"; echo "$report, $start starts"
tail -1 "$report/report.txt" | grep -q ', 0 wrong$'
