#!/usr/bin/env bash
# run.sh: the sample on .NET. Needs the SDK of .NET 10, node, and our JavaScript engine in C#, which is not public yet: JS_ENGINE is the folder src/JsEngine of it, usually ../csharp-js-engine/src/JsEngine beside this project.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; project="$here/../.."; engine="${JS_ENGINE:-$project/../csharp-js-engine/src/JsEngine}"
[ -d "$engine" ] || { echo "This sample needs our JavaScript engine in C#, which is not public yet. JS_ENGINE names the folder of its sources."; exit 1; }
export JsEngine="$(cd "$engine" && pwd)" # two-engines.csproj reads it
modules="$("$project/bench/modules.sh")"; mkdir -p "$HOME/.cache/csharp-wasm-core-tests"; out="$(mktemp -d "$HOME/.cache/csharp-wasm-core-tests/sample.XXXX")"
mkdir "$out/cache"
# What the machine that builds a game does once: a key, whose public half goes into the game, and a signature for each module.
node "$project/tools/sign.mjs" new-key "$out/key.pem" | sed -n 's/^base64: //p' > "$out/key.txt"
node "$project/tools/sign.mjs" "$out/key.pem" quickjs 1 "$modules/quickjs.wasm" "$out/quickjs.wasm"
dotnet build "$here" -c Release -v q -nologo -clp:NoSummary '-p:Ticks="WASM_SIGNATURES"' -o "$out/program" > "$out/build.txt" || { grep -m 10 error "$out/build.txt" | sort -u; exit 1; }
dotnet "$out/program/two-engines.dll" "$out/key.txt" "$out/quickjs.wasm" "$here/shop.js" "$out/cache"
