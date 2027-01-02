#!/usr/bin/env bash
# check.sh [ZIP]: stages the package, also as ZIP, and checks it: a .meta with a GUID of its own for everything, the modules of the samples against their sources, and Check/Program.cs on a stand-in for Unity,
# as in the editor and as in a player, with different ticks. For each folder in UNITY_DATA, "/opt/2022.3/Editor/Data /opt/6000.0/Editor/Data", it is also compiled with that editor's own compiler and
# assemblies; without UNITY_DATA with what ../bench/unity.sh has downloaded. About a minute. il2cpp.sh runs the same program as code of Unity's il2cpp. Needs .NET 10, clang, lld, node.
set -uo pipefail
case "${1:-}" in -*) sed -n '2,/^set/s/^# \?//p' "$0" | sed '$d'; exit 2 ;; esac
here="$(cd "$(dirname "$0")" && pwd)"; work="$(mktemp -d)"; trap 'rm -rf "$work"' EXIT; package="$work/package"; bad=0
"$here/stage.sh" "$package" "${1:-$work/package.zip}" || exit 1
while IFS= read -r path; do grep -Eqs '^guid: [0-9a-f]{32}$' "$path.meta" || { echo "no GUID for $path"; bad=1; }; done < <(find "$package" -mindepth 1 ! -name '*.meta' ! -name '*~')
twice="$(find "$package" -name '*.meta' -exec sed -n 's/^guid: //p' {} + | sort | uniq -d)"; [ -z "$twice" ] || { echo "GUIDs used twice: $twice"; bad=1; }
for json in "$package"/package.json "$package"/*/*.asmdef; do python3 -m json.tool "$json" > /dev/null || bad=1; done
for sample in "$package"/Samples~/*/; do grep -q "Samples~/$(basename "$sample")\"" "$package/package.json" || { echo "package.json does not name $sample"; bad=1; }; done
CHECK=1 "$here/Samples/build.sh" || bad=1
CHECK=1 "$here/Analyzers/build.sh" || bad=1
node "$here/Check/stage.mjs" "$package" "$work/stage" || bad=1
"$here/Check/make.sh" "$work/modules" || bad=1

tiny="$(python3 "$here/parts.py" tiny)"; [ -n "$tiny" ] || { echo "no symbols of Tiny: parts.py"; exit 1; }
sets=("" "WASM_SIGNATURES;WASM_COMPONENTS;WASM_ATOMICS;WASM_GUESTS;WASM_SOCKETS" "WASM_COMPONENTS;WASM_NO_ASYNC;WASM_BROWSER" "$tiny" "$tiny;WASM_NO_LOWERED;WASM_NO_FILES;WASM_NO_TRACES" "WASM_NO_VALIDATOR;WASM_NO_URL;WASM_SIGNATURES" "$tiny;WASM_GUESTS" "$tiny;WASM_GUESTS;WASM_NO_GUEST_SCRIPTS" "WASM_GUESTS;WASM_NO_GUEST_PLUGINS")
play() { # as the editor or not, ticks, the version when it is the oldest
  local out; out="$(mktemp -d "$work/play.XXXX")"; mkdir "$out/run"
  dotnet build "$here/Check" -c Release -nologo -v q -clp:NoSummary "-p:Package=$package" "-p:Editor=$1" "-p:Ticks=${2//;/%3B}" "-p:Line=${3:-}" "-p:BaseIntermediateOutputPath=$out/obj/" -o "$out/bin" > "$out/log" || { grep error "$out/log" | sort -u | head; return 1; }
  echo "editor: $1, symbols: ${2:-none}${3:+, Unity $3}"; (cd "$out/run" && timeout 300 dotnet "$out/bin/check.dll" "$package" "$work/modules")
  local code=$?; [ $code != 124 ] || echo "WRONG: not done after 300 seconds, and half a minute is usual"; return $code
}
for editor in true false; do for ticks in "${sets[@]}"; do play $editor "$ticks" || bad=1; done; done
# A browser has no sockets, whatever the tick says.
play false "$tiny;WASM_SOCKETS;UNITY_WEBGL" || bad=1
for editor in true false; do play $editor WASM_GUESTS 2021.3 || bad=1; done

data="${UNITY_DATA:-}"; bench="${BENCH:-$HOME/.cache/pocketwasm-bench}/unity"; [ -n "$data" ] || [ ! -d "$bench/Managed/UnityEngine" ] || data="$bench"
for one in $data; do for ticks in "${sets[@]}"; do TICKS="$ticks" "$here/unity-csc.sh" "$one" "$package" "$work/unity" || bad=1; done; TICKS=UNITY_ANDROID KINDS=player ONLY=package "$here/unity-csc.sh" "$one" "$package" "$work/unity" || bad=1; TICKS="WASM_NO_BEHAVIOUR;WASM_NO_URL" ONLY=package "$here/unity-csc.sh" "$one" "$package" "$work/unity" || bad=1; done
[ -n "$data" ] || echo "NOT RUN: an editor's own compiler, for there is no UNITY_DATA and nothing from bench/unity.sh"
[ $bad = 0 ] && echo "PACKAGE_PASS" || { echo "PACKAGE_FAIL"; exit 1; }
