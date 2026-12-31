#!/usr/bin/env bash
# size.sh: what the sample Windows adds to an app that runs scripts already: a game for ARM64 with Android's -Os, by the il2cpp of Unity 6000.0, machine code and metadata, each zipped. Unity's own C++ is not in it, and TextMeshPro neither.
# LEVELS: Minimal and Experimental, which Unity calls High. Unity UI comes from Unity's registry, in the one version that is there as a file. What it needs else: bench/README.md. Some minutes.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; . "$here/../../../bench/common.sh"; export ARCH=arm64 OPT=-Os; "$bench/unity.sh"; "$bench/arm64.sh"
work="$(mktemp -d "$BENCH/build/windows.XXXX")"; trap 'rm -rf "$work"' EXIT; dll="$work/dll"; mkdir -p "$dll/engine" "$work/ui"
curl -sSfL -o "$work/ui.tgz" https://download.packages.unity.com/com.unity.ugui/-/com.unity.ugui-3.0.0-exp.4.tgz
echo "e7b7f87f1a79c3c94e4b9c489acf6ad45cde93a0410b1d4615de378578e9d027  $work/ui.tgz" | sha256sum -c --quiet; tar xzf "$work/ui.tgz" -C "$work/ui" package/Runtime/UGUI
ticks="$(python3 "$project/unity/parts.py" tiny);WASM_GUESTS;WASM_NO_GUEST_PLUGINS;WASM_SECOND_SWITCH"
"$project/unity/stage.sh" "$work/package" > /dev/null
for one in "$UNITY"/PlaybackEngines/LinuxStandaloneSupport/Variations/il2cpp/Managed/UnityEngine.*Module.dll; do cp "$one" "$dll/engine/"; done
UI="$work/ui/package/Runtime" TICKS="$ticks" KINDS=player "$project/unity/unity-csc.sh" "$UNITY" "$work/package" "$work/csc" > /dev/null
mv "$work"/csc/player/PocketWasm*.dll "$dll/"; mv "$work/csc/player/UnityEngine.UI.dll" "$dll/engine/"
# A game that has windows of its own, as nearly each one has. Without it the C# of Unity UI would count for the sample.
cat > "$work/Uses.cs" <<'C'
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
public class Uses : MonoBehaviour
{
    void Update()
    {
        var o = new GameObject("o", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(CanvasGroup), typeof(EventSystem), typeof(StandaloneInputModule), typeof(ScrollRect), typeof(VerticalLayoutGroup));
        o.AddComponent<Text>().text = Input.GetKeyDown(KeyCode.Escape) + "";
        o.AddComponent<Image>().sprite = Resources.Load<Sprite>("a");
        o.AddComponent<Button>().onClick.AddListener(() => Destroy(Instantiate(o, transform, false)));
        o.AddComponent<Toggle>().onValueChanged.AddListener(on => o.SetActive(on));
        o.AddComponent<Slider>().onValueChanged.AddListener(value => o.GetComponent<Animator>().Play("a", 0, value));
        o.AddComponent<InputField>().onEndEdit.AddListener(words => o.GetComponent<Animation>().Play(words));
    }
}
C
of() { # NAME LEVEL LINK FILE..: zipped bytes. The code of the app stays whole, as in Unity below the level High
  local name="$1" level="$2" link="$3" out; shift 3
  { echo "-define:WASM;$ticks;WASM_SAMPLE_UI;WASM_SAMPLE_BUNDLES"; echo "-analyzer:$work/package/Runtime/Analyzers/PocketWasm.Guests.Generator.dll"; echo "$project/unity/Size/Program.cs"; printf '%s\n' "$@"; } > "$work/$name.rsp"
  out="$(il2cpp "windows-$name" "$dll" "@$work/$name.rsp" "$level" "$link")"; size_of "$out" | awk '{ print $3 + $4 }'; rm -r "${out:?}"
}
mapfile -t all < <(sources "$work/package/Samples~/Windows" | grep -v /Checks.cs)
for level in ${LEVELS:-Minimal Experimental}; do
  a=$(of plain "$level" ""); b=$(of uses "$level" "" "$work/Uses.cs"); c=$(of sample "$level" "" "$work/Uses.cs" "${all[@]}"); d=$(of link "$level" "$work/package/Samples~/Windows/link.xml" "$work/Uses.cs" "${all[@]}")
  echo "$level: the C# of Unity UI in a game with windows of its own $((b - a)); the sample $((c - b)) more; what its link.xml keeps $((d - c)) more"
done
