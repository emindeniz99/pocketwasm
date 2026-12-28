#!/usr/bin/env bash
# run.sh: the kit for a live game, played on the stand-in for Unity: what docs/live-game.md says can go wrong, each line of it. Needs the SDK of .NET 10, node and wasm-tools. Half a minute.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; core="$here/../.."; cache="${TESTS:-$HOME/.cache/csharp-wasm-core-tests}"; mkdir -p "$cache"; out="$(mktemp -d "$cache/live-game.XXXX")"; mkdir -p "$out/modules" "$out/run/persistent"
command -v wasm-tools > /dev/null || export PATH="$PATH:$HOME/.cache/tools/cargo/bin"
# A shop: price(), and what its start and its frame do.
shop() { wasm-tools parse -o "$out/modules/$1.wasm" - <<< "(module (memory 1) (func (export \"start\") $3) (func (export \"frame\") $4) (func (export \"price\") (param i32) (result i32) local.get 0 i32.eqz if unreachable end i32.const $2))"; }
shop good 100 "" ""; shop better 200 "" ""; shop best 300 "" ""
shop traps 1 unreachable ""; shop later 2 "" unreachable; shop forever 3 "loop br 0 end" ""
shop memory 4 "loop i32.const 16 memory.grow i32.const -1 i32.ne br_if 0 end unreachable" ""
wasm-tools parse -o "$out/modules/wants.wasm" - <<< '(module (import "game" "gift" (func $gift)) (func (export "start") call $gift) (func (export "frame")) (func (export "price") (param i32) (result i32) i32.const 5))'
# Threads, which no app has without a define of its own.
wasm-tools parse -o "$out/modules/threads.wasm" - <<< '(module (memory 1 1 shared) (func (export "start") i32.const 0 i32.atomic.load drop) (func (export "frame")) (func (export "price") (param i32) (result i32) i32.const 6))'
printf 'no module' > "$out/modules/damaged.wasm"
node "$core/tools/sign.mjs" new-key "$out/key.pem" | sed -n 's/^base64: //p' | tr -d '\n' > "$out/key.txt"
# The class of the page, as it stands there.
mkdir "$out/page"; awk '/^```csharp ShopPrices.cs/ { on = 1; next } /^```/ { on = 0 } on' "$core/docs/live-game.md" > "$out/page/ShopPrices.cs"
dotnet build "$here/test" "-p:Page=$out/page/ShopPrices.cs" -c Release -v q -nologo -clp:NoSummary -o "$out/bin" > "$out/build.txt" || { grep -m 10 error "$out/build.txt" | sort -u >&2; exit 1; }
code=0; (cd "$out/run" && dotnet "$out/bin/live.dll" "$out" "$here/publish.mjs") > "$out/said.txt" || code=1
echo "what the team reads:"; node "$core/tools/scripts/reports.mjs" "$out/failed.txt" | sed 's/^/  /'
cat "$out/said.txt"; exit $code
