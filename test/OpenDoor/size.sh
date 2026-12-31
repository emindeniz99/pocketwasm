#!/usr/bin/env bash
# size.sh: what each of the two doors adds to a small game with a script engine and the real UnityEngine, with Strip Engine Code: ARM64, -Os, zipped, as tools/sizes.py. The large one without and with its link.xml, and the small one with High also with a link.xml, own.xml, that keeps the game's own code.
# What it needs and where it writes: ../../bench/README.md. It is no player: Unity's own C++, which Strip Engine Code makes smaller too, is not counted.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; core="$here/../.."; . "$core/bench/common.sh"; "$bench/unity.sh" >&2
modules="$UNITY/PlaybackEngines/LinuxStandaloneSupport/modules.asset"; ui="$UNITY/Resources/PackageManager/BuiltInPackages/com.unity.ugui/Runtime/UGUI"
[ -f "$modules" ] && [ -d "$ui" ] || { echo "$UNITY is from before unity.sh brought modules.asset and Unity UI: give BENCH a new folder" >&2; exit 2; }
work="$(mktemp -d "$BENCH/build/strip.XXXX")"; engine="$UNITY/PlaybackEngines/LinuxStandaloneSupport/Variations/il2cpp/Managed"; sample="$core/unity/Samples/OpenDoor"
ticks="$(python3 "$core/unity/parts.py" tiny);WASM_GUESTS"; generator="$(generator)"
make() { # NAME DEFINES FILES...: a folder with all DLLs of the game
  local in="$work/$1" more="$2"; shift 2; mkdir "$in"; cp "$engine"/*.dll "$in/"; library "$in" "$ticks"
  # shellcheck disable=SC2046 # one argument per file
  csc "$in" -target:library -unsafe+ "-define:PACKAGE_PHYSICS;PACKAGE_PHYSICS2D;PACKAGE_ANIMATION" "-out:$in/UnityEngine.UI.dll" $(sources "$ui")
  csc "$in" -target:library "-define:$ticks;$more" "$generator" "-out:$in/Assembly-CSharp.dll" "$here/size/Game.cs" "$@"
  # il2cpp makes a program only of an assembly with a Main.
  echo 'static class Start { static void Main() { } }' > "$work/start.cs"; csc "$in" -target:exe "-out:$in/app.exe" "$work/start.cs"
  cp "$UNITY"/MonoBleedingEdge/lib/mono/unityaot-linux/*.dll "$UNITY"/MonoBleedingEdge/lib/mono/unityaot-linux/Facades/*.dll "$in/"
}
# What the editor says of the scenes: the components in them, for the linker, and the classes of Unity's C++.
echo '<linker><assembly fullname="Assembly-CSharp"><type fullname="ShopWindow" preserve="nothing"/><type fullname="Main" preserve="nothing"/></assembly><assembly fullname="UnityEngine.UI"><type fullname="UnityEngine.UI.Text" preserve="nothing"/><type fullname="UnityEngine.UI.Button" preserve="nothing"/></assembly></linker>' > "$work/scenes.xml"
python3 -I - "$work/scenes.json" << 'P'
import json, sys
types = [("Transform", "CoreModule"), ("RectTransform", "CoreModule"), ("GameObject", "CoreModule"), ("Camera", "CoreModule"), ("Canvas", "UIModule"), ("CanvasRenderer", "UIModule")]
json.dump({"typesInScenes": [{"nativeClass": t, "fullManagedTypeName": "UnityEngine." + t, "managedAssemblyName": "UnityEngine.%s.dll" % m, "usedInScenes": ["a.unity"]} for t, m in types], "allNativeTypes": [], "forceIncludeModules": [], "forceExcludeModules": []}, open(sys.argv[1], "w"))
P
link() { # FOLDER LEVEL OUT [link.xml]
  local args=(--out="$3" --search-directory="$1" --dotnetruntime=il2cpp --dotnetprofile=unityaot-linux --use-editor-options --rule-set="$2" --platform=Linux --architecture=x64 --include-link-xml="$work/scenes.xml"
    --enable-engine-module-stripping --engine-modules-asset-file="$modules" --editor-data-file="$work/scenes.json") one
  for one in app.exe Assembly-CSharp.dll UnityEngine.UI.dll PocketWasm.dll; do args+=(--include-unity-root-assembly="$1/$one"); done
  [ -z "${4:-}" ] || args+=(--include-link-xml="$4"); for one in "$1"/*.{exe,dll}; do args+=(--allowed-assembly="$one"); done
  unity UnityLinker "${args[@]}" > "$work/log" 2>&1 || { tail -5 "$work/log" >&2; return 1; }
}
make plain NONE; make small DOOR "$sample/OpenDoor.cs"; make large DOOR "$sample/OpenDoor.cs" "${sample}Large/OpenDoorMore.cs"
export ARCH="${ARCH:-arm64}" OPT="${OPT:--Os}"; [ "$ARCH" = x64 ] || "$bench/arm64.sh" >&2
echo '<linker><assembly fullname="Assembly-CSharp" preserve="all"/></linker>' > "$work/own.xml"
for level in Minimal Experimental; do before=
  hows=("plain" "small" "large" "large ${sample}Large/link.xml"); [ $level = Minimal ] || hows=("plain" "small" "small $work/own.xml" "large" "large ${sample}Large/link.xml")
  for how in "${hows[@]}"; do read -r game xml <<< "$how"; out="$(mktemp -d "$work/$level.XXXX")"
    link "$work/$game" $level "$out/linked" "$xml"
    unity il2cpp --convert-to-cpp --directory="$out/linked" --generatedcppdir="$out/cpp" --data-folder="$out/Data" --dotnetprofile=unityaot-linux --platform=Linux --architecture="$ARCH" --emit-null-checks --enable-array-bounds-check > "$work/log" 2>&1 || { tail -5 "$work/log" >&2; exit 1; }
    python3 "$bench/build.py" "$UNITY/il2cpp" "$out/cpp" "$out" "$BENCH/build/libil2cpp-$ARCH$OPT" "$ARCH" "$BENCH/arm64" > "$work/log" 2>&1 || { grep -m 5 -A 3 'error:' "$work/log" >&2 || tail -5 "$work/log" >&2; exit 1; }
    read -r _ _ program metadata < <(size_of "$out"); total=$((program + metadata)); before="${before:-$total}"
    echo "$level, $game${xml:+ with $(basename "$xml")}: $((total / 1000)) KB zipped, $(((total - before) / 1000)) more"
  done
done
