#!/usr/bin/env bash
# make.sh OUT http://ADDRESS:PORT/: writes OUT/app, a Unity project with the kit of docs/live-game.md and the sample Phone.cs, and beside it a key and the plugins for play.sh. ADDRESS: this computer in the local network, where play.sh starts server.py. Then, with Unity 6000.0 or later, for Android or iOS:
#   LIVE_TICKS="$(cat OUT/ticks.txt)" Unity -batchmode -quit -projectPath OUT/app -buildTarget Android -executeMethod LiveEditor.Prepare
#   LIVE_OUT=live.apk Unity -batchmode -quit -projectPath OUT/app -buildTarget Android -executeMethod LiveEditor.Build
# Install the app, then: KIT=the project DEVICE=the device play.sh android OUT/moto. ios: OTHER names an app that may come to the front meanwhile, and somebody has to allow the local network on the device.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; p="$(cd "$here/../../.." && pwd)"; [ ! -e "${1:?make.sh OUT ADDRESS}/app" ] || { echo "$1/app is there already" >&2; exit 1; }
mkdir -p "$1"/app/{Assets/Editor,Assets/Resources,Packages,ProjectSettings} "$1/plugins"; x="$(cd "$1" && pwd)"; g="$x/app"
node "$p/unity/stage.mjs" "$g/Packages/com.emindeniz99.csharp-wasm-core" > /dev/null
echo '{"dependencies": {"com.unity.modules.androidjni": "1.0.0", "com.unity.modules.imgui": "1.0.0", "com.unity.modules.jsonserialize": "1.0.0", "com.unity.modules.unitywebrequest": "1.0.0"}}' > "$g/Packages/manifest.json"
echo "The ticks come from ticks.txt." > "$g/ProjectSettings/WebAssembly.txt"
cp "$p"/samples/live-game/{LivePlan,LivePlugins}.cs "$p/src/WasmCore/Checks.cs" "$p/unity/Samples/JavaScript/Phone.cs" "$here/Live.cs" "$g/Assets/"; cp "$here/LiveEditor.cs" "$g/Assets/Editor/"; cp "$p/plugins/guests/engines/quickjs.wasm" "$g/Assets/Resources/"
awk '/^```csharp ShopPrices.cs/ { on = 1; next } /^```/ { on = 0 } on' "$p/docs/live-game.md" > "$g/Assets/ShopPrices.cs"
key="$(node "$p/tools/sign.mjs" new-key "$x/key.pem" | sed -n 's/^base64: //p')"; printf '%s\n%s\n' "${2:?make.sh OUT ADDRESS}" "$key" > "$g/Assets/Resources/where.txt"
shop() { wasm-tools parse -o "$x/plugins/$1.wasm" - <<< "(module (memory 1) (func (export \"start\") $3) (func (export \"frame\") $4) (func (export \"price\") (param i32) (result i32) i32.const $2))"; }
shop good 100 "" ""; shop better 200 "" ""; shop best 300 "" ""; shop traps 1 unreachable ""; shop later 2 "" unreachable; shop forever 3 "loop br 0 end" ""; shop memory 4 "loop i32.const 16 memory.grow i32.const -1 i32.ne br_if 0 end unreachable" ""
# Tiny, with signed modules, one class for all guests, and WASI, without which QuickJS does not start.
echo "$(python3 "$p/unity/parts.py" tiny | sed 's/WASM_NO_WASI;//');WASM_SIGNATURES;WASM_GUESTS" > "$x/ticks.txt"; echo "$x"
