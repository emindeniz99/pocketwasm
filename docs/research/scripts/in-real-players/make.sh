#!/usr/bin/env bash
# make.sh OUT: three Unity projects that run the programs of bench/programs/Loads.cs in a player: OUT/burst (this core, and WaaS 0.5.0 with Burst), OUT/managed (WaaS without Burst), OUT/compiled (this core, and the same modules as C#).
# For each of them, with Unity 6000.0 or later, which WaaS needs:
#   Unity -batchmode -quit -projectPath OUT/burst -executeMethod Builds.Prepare
#   Unity -batchmode -quit -projectPath OUT/burst -buildTarget Android -executeMethod Builds.Android   (iOS: Builds.Ios)
# and start the app with -engine ours, waas, interpreted or compiled: adb shell am start -n org.wasmtest.bench/com.unity3d.player.UnityPlayerGameActivity -e unity "'-engine waas'"
# Needs git, node, .NET 10 and what bench/modules.sh needs. WaaS (MIT) comes from its own repository, com.unity.burst from Unity. Nothing of them belongs into this repository.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; project="$(cd "$here/../../../.." && pwd)"; mkdir -p "$1"; out="$(cd "$1" && pwd)"; modules="$("$project/bench/modules.sh")"
waas=638df7ce8893c0ebbc843de58d9d132af29e4922 # v0.5.0
if [ ! -d "$out/waas" ]; then git init -q "$out/waas"; git -C "$out/waas" fetch -q --depth 1 https://github.com/ruccho/WaaS.git $waas; git -C "$out/waas" checkout -q FETCH_HEAD; fi
[ -f "$out/games.profile" ] || "$project/tools/to-csharp/bench/profile.sh" "$out/games.profile" > /dev/null
dotnet build "$project/tools/to-csharp" -c Release -v q -nologo -clp:NoSummary > /dev/null
engine() { python3 -I "$here/engine.py" "$project/bench/programs" "$3" "$2" "$out/$1/Assets/Bench/$2.cs"; } # project, name, adaptor
for p in burst managed compiled; do
  g="$out/$p"; mkdir -p "$g/Assets/Bench/Resources" "$g/Assets/Editor" "$g/Packages" "$g/ProjectSettings"
  cp "$here/Bench.cs" "$g/Assets/Bench/"; cp "$here/Builds.cs" "$g/Assets/Editor/"
  cp "$modules/plain.wasm" "$g/Assets/Bench/Resources/plain.bytes"; cp "$modules/quickjs-alone.wasm" "$g/Assets/Bench/Resources/quickjs.bytes"; cp "$project/bench/programs/games.js" "$g/Assets/Bench/Resources/games.txt"
  packages=""; [ $p = compiled ] || packages+="\"com.ruccho.waas\": \"file:$out/waas/WaaS.Unity/Packages/com.ruccho.waas\", "; [ $p != burst ] || packages+='"com.unity.burst": "1.8.31", '
  echo "{\"dependencies\": {$packages\"com.unity.modules.imageconversion\": \"1.0.0\", \"com.unity.modules.imgui\": \"1.0.0\", \"com.unity.modules.jsonserialize\": \"1.0.0\", \"com.unity.modules.uielements\": \"1.0.0\", \"com.unity.modules.unitywebrequest\": \"1.0.0\"}}" > "$g/Packages/manifest.json"
  [ $p = managed ] || node "$project/unity/stage.mjs" "$g/Packages/com.emindeniz99.csharp-wasm-core" > /dev/null
  case $p in burst) echo BENCH_OURS\;BENCH_WAAS ;; managed) echo BENCH_WAAS ;; compiled) echo BENCH_COMPILED\;WASM_COMPILED ;; esac > "$g/defines.txt"
done
# The one DLL that WaaS's page on its installation asks for.
. "$project/bench/common.sh"; unsafe="$(package system.runtime.compilerservices.unsafe 6.0.0 6c41b53e70e9eee298cff3a02ce5acdd15b04125589be0273f0566026720a762)/lib/netstandard2.0/System.Runtime.CompilerServices.Unsafe.dll"
for p in burst managed; do mkdir -p "$out/$p/Assets/Plugins"; cp "$unsafe" "$out/$p/Assets/Plugins/"; done
engine burst ours Ours.cs; engine burst waas Waas.cs; engine managed waas Waas.cs; engine compiled interpreted Ours.cs; engine compiled compiled Ours.cs
c="$out/compiled/Assets/Compiled"; mkdir -p "$c"; echo '{"reference": "WasmCore"}' > "$c/WasmCore.asmref"; tool="$project/tools/to-csharp/bin/Release/net10.0/to-csharp.dll"
dotnet "$tool" "$modules/plain.wasm" "$c/Plain.cs" -class Plain; dotnet "$tool" "$modules/quickjs-alone.wasm" "$c/Quick.cs" -class Quick -profile "$out/games.profile" -share 99
for f in "$c"/*.cs; do { echo '#if WASM_COMPILED'; cat "$f"; echo; echo '#endif'; } > "$f.part"; mv "$f.part" "$f"; done
