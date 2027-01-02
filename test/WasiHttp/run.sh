#!/usr/bin/env bash
# run.sh [js]: wasi:http 0.2 and 0.3 with the plugins of plugins/components and src/PocketWasm/WasiHttp.cs: what the rules stop, damaged files, the official tests that need no server, and two Rust programs with the crate wstd for both versions, once with a server on this machine: asks, also with the plugins of before, and pieces, whose answers come in pieces.
# js: also a program in JavaScript with fetch, which ComponentizeJS makes (npm, 150 MB). FILL=1: only makes the files, and prints their folder. WASMTIME: the program of that name, to compare what it says.
# Needs clang with lld, wasm-tools, and for the Rust program cargo with the targets wasm32-wasip2 and wasm32-wasip3. What cannot be built is NOT TRIED.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; cache="${TESTS:-$HOME/.cache/pocketwasm-tests}"; mkdir -p "$cache"; out="$(mktemp -d "$cache/http.XXXX")"; programs="$here/programs"; not=(); all=()
for one in wasi2 wasi3 wasi2http http3; do "$here/../../plugins/components/build.sh" $one "$out/$one.wasm" & all+=($!); done; for one in "${all[@]}"; do wait "$one"; done
rust() { (cd "$programs/rust"; for t in 2 3; do CARGO_TARGET_DIR="$cache/http-rust" cargo build -q --release --locked --target wasm32-wasip$t || exit 1; for one in asks pieces; do cp "$cache/http-rust/wasm32-wasip$t/release/$one.wasm" "$out/$one$t.wasm"; done; done); }
rust 2> "$out/rust.txt" || { not+=(rust); echo "NOT TRIED rust:"; tail -5 "$out/rust.txt" | cut -c1-300; }
# They were built for the last draft of 0.3.0, whose interfaces are those of 0.3.0.
three="$(python3 "$here/../ComponentPrograms/prepare.py" 2> /dev/null)/three"
for one in fields request response; do wasm-tools print "$three/http-$one.wasm" | sed 's/0\.3\.0-rc-2026-03-15/0.3.0/g' | wasm-tools parse - -o "$out/http-$one.wasm"; done; : > "$out/nothing.txt"
# Plugins that players have already ask for whole answers, and a whole one has a limit.
sed 's/^too large: .*/too large: error ErrorCode::HttpResponseBodySize/' "$programs/rust/asks.txt" > "$out/asks-before.txt"
if [ "${1:-}" = js ]; then
  jco="$cache/jco-1.44.0"; [ -d "$jco/node_modules/@bytecodealliance/jco" ] || { mkdir -p "$jco"; echo '{}' > "$jco/package.json"; npm install --prefix "$jco" --silent --no-audit --no-fund @bytecodealliance/jco@1.44.0 @bytecodealliance/componentize-js@0.25.1; }
  "$jco/node_modules/.bin/jco" componentize "$programs/js/asks.js" --wit "$programs/js/wit" -n asks -o "$out/asks-js.wasm" > "$out/js.txt" 2>&1 || { not+=(js); echo "NOT TRIED js:"; tail -5 "$out/js.txt" | cut -c1-300; }
fi
[ -z "${FILL:-}" ] || { echo "$out"; exit 0; }
dotnet build "$here" -c Release -v q -nologo -clp:NoSummary -o "$out/program" > "$out/build.txt" || { grep -m 10 error "$out/build.txt" | sort -u; exit 1; }
# UNITY: Editor/Data of Unity, which bench/unity.sh brings: the parts for Unity compile with its compiler and assemblies.
UNITY="${UNITY:-${BENCH:-$HOME/.cache/pocketwasm-bench}/unity}"
if [ -d "$UNITY/Managed/UnityEngine" ]; then
  refs=("-r:$UNITY/NetStandard/ref/2.1.0/netstandard.dll"); while read -r dll; do refs+=("-r:$dll"); done < <(find -L "$UNITY/NetStandard/compat/2.1.0/shims" "$UNITY/Managed/UnityEngine" -name '*.dll' ! -name 'UnityEditor*')
  csc() { DOTNET_ROLL_FORWARD=LatestMajor dotnet "$UNITY/DotNetSdkRoslyn/csc.dll" -nologo -noconfig -nostdlib -target:library -langversion:9.0 -warnaserror+ -nowarn:1701,1702 "${refs[@]}" "-define:UNITY_5_3_OR_NEWER;UNITY_2021_3_OR_NEWER;$way" "$@"; }
  # With the loader for components, and with only what the converter needs.
  for way in WASM_COMPONENTS WASM_CONVERTED; do csc "-out:$out/package.dll" "$here"/../../src/PocketWasm/*.cs "$here"/../../src/PocketWasm.Components/*.cs; csc "-out:$out/game.dll" "-r:$out/package.dll" "$here"/../../src/PocketWasm/Checks.cs "$here"/../../plugins/components/host/*.cs; done
  echo "http: the parts for Unity compile"
fi
APP="dotnet $out/program/wasihttp.dll" NOT="${not[*]}" REAL=real "$here/each.sh" "$out"
"$here/addresses.sh" "$out/program/wasihttp.dll" "$out"
if [ -n "${WASMTIME:-}" ] && [ -f "$out/asks2.wasm" ]; then
  dotnet "$out/program/wasihttp.dll" serve > "$out/serve.txt" & server=$!; until [ -s "$out/serve.txt" ]; do sleep 0.1; done; at="$(cat "$out/serve.txt")"
  "$WASMTIME" run -S http "$out/asks2.wasm" "$at" "${at/127.0.0.1/localhost}" > "$out/wasmtime.txt" 2>&1 || true; kill $server
  echo "wasmtime has no such rules and sends bodies in parts, which this server does not read. It says otherwise:"; diff "$out/wasmtime.txt" "$programs/rust/asks.txt" || true
fi
