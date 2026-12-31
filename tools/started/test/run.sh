#!/usr/bin/env bash
# run.sh: started modules on the core: a program in Rust, one with each kind of global, and QuickJS and Lua with a library of a game. Each gives what it gives after its own start. And what the tool refuses, it refuses with a word that says why.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; cache="${TESTS:-$HOME/.cache/pocketwasm-tests}/started"; mkdir -p "$cache"; out="$(mktemp -d "$cache/test.XXXX")"; code=0
"$here/../build.sh" "$out/tool"; start() { node "$out/tool/start.mjs" "$@"; }
rustc --edition 2021 --target wasm32-wasip1 --crate-type cdylib -O -C strip=debuginfo -o "$out/counts.wasm" "$here/counts.rs"; wasm-tools parse "$here/globals.wat" -o "$out/globals.wasm"
pairs=(); for one in counts globals; do start "$out/$one.wasm" -o "$out/$one-started.wasm" --call prepare 2> "$out/$one.txt"; pairs+=("$out/$one.wasm" "$out/$one-started.wasm"); done
[ "$(cat "$out/counts.txt")" = prepared ] || { echo "WRONG what the start prints: $(cat "$out/counts.txt")"; code=1; }
dotnet build "$here" -c Release -v q -nologo -clp:NoSummary "-p:Ticks=\"${TICKS:-}\"" -o "$out/program" > "$out/build.txt" || { grep -m 10 error "$out/build.txt" | sort -u; exit 1; }
dotnet "$out/program/started.dll" beginning "$out/game.start"
engines="$here/../../../plugins/guests/engines"; quickjs="$engines/quickjs.wasm"; echo 'var gold = 10; function buy(price) { game.log("bought " + price); return gold -= price }' > "$out/library.js"
echo 'gold = 10 function buy(price) game.log("bought " .. price) gold = gold - price return gold end' > "$out/library.lua"
for one in quickjs:js lua:lua; do start "$engines/${one%:*}.wasm" -o "$out/${one%:*}.wasm" --with "$out/tool/scripts.mjs" -- "$out/game.start" "$out/library.${one#*:}" > "$out/${one%:*}.txt"; done
word="members-$(od -An -tx4 -N4 "$out/game.start" | tr -d ' ')"; grep -qx "for apps with $word" "$out/lua.txt" || { echo "WRONG the word for the kit is not $word: $(cat "$out/lua.txt")"; code=1; }
# The same start makes the same file, so a file that did not change is not downloaded again.
start "$quickjs" -o "$out/again.wasm" --with "$out/tool/scripts.mjs" -- "$out/game.start" "$out/library.js" > /dev/null; cmp "$out/quickjs.wasm" "$out/again.wasm" || code=1
refuses() { # WORDS ARGUMENTS...
  local words="$1"; shift; if start "$@" > "$out/said.txt" 2>&1; then echo "WRONG not refused: $words"; code=1; elif ! grep -qF -- "$words" "$out/said.txt"; then echo "WRONG $words: $(cat "$out/said.txt")"; code=1; fi; }
mkdir "$out/refuse"; python3 -I - "$here/refuse.txt" "$out/refuse" <<'P'
import sys
for part in open(sys.argv[1]).read()[4:].split("\n;;; "):
    head, text = part.split("\n", 1); name, says = head.split(": ", 1)
    open(f"{sys.argv[2]}/{name}.wat", "w").write(text); open(f"{sys.argv[2]}/{name}.says", "w").write(says)
P
for f in "$out"/refuse/*.wat; do wasm-tools parse "$f" -o "${f%.wat}.wasm"; refuses "$(cat "${f%.wat}.says")" "${f%.wat}.wasm" -o "$out/refused.wasm" --call prepare; done
for one in '(func (export "_initialize") (loop br 0))|_initialize' '(func (export "prepare") (loop br 0))|prepare' '(func $f (loop br 0)) (start $f)|its start function'; do
  echo "(module ${one%%|*})" > "$out/loop.wat"; wasm-tools parse "$out/loop.wat" -o "$out/loop.wasm"; [[ "$one" == *prepare* ]] && call=(--call prepare) || call=(); refuses "${one##*|} ran longer than 2 seconds" "$out/loop.wasm" -o "$out/refused.wasm" --seconds 2 "${call[@]}"; done
echo 'game.log("too early")' > "$out/early.js"; refuses "the library uses the game while it loads" "$quickjs" -o "$out/refused.wasm" --with "$out/tool/scripts.mjs" -- "$out/game.start" "$out/early.js"
echo 'a b' > "$out/wrong.js"; refuses "wrong.js: SyntaxError" "$quickjs" -o "$out/refused.wasm" --with "$out/tool/scripts.mjs" -- "$out/game.start" "$out/wrong.js"
[ ! -e "$out/refused.wasm" ] || { echo "WRONG a refusal leaves a file"; code=1; }; echo "refused: $(ls "$out"/refuse/*.wat | wc -l) modules and 2 libraries"
# A tool that is reached through a link does its work or says what is wrong. It did nothing, and ended with 0.
ln -s tool "$out/link"; ! node "$out/link/start.mjs" > /dev/null 2>&1 || { echo "WRONG through a link the tool does nothing"; code=1; }
dotnet "$out/program/started.dll" "${pairs[@]}" scripts "$out/quickjs.wasm" "$out/lua.wasm" || code=1
exit $code
