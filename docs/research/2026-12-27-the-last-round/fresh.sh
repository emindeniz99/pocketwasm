#!/usr/bin/env bash
# fresh.sh OUT: the two Unity projects of Fresh.cs, OUT/guests and OUT/tiny. Then, with Unity 6000.0 or later, for each:
#   Unity -batchmode -quit -projectPath OUT/guests -buildTarget Android -executeMethod FreshEditor.Guests   (tiny: FreshEditor.Tiny)
#   FRESH_ID=org.wasmtest.fresh FRESH_OUT=fresh.apk Unity -batchmode -quit -projectPath OUT/guests -buildTarget Android -executeMethod FreshEditor.Android   (iOS: FreshEditor.Ios)
# Start the app of tiny three times: the second and the third one look for what the first one saved. The lines are FRESH in the log, and in fresh.txt of the app. Needs node, wasm-tools and what tools/scripts needs.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; project="$(cd "$here/../../.." && pwd)"; tests="$project/test/Guests"; mkdir -p "$1"; out="$(cd "$1" && pwd)"; tools="$project/tools/scripts"; export NODE_NO_WARNINGS=1
[ -d "$tools/node_modules/jz" ] || npm ci --prefix "$tools" --ignore-scripts --no-audit --no-fund >&2
for one in guests tiny; do
  g="$out/$one"; [ ! -e "$g" ] || { echo "$g is there already" >&2; exit 1; }
  mkdir -p "$g/Assets/Editor" "$g/Assets/Resources" "$g/Packages"; node "$project/unity/stage.mjs" "$g/Packages/com.emindeniz99.csharp-wasm-core" > /dev/null
  cp "$here/Fresh.cs" "$g/Assets/"; cp "$here/FreshEditor.cs" "$g/Assets/Editor/"
  modules=(animation audio imageconversion imgui jsonserialize particlesystem physics uielements unitywebrequest unitywebrequesttexture)
  { echo '{"dependencies": {'; printf '"com.unity.modules.%s": "1.0.0",\n' "${modules[@]}" | sed '$s/,$//'; echo '}}'; } > "$g/Packages/manifest.json"
done
r="$out/guests/Assets/Resources"; wasm-tools parse "$tests/gone.wat" -o "$r/gone.wasm"; "$tests/shapes.sh" "$r" "$(command -v wasm-tools)"; cp "$project/plugins/guests/engines/lua.wasm" "$r/"
# The plugin of words.wat, without the function of the game of its test.
python3 -I - "$tests/words.wat" "$out/words.wat" <<'P'
import sys
text = open(sys.argv[1]).read()
one = '  (import "guest:kinds/kinds" "broken" (func $broken (result i32)))\n'
assert text.count(one) == 1
memory = '  (memory (export "memory") 2)\n'
assert text.count(memory) == 1
text = text.replace(one, "").replace(memory, memory + "  (func $broken (result i32) (i32.const 0))\n")
open(sys.argv[2], "w").write(text)
P
wasm-tools parse "$out/words.wat" -o "$r/words.wasm"
g="$out/tiny/Assets"; mkdir "$g/Game"; cp "$project"/samples/scripts/host/{EventHost,EventBlocks,EventViews,EventOutside,EventStage,EventOrder,UnityGame,UnityEvents,DemoGame}.cs "$tools"/csharp/{Script,JzScript,Utf8}.cs "$project/src/WasmCore/Checks.cs" "$g/Game/"
node "$tools/build.mjs" "$project/samples/scripts/templates/daily.ts" -o "$g/Resources/daily.wasm" > /dev/null
# What the panel writes beside a module, as unity/Trial/files.py has it.
python3 -I - "$project/samples/scripts/templates" "$g/Resources/daily-about.json" <<'P'
import json, re, sys
at = sys.argv[1] + "/daily"
start = {k: v["default"] for k, v in json.load(open(at + ".schema.json", encoding="utf-8"))["properties"].items()}
asks = re.search(r'import \{([^}]*)\} from "game"', open(at + ".ts", encoding="utf-8").read())[1].split(",")
about = {"name": "daily", "begins": "", "ends": "", "start": json.dumps(start, ensure_ascii=False), "startIs": "json", "functions": [f.strip() for f in asks if not f.strip().startswith("type ")]}
json.dump(about, open(sys.argv[2], "w", encoding="utf-8"), ensure_ascii=False, separators=(",", ":"))
P
echo "$out/guests $out/tiny"
