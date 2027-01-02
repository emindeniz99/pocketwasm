#!/usr/bin/env bash
# run.sh: the kit for a live game, played on the stand-in for Unity: what docs/live-game.md says can go wrong, each line of it. Needs the SDK of .NET 10, node, pnpm, wasm-tools, and cargo with the target wasm32-unknown-unknown. Half a minute.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; core="$here/../.."; cache="${TESTS:-$HOME/.cache/pocketwasm-tests}"; mkdir -p "$cache"; out="$(mktemp -d "$cache/live-game.XXXX")"; mkdir -p "$out/modules" "$out/run/persistent"
[ -d "$core/tools/scripts/node_modules/jz" ] || pnpm --dir "$core/tools/scripts" install --frozen-lockfile >&2
command -v wasm-tools > /dev/null || export PATH="$PATH:$HOME/.cache/tools/cargo/bin"
# A shop: price(), and what its start and its frame do.
shop() { wasm-tools parse -o "$out/modules/$1.wasm" - <<< "(module (memory 1) (func (export \"start\") $3) (func (export \"frame\") $4) (func (export \"price\") (param i32) (result i32) local.get 0 i32.eqz if unreachable end i32.const $2))"; }
shop good 100 "" ""; shop better 200 "" ""; shop best 300 "" ""
shop traps 1 unreachable ""; shop later 2 "" unreachable; shop forever 3 "loop br 0 end" ""
shop memory 4 "loop i32.const 16 memory.grow i32.const -1 i32.ne br_if 0 end unreachable" ""
wasm-tools parse -o "$out/modules/wants.wasm" - <<< '(module (import "game" "gift" (func $gift)) (func (export "start") call $gift) (func (export "frame")) (func (export "price") (param i32) (result i32) i32.const 5))'
# One file for apps of different ages: it asks, in both forms of a question. The second one asks and does not look at the answer, and the third asks for what gives a boss.
asks() { wasm-tools parse -o "$out/modules/$1.wasm" - <<< "(module (import \"game\" \"HAS-gift\" (func \$has (result i32))) (import \"game\" \"gift\" (func \$gift)) (import \"game\" \"[static]hero.HAS-fly\" (func \$flies (result i32))) (import \"game\" \"[method]hero.fly\" (func \$fly (param i32))) (func (export \"start\") $2) (func (export \"frame\")) (func (export \"price\") (param i32) (result i32) call \$has if call \$gift i32.const 50 return end call \$flies if i32.const 1 call \$fly i32.const 51 return end i32.const 40))"; }; asks asks ""; asks hasty 'call $has drop call $gift'
wasm-tools parse -o "$out/modules/boss.wasm" - <<< '(module (import "game" "HAS-boss" (func $has (result i32))) (import "game" "boss" (func $boss (result i32))) (import "game" "[method]boss.hit" (func $hit (param i32))) (import "game" "[resource-drop]boss" (func $drop (param i32))) (func (export "start")) (func (export "frame")) (func (export "price") (param i32) (result i32) call $has if call $boss call $hit call $boss call $drop i32.const 60 return end i32.const 41))'
# What it calls before it breaks.
wasm-tools parse -o "$out/modules/calls.wasm" - <<'M'
(module (import "game" "pay" (func $pay (param i32 i64) (result i32))) (import "game" "place" (func $place (param f64 f32))) (import "game" "log-in" (func $in (param i32 i32) (result i32))) (import "game" "refuses" (func $no (param i32)))
  (memory 20)
  (func $many (export "many") (local $i i32)
    (loop $more (drop (call $pay (local.get $i) (i64.const 5))) (br_if $more (i32.lt_s (local.tee $i (i32.add (local.get $i) (i32.const 1))) (i32.const 40)))))
  (func (export "start") call $many
    (drop (call $pay (i32.const -30) (i64.const 4512345678901234))) (call $place (f64.const 41.00824) (f32.const 0.5)) (drop (call $in (i32.const 1048600) (i32.const 11))) (call $no (i32.const 7)))
  (func (export "frame")) (func (export "price") (param i32) (result i32) i32.const 7))
M
wasm-tools parse -o "$out/modules/pays.wasm" - <<< '(module (import "game" "pay" (func $pay (param i32 i64) (result i32))) (func (export "start") (drop (call $pay (i32.const 99) (i64.const 1)))) (func (export "frame")) (func (export "price") (param i32) (result i32) i32.const 8))'
# Threads, which no app has without a define of its own.
wasm-tools parse -o "$out/modules/threads.wasm" - <<< '(module (memory 1 1 shared) (func (export "start") i32.const 0 i32.atomic.load drop) (func (export "frame")) (func (export "price") (param i32) (result i32) i32.const 6))'
# Six megabytes, and some 6 million steps at the start.
wasm-tools parse -o "$out/modules/large.wasm" - <<< '(module (memory 96) (func (export "start")) (func (export "frame")) (func (export "price") (param i32) (result i32) i32.const 6))'
shop busy 9 "(local i32) (loop (br_if 0 (i32.lt_s (local.tee 0 (i32.add (local.get 0) (i32.const 1))) (i32.const 3000000))))" ""
# As much in each price.
wasm-tools parse -o "$out/modules/thinks.wasm" - <<< '(module (func (export "start")) (func (export "frame")) (func (export "price") (param i32) (result i32) (local i32) (loop (br_if 0 (i32.lt_s (local.tee 1 (i32.add (local.get 1) (i32.const 1))) (i32.const 3000000)))) i32.const 11))'
# Less than the app allows: two megabytes and some 2 million steps.
wasm-tools parse -o "$out/modules/light.wasm" - <<< '(module (memory 32) (func (export "start") (local i32) (loop (br_if 0 (i32.lt_s (local.tee 0 (i32.add (local.get 0) (i32.const 1))) (i32.const 600000))))) (func (export "frame")) (func (export "price") (param i32) (result i32) i32.const 7))'
# One that breaks when the app goes to the background, and one with a last word.
wasm-tools parse -o "$out/modules/restless.wasm" - <<< '(module (func (export "app_event") (param i32) unreachable) (func (export "start")) (func (export "frame")) (func (export "price") (param i32) (result i32) i32.const 12))'
wasm-tools parse -o "$out/modules/polite.wasm" - <<< '(module (import "app" "move" (func $move (param i32 i32 i32 i32 i64) (result i32))) (memory 1) (data (i32.const 0) "bye\n") (func (export "app_event") (param i32) (if (i32.eq (local.get 0) (i32.const 4)) (then (drop (call $move (i32.const 1) (i32.const 0) (i32.const 4) (i32.const 1) (i64.const -1)))))) (func (export "start")) (func (export "frame")) (func (export "price") (param i32) (result i32) i32.const 13))'
printf 'no module' > "$out/modules/damaged.wasm"
node "$core/tools/sign.mjs" new-key "$out/key.pem" | sed -n 's/^base64: //p' | tr -d '\n' > "$out/key.txt"
# The classes and scripts of the page, as they stand there.
mkdir "$out/page"; for one in csharp:ShopPrices.cs csharp:GameScripts.cs csharp:PriceScript.cs ts:prices.ts lua:prices.lua; do awk -v "begin=\`\`\`${one/:/ }" '$0 == begin { on = 1; next } /^```/ { on = 0 } on' "$core/docs/live-game.md" > "$out/page/${one#*:}"; done
dotnet build "$here/test" "-p:Page=$out/page/*.cs" -c Release -v q -nologo -clp:NoSummary -o "$out/bin" > "$out/build.txt" || { grep -m 10 error "$out/build.txt" | sort -u >&2; exit 1; }
# Scripts of a game as files that have started: two versions, one that breaks, one for a game with other members.
"$core/tools/started/build.sh" "$out/tool"; dotnet "$out/bin/live.dll" beginning "$out/game.start" "$out/other.start"
scripts() { echo "$3" > "$out/$1.js"; node "$out/tool/start.mjs" "$core/plugins/guests/engines/quickjs.wasm" -o "$out/modules/$1.wasm" --with "$out/tool/scripts.mjs" -- "$out/$2.start" "$out/$1.js"; }
{ scripts double game 'function price(x) { return x * 2 }'; scripts triple game 'function price(x) { game.give(5); return x * 3 }'; scripts endless game 'function price(x) { for (;;); }'; scripts stranger other 'function price(x) { return x * 5 }'; } > "$out/started.txt"
code=0; (cd "$out/run" && dotnet "$out/bin/live.dll" "$out" "$here/publish.mjs" "$core"/plugins/guests/engines/{quickjs,lua}.wasm) > "$out/said.txt" || code=1
echo "what the team reads:"; node "$core/tools/scripts/reports.mjs" "$out/failed.txt" | sed 's/^/  /'
cat "$out/said.txt"; exit $code
