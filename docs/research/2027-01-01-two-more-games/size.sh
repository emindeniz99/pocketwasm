#!/usr/bin/env bash
# size.sh: what the world in 3D adds to an app that has the sample Script Games: a game for ARM64 with Android's -Os, by the il2cpp of Unity 6000.0, machine code and metadata, each zipped. Unity's own C++ is not in it, and PhysX neither: that is a module of Unity, which a game with physics has already.
# LEVELS: Minimal and Experimental, which Unity calls High. What it needs: bench/README.md. Some minutes.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; . "$here/../../../bench/common.sh"; export ARCH=arm64 OPT=-Os; "$bench/unity.sh"; "$bench/arm64.sh"
work="$(mktemp -d "$BENCH/build/games.XXXX")"; trap 'rm -rf "$work"' EXIT; dll="$work/dll"; mkdir -p "$dll/engine"
ticks="$(python3 "$project/unity/parts.py" tiny);WASM_GUESTS;WASM_NO_GUEST_PLUGINS;WASM_SECOND_SWITCH"
"$project/unity/stage.sh" "$work/package" > /dev/null
for one in CoreModule SharedInternalsModule UnityWebRequestModule TextRenderingModule AudioModule InputLegacyModule JSONSerializeModule PhysicsModule; do cp "$UNITY/PlaybackEngines/LinuxStandaloneSupport/Variations/il2cpp/Managed/UnityEngine.$one.dll" "$dll/engine/"; done
ONLY=package TICKS="$ticks" KINDS=player "$project/unity/unity-csc.sh" "$UNITY" "$work/package" "$work/csc" > /dev/null; mv "$work"/csc/player/PocketWasm*.dll "$dll/"
# A game that has sprites, texts, sounds, a finger and saved data already, as nearly each one has. Without them the C# of Unity's own modules would count for the host.
cat > "$work/Uses.cs" <<'C'
using UnityEngine;
public class Uses : MonoBehaviour
{
    void Update()
    {
        var o = new GameObject("o");
        o.AddComponent<SpriteRenderer>().sprite = Sprite.Create(new Texture2D(2, 2), new Rect(0, 0, 2, 2), new Vector2(0, 0));
        o.AddComponent<TextMesh>().text = JsonUtility.ToJson(this) + PlayerPrefs.GetString("a", "");
        o.AddComponent<AudioSource>().PlayOneShot(AudioClip.Create("a", 100, 1, 22050, false), 1);
        if (Input.GetMouseButton(0) || Input.GetKey(KeyCode.A))
            Camera.main.orthographic = true;
    }
}
C
of() { # NAME LEVEL DEFINES FILE..: zipped bytes. The code of the app stays whole, as in Unity below the level High
  local name="$1" level="$2" more="$3" out; shift 3
  { echo "-define:WASM;$ticks;$more"; echo "-analyzer:$work/package/Runtime/Analyzers/PocketWasm.Guests.Generator.dll"; echo "$project/unity/Size/Program.cs"; printf '%s\n' "$@"; } > "$work/$name.rsp"
  out="$(il2cpp "games-$name" "$dll" "@$work/$name.rsp" "$level")"; size_of "$out" | awk '{ print $3 + $4 }'; rm -r "${out:?}"
}
mapfile -t host < <(sources "$work/package/Samples~/ScriptGames" | grep -v /Checks.cs)
# The host as it was before both games, for comparison.
mkdir "$work/before"; git -C "$project" archive "${BEFORE:-072ff9b2}" unity/Samples/ScriptGames | tar x -C "$work/before"; mapfile -t old < <(sources "$work/before/unity")
for level in ${LEVELS:-Minimal Experimental}; do
  z=$(of before "$level" NONE "$work/Uses.cs" "${old[@]}"); a=$(of uses "$level" NONE "$work/Uses.cs"); b=$(of host "$level" NONE "$work/Uses.cs" "${host[@]}"); c=$(of world "$level" WASM_SAMPLE_PHYSICS "$work/Uses.cs" "${host[@]}")
  echo "$level: the host before $((z - a)), now without physics $((b - a)); with the world in 3D $((c - b)) more, the C# of Unity for physics in it"
done
for one in topple.js sand.lua; do f="$project/unity/Samples/ScriptGames/Resources/$one.txt"; echo "$one: $(wc -l < "$f") lines, $(wc -c < "$f") bytes, zipped $(gzip -9c "$f" | wc -c)"; done
