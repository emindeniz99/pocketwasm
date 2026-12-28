#!/usr/bin/env bash
# make.sh PROJECT: writes the Unity project of Night.cs into a new folder. Then, with Unity 6000.0 or later:
#   Unity -batchmode -quit -projectPath PROJECT -buildTarget Android -executeMethod NightEditor.Prepare
#   NIGHT_ID=org.wasmtest.night NIGHT_OUT=night.apk Unity -batchmode -quit -projectPath PROJECT -buildTarget Android -executeMethod NightEditor.Android
# Install the app, and start night.sh on the phone. Needs node, wasm-tools and what tools/scripts needs.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; project="${PROJECT:-$(cd "$here/../../.." && pwd)}"; tools="$project/tools/scripts"; export NODE_NO_WARNINGS=1
[ ! -e "${1:?make.sh PROJECT}" ] || { echo "$1 is there already" >&2; exit 1; }
mkdir -p "$1/Assets/Editor" "$1/Assets/Resources/events" "$1/Assets/Game" "$1/Packages"; g="$(cd "$1" && pwd)"; r="$g/Assets/Resources"
[ -d "$tools/node_modules/jz" ] || npm ci --prefix "$tools" --ignore-scripts --no-audit --no-fund >&2
node "$project/unity/stage.mjs" "$g/Packages/com.emindeniz99.csharp-wasm-core" > /dev/null
cp "$here"/{Night,Bare,Parts}.cs "$g/Assets/"; cp "$here/NightEditor.cs" "$g/Assets/Editor/"; echo '<linker><assembly fullname="Assembly-CSharp" preserve="all"/></linker>' > "$g/Assets/link.xml"
cp "$project"/samples/scripts/host/{EventHost,EventBlocks,EventViews,EventOutside,EventStage,EventOrder,UnityGame,UnityEvents,DemoGame}.cs "$tools"/csharp/{Script,JzScript,Utf8}.cs "$project/src/WasmCore/Checks.cs" "$project/unity/Samples/Orbit/OrbitSample.cs" "$g/Assets/Game/"
cp "$project"/samples/scripts/pictures/*.png "$r/events/"; cp "$project"/unity/Samples/Orbit/Resources/orbit* "$r/"; cp "$project"/plugins/guests/engines/{lua,quickjs}.wasm "$project/plugins/files/files.wasm" "$r/"
for one in "$here"/*.wat; do wasm-tools parse "$one" -o "$r/$(basename "$one" .wat).wasm"; done
for event in offer daily wheel questions hunt; do node "$tools/build.mjs" "$project/samples/scripts/templates/$event.ts" -o "$r/$event.wasm" > /dev/null; done
# What the panel writes beside a module, as unity/Trial/files.py has it.
python3 -I - "$project/samples/scripts/templates/" "$r" <<'P'
import json, re, sys
for event in ("offer", "daily", "wheel", "questions", "hunt"):
    at = sys.argv[1] + event
    start = {k: v["default"] for k, v in json.load(open(at + ".schema.json", encoding="utf-8"))["properties"].items()}
    asks = re.search(r'import \{([^}]*)\} from "game"', open(at + ".ts", encoding="utf-8").read())[1].split(",")
    about = {"name": event, "begins": "", "ends": "", "start": json.dumps(start, ensure_ascii=False), "startIs": "json", "functions": [f.strip() for f in asks if not f.strip().startswith("type ")]}
    json.dump(about, open(sys.argv[2] + "/" + event + "-about.json", "w", encoding="utf-8"), ensure_ascii=False, separators=(",", ":"))
P
python3 - > "$g/Packages/manifest.json" <<'P'
import json
parts = "animation audio imageconversion imgui jsonserialize particlesystem physics uielements unitywebrequest unitywebrequesttexture".split()
print(json.dumps({"dependencies": {"com.unity.modules." + p: "1.0.0" for p in parts}}, indent=2))
P
echo "$g"
