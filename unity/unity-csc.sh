#!/usr/bin/env bash
# unity-csc.sh DATA PACKAGE OUT: compiles the staged package as the editor whose folder Editor/Data is DATA does: with its own compiler, its reference assemblies, and the defines of the editor and then of a
# player. A warning is an error. The DLLs are in OUT. TICKS: symbols of the page of settings. KINDS: editor, player or both. ONLY=package: without the samples. WEB=1: a player for WebGL. bench/unity.sh brings one DATA.
set -euo pipefail
data="$1"; package="$2"; out="$3"
refs=(-r:"$data/NetStandard/ref/2.1.0/netstandard.dll"); while read -r dll; do refs+=(-r:"$dll"); done < <(find "$data/NetStandard/compat/2.1.0/shims" -name '*.dll')
engine=(); while read -r dll; do engine+=(-r:"$dll"); done < <(find "$data/Managed/UnityEngine" -name 'UnityEngine*.dll')
editor=("${engine[@]}"); while read -r dll; do editor+=(-r:"$dll"); done < <(find "$data/Managed/UnityEngine" -name 'UnityEditor*.dll')
once() { awk -v name="/$1" 'substr($0, length($0) - length(name) + 1) != name || !n++'; } # the first file of this name only: samples share Checks.cs and Tween.cs, and a game has them in two assemblies. OpenDoor.cs is in two, of which a game imports one
csc() { # NAME FOLDER OPTIONS
  local name="$1" folder="$2"; shift 2
  # shellcheck disable=SC2046 # one argument per file
  DOTNET_ROLL_FORWARD=LatestMajor dotnet "$data/DotNetSdkRoslyn/csc.dll" -nologo -noconfig -nostdlib -target:library -langversion:9.0 -optimize+ -warnaserror+ -nowarn:1701,1702 -deterministic \
    "${refs[@]}" -out:"$name" "$@" $(find "$folder" -name '*.cs' | LC_ALL=C sort | once Checks.cs | once OpenDoor.cs | once Tween.cs)
}
# The samples Event and Windows use Unity UI, which an editor has as sources, from 6000.0 on with TextMeshPro. UI: another folder Runtime of that package.
ui="${UI:-$data/Resources/PackageManager/BuiltInPackages/com.unity.ugui/Runtime}"; tmp="$ui/TMP"; [ ! -d "$ui/UGUI" ] || ui="$ui/UGUI"
# The editors from 6000.0 on have another name for what two bodies do when they touch.
six=""; ! grep -q PhysicsMaterial "$data/Managed/UnityEngine/UnityEngine.PhysicsModule.dll" || six=";UNITY_6000_0_OR_NEWER"
for kind in ${KINDS:-editor player}; do
  d="UNITY_5_3_OR_NEWER;UNITY_2021_3_OR_NEWER;UNITY_2022_3_OR_NEWER$six;${TICKS:-NONE}"; r=("${engine[@]}"); [ "$kind" = player ] && d="$d;ENABLE_IL2CPP${WEB:+;UNITY_WEBGL}" || { d="$d;UNITY_EDITOR"; r=("${editor[@]}"); }
  o="$out/$kind"; mkdir -p "$o"
  csc "$o/PocketWasm.dll" "$package/Runtime" "-define:$d"
  csc "$o/PocketWasm.Unity.dll" "$package/Components" "-define:$d" "${r[@]}" "-r:$o/PocketWasm.dll"
  if [[ "$d" = *WASM_GUESTS* ]]; then
    # The generator runs in this editor's compiler, which can be older than the one that made it.
    mkdir -p "$o/guests"; printf '%s\n' '[PocketWasm.Guest("shop")] public sealed partial class Shop { public int Gold { get; set; } public System.Threading.Tasks.Task<string> Ask(string text, int[] numbers) { return null; } }' \
      'static class Use {' '#if !WASM_NO_GUEST_SCRIPTS' 'static object Scripts(Shop s) { return new PocketWasm.ScriptHost().Add(s); }' '#endif' '#if !WASM_NO_GUEST_PLUGINS' 'static object Plugins(Shop s) { return s.AddTo(new PocketWasm.Imports()); }' '#endif' '}' > "$o/guests/Shop.cs"
    csc "$o/guests.dll" "$o/guests" "-define:$d" "-analyzer:$package/Runtime/Analyzers/PocketWasm.Guests.Generator.dll" "-r:$o/PocketWasm.dll"
  fi
  [ "$kind" != editor ] || csc "$o/PocketWasm.Editor.dll" "$package/Editor" "-define:$d" "${r[@]}" "-r:$o/PocketWasm.dll" "-r:$o/PocketWasm.Unity.dll"
  [ "${ONLY:-}" != package ] || continue
  # The kit for a live game and the classes of its guide, as a game has them in Assets.
  if [[ "$d" != *WASM_NO_URL* ]]; then
    core="$(cd "$(dirname "$0")/.." && pwd)"; rm -rf "$o/live"; mkdir -p "$o/live"; cp "$core"/samples/live-game/*.cs "$core/src/PocketWasm/Checks.cs" "$o/live/"; more=(); pages=(ShopPrices)
    [[ "$d" != *WASM_GUESTS* || "$d" = *WASM_NO_GUEST_SCRIPTS* ]] || { more=("-analyzer:$package/Runtime/Analyzers/PocketWasm.Guests.Generator.dll"); pages+=(PriceScript GameScripts); }
    for one in "${pages[@]}"; do awk -v "begin=\`\`\`csharp $one.cs" '$0 == begin { on = 1; next } /^```/ { on = 0 } on' "$core/docs/live-game.md" > "$o/live/$one.cs"; done
    csc "$o/live.dll" "$o/live" "-define:$d" "${more[@]}" "${r[@]}" "-r:$o/PocketWasm.dll" "-r:$o/PocketWasm.Unity.dll"
  fi
  if [ -d "$ui" ]; then
    [ -f "$o/UnityEngine.UI.dll" ] || csc "$o/UnityEngine.UI.dll" "$ui" "-define:$d;PACKAGE_PHYSICS;PACKAGE_PHYSICS2D;PACKAGE_ANIMATION" "${r[@]}" -unsafe+ -warnaserror- -warn:0
    more=(); [[ "$d" != *WASM_GUESTS* ]] || more=("-analyzer:$package/Runtime/Analyzers/PocketWasm.Guests.Generator.dll")
    if [ -d "$tmp" ]; then
      [ -f "$o/Unity.TextMeshPro.dll" ] || csc "$o/Unity.TextMeshPro.dll" "$tmp" "-define:$d" "${r[@]}" "-r:$o/UnityEngine.UI.dll" -unsafe+ -warnaserror- -warn:0
      more+=("-define:WASM_SAMPLE_TMP" "-r:$o/Unity.TextMeshPro.dll")
    fi
    csc "$o/Assembly-CSharp.dll" "$package/Samples~" "-define:$d;WASM_SAMPLE_UI;WASM_SAMPLE_BUNDLES;WASM_SAMPLE_PHYSICS" "${more[@]}" "${r[@]}" "-r:$o/PocketWasm.dll" "-r:$o/PocketWasm.Unity.dll" "-r:$o/UnityEngine.UI.dll"
  else
    echo "NOT COMPILED: the windows of the samples Event and Windows, for there is no $ui"
  fi
  # As in a project without the package Unity UI. The player lacks Unity's physics too.
  csc "$o/samples-without-ui.dll" "$package/Samples~" "-define:$d$([ "$kind" = player ] || echo ';WASM_SAMPLE_PHYSICS')" "${r[@]}" "-r:$o/PocketWasm.dll" "-r:$o/PocketWasm.Unity.dll"
done
echo "compiled with $(basename "$data"), ${KINDS:-editor and player}, symbols: ${TICKS:-none}"
