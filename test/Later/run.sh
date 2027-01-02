#!/usr/bin/env bash
# run.sh [NAME...]: what a server can bring to a game that shipped with Tiny. Game.cs is built first, with the ticks of Tiny and nothing else, and knows no language. Then plugins and programs come as files: each kind that the project speaks of, those of WebAssembly 3.0 translated by tools/lower. Each result is compared. NAME: only these of list.txt, or "kit": a second game, which has nothing but the component of Unity and the kit for a live game.
#   il2cpp: the same as a program of Unity's il2cpp for x64. web: as one for a browser, without il2cpp's checks of arrays, as Unity builds it: BROWSERS, "chromium" without it, or others that bench/web.mjs knows. Each plugin gets a page of its own, for one run of the program is one frame. FILL=1: only makes the files, and prints their folder. TICKS: others than Tiny's, to see what is missed then.
#   freeze NAME: keeps this game as it is now, for .NET, in the folder frozen: a release does it once, for its players have that app for years. frozen: the plugins of today against each app of that folder.
# The languages are those of test/Languages, which this builds when they are not there: 900 MB of downloads and some minutes, and 15 more for OCaml and Java. What has no compiler here is NOT TRIED and an error. HAVE=1: takes only what is built already, and names the others: for test/check.sh. Needs what those need.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; core="$(cd "$here/../.." && pwd)"; "$core/test/needs.sh" clang wasm-ld wasm-tools node cargo; cache="${TESTS:-$HOME/.cache/pocketwasm-tests}"; mkdir -p "$cache/later"
command -v wasm-tools > /dev/null || export PATH="$PATH:$HOME/.cache/tools/cargo/bin"
how=dotnet; case "${1:-}" in il2cpp | web | frozen | freeze) how="$1"; shift ;; esac
out="$(mktemp -d "$cache/later/run.XXXX")"; to="$out/server"; mkdir "$to" "$out/empty"; code=0; made="$cache/languages/out"; words="$core/test/Languages/programs"
ticks="${TICKS-$(python3 "$core/unity/parts.py" tiny)}"

build() { # OUT OPTIONS: the game for .NET
  dotnet build "$here" -c Release -v q -nologo -clp:NoSummary "-p:Ticks=\"$ticks\"" -o "$1" "${@:2}" > "$out/build.txt" || { grep -m 10 error "$out/build.txt" | sort -u; exit 1; }
}
if [ $how = freeze ]; then
  frozen="$here/frozen/$1"; [ ! -e "$frozen" ] || { echo "$frozen is there, and nobody changes what is in the shops" >&2; exit 2; }
  build "$out/game" -p:DebugType=none -p:ContinuousIntegrationBuild=true "-p:PathMap=$core=/" -p:UseAppHost=false --no-incremental; mkdir -p "$frozen"; cp "$out/game"/later.{dll,runtimeconfig.json} "$frozen/"
  ! grep -qaE "/home/|/Users/|/root/" "$frozen/later.dll" || { echo "WRONG it has a path of this machine"; exit 1; }
  echo "commit $(git -C "$core" log -1 --format=%h), $(dotnet "$frozen/later.dll" parts)" | tee "$frozen/about.txt"; exit
fi
if [ $how = frozen ]; then
  for one in "$here"/frozen/*/; do echo "== an app of $(basename "$one"): $(cat "$one/about.txt")"; APP="$one/later.dll" "$0" "$@" || code=1; done; exit $code
fi

# ---- the game, before anything else is there
if [ $how = il2cpp ] || [ $how = web ]; then
  . "$core/bench/common.sh"; "$bench/unity.sh" >&2; export OPT="${OPT:--O3}"; [ $how != web ] || { "$bench/web.sh" >&2; export WEB="${WEB:-js}" CHECKS=off; }; dll="$(mktemp -d "$BENCH/build/dll.XXXX")"; library "$dll" "$ticks"
  { echo "-define:$ticks"; printf '%s\n' "$here"/*.cs "$core"/tools/scripts/csharp/{Script,JzScript,Utf8}.cs; } > "$dll/later.rsp"; app=("$(il2cpp later "$dll" "@$dll/later.rsp" Experimental | tail -1)"); [ $how = web ] || app[0]+=/app
elif [ -n "${APP:-}" ]; then app=(dotnet "$APP")
else build "$out/game"; app=(dotnet "$out/game/later.dll"); fi
# A second game, whose team wrote no C# but the two lines of the kit: kit/Kit.cs.
kit=""; [ $how != dotnet ] || [ -n "${APP:-}${FILL:-}" ] || { [ $# -gt 0 ] && [ "$*" != kit ]; } || { kit="$out/kit"; dotnet build "$here/kit" -c Release -v q -nologo -clp:NoSummary "-p:Ticks=\"$ticks\"" -o "$kit" > "$out/build.txt" || { grep -m 10 error "$out/build.txt" | sort -u; exit 1; }; }

# ---- what comes later
"$core/tools/lower/build.sh" "$out/lower" > /dev/null; "$core/plugins/languages/alone/build.sh" "$out/alone"; "$core/plugins/wasi/build.sh" "$to/wasi.wasm"; cp "$core/plugins/files/files.wasm" "$to/"; cp "$words/words.txt" "$words/words.js" "$words/words.lua" "$to/"
says() { printf '%s\n' "$*" >> "$to/list.txt"; }
# What the app says of itself. A page has no arguments, and its ticks are the same.
if [ $how = web ]; then build "$out/game"; parts="$(dotnet "$out/game/later.dll" parts)"; else parts="$("${app[@]}" parts)"; fi; echo "the app has: $parts" >&2
small() { node "$out/lower/lower.mjs" "${@:3}" -for "$parts" "$1" "$to/$2.wasm" > "$out/lower.txt" || { cat "$out/lower.txt"; return 1; }; } # FROM NAME [OPTION]: made for this app
# With the functions of its language in it, for the game has none: FROM NAME [-exports ...].
alone() { node "$out/alone/alone.mjs" "${@:3}" "$1" "$out/$2-alone.wasm" > "$out/alone-$2.txt" || { cat "$out/alone-$2.txt"; return 1; }; small "$out/$2-alone.wasm" "$2"; }
missing=""
lacks() { missing+=" $1"; [ -n "${HAVE:-}" ] || { echo "NOT TRIED $1: test/Languages/run.sh does not build it here: $(tail -1 "$2" | cut -c1-200)"; code=1; }; return 1; }
has() { # NAME LANGUAGE: the program in this language, built when it is not there
  [ -s "$made/$1.wasm" ] || [ -n "${HAVE:-}" ] || "$core/test/Languages/run.sh" "$2" > "$out/$2.txt" 2>&1 || true
  [ -s "$made/$1.wasm" ] || lacks "$1" "$out/$2.txt"
}
plugin() { # NAME: the plugin in this language, "damage" of docs/languages.md
  local language="${1/java/teavm}"
  [ -s "$cache/languages/plugins/$1.wasm" ] || [ -n "${HAVE:-}" ] || { has "$language" "$language" && "$core/test/Languages/run.sh" plugins "$1" > "$out/plugin-$1.txt" 2>&1; } || true
  [ -s "$cache/languages/plugins/$1.wasm" ] || lacks "plugin-$1" "$out/plugin-$1.txt"
}

says "# NAME | MODULE | THE MODULE BETWEEN | THE FOLDER IT BEGINS WITH | ARGUMENTS | WHAT TO CALL | WHAT COMES OF IT: Program.cs"
# Plugins with functions that the game calls.
cp "$core/samples/try/loot.wasm" "$to/c-plugin.wasm"; says 'c-plugin | c-plugin.wasm | | | | open(3); open(7) | ^\d+ gold \d+ gold 1 sword =>'
for one in vectors memories wide tasks breaks tomorrow asks switching; do wasm-tools parse "$here/files/$one.wat" -o "$out/$one.wasm"; small "$out/$one.wasm" "$one"; done
says 'vectors | vectors.wasm | | | | dot(3); relaxed() | ^=> 210 22$'
says 'memories | memories.wasm | | | | copy(100) | ^=> 109$'
says 'wide-addresses | wide.wasm | | | | keep(100) | ^=> 103$'
says 'breaks | breaks.wasm | | | | breaks() | ^WasmTrap: unreachable *at inner .*\n *at breaks '
says 'tomorrow | tomorrow.wasm | | | | tries(); asks(1); asks(9) | ^=> -156 34 -8$'
says 'asks | asks.wasm | | | | asks(); tries() | ^=> 1010 -52$'
says 'asks-and-forgets | asks.wasm | | | | forgets() | ^WasmTrap: nothing gives the function game\.gift\. A plugin can ask for it first'
says 'switching | switching.wasm | | | | adds(1000) | ^=> 499500$'
# A language that translates its programs on the device. An app of before joins nothing, and there it walks through them.
"$core/samples/joins/build.sh" "$out/language.wasm" "$here/files/language.c"; small "$out/language.wasm" language
times='ms, translated \d+\.\d+ ms, \d+ times as fast\n'; [[ " $parts " = *" join "* ]] && of="^translated into 373 bytes and joined in \\d+\\.\\d+ ms\\n(.*: .* $times){3}=> 0   0 2\$" || of='^this app joins nothing, so it walks\n(.*: .* ms\n){3}=> 100   0 2$'
says "language | language.wasm | | | | play(); frame(); frame(); wrong(); rounds() | $of"
# What was built for threads brings the memory that it would import.
wasm-tools parse "$here/files/threads.wat" -o "$out/threads.wasm"; small "$out/threads.wasm" threads -memory
says 'threads | threads.wasm | | | | count(1000); rest(5); start() | ^=> 500500 2 -1$'
rustup target add wasm32-wasip1-threads 2> /dev/null; rustc --target wasm32-wasip1-threads -O "$core/test/Threads/program.rs" -o "$out/threads-rust.wasm"; small "$out/threads-rust.wasm" threads-rust -memory
says 'threads-rust | threads-rust.wasm | wasi.wasm | | main wait | run _start | ^once\n1003 499500 6\nno thread: .*\ntimed out: true, after 50 ms or more: true\nend\n=> 0$'
says 'many-tasks | tasks.wasm | | | | work(1000) | ^=> 495420$'
cp "$core/test/Versions/before/2/modules/event.wasm" "$to/"; says 'event | event.wasm | | | | event | ^\{"back":"Ada é 3\|2\.5\|True!","sum":253,"last":3\.5,"none":true\} ok\|answer$'

# One program that counts words, in each language: WASI 0.1.
for one in rust:rust c:c cpp:cpp zig:zig tinygo:tinygo go:go assemblyscript-wasi:assemblyscript moonbit:moonbit jz:jz javy:javy kotlin:kotlin ocaml:ocaml; do
  has "${one%:*}" "${one#*:}" || continue
  small "$made/${one%:*}.wasm" "words-${one#*:}"; says "words-${one#*:} | words-${one#*:}.wasm | wasi.wasm | | words | run _start | @words.txt"
done
# The same in Java, Dart and the other kind of MoonBit, which want a host that knows the language.
for one in teavm:java dart:dart moonbit-gc:moonbit; do
  language="${one%:*}"; has "$language" "${language%-gc}" || continue
  alone "$made/$language.wasm" "alone-${one#*:}"; says "words-alone-${one#*:} | alone-${one#*:}.wasm | | | words | run _start | @words.txt"
done
# The program and WASI in one file.
for one in rust:rust kotlin:kotlin tinygo:tinygo; do has "${one%:*}" "${one#*:}" || continue; alone "$made/${one%:*}.wasm" "alone-${one#*:}"; says "words-alone-${one#*:} | alone-${one#*:}.wasm | | | words | run _start | @words.txt"; done
# Futures, timers, numbers and texts of Dart, against Dart itself.
if has dart-later dart; then alone "$made/dart-later.wasm" dart-later; cp "$cache/languages/work/later.txt" "$to/dart-later.txt"; says 'dart-later | dart-later.wasm | | | | run _start | @dart-later.txt'; fi
# Plugins in languages with objects: from a function of the plugin to one of the game and back.
hits='Treffer: 8, 9, 10\n=>'
if plugin kotlin; then alone "$cache/languages/plugins/kotlin.wasm" plugin-kotlin; says "plugin-kotlin | plugin-kotlin.wasm | | | | run _start; damage(12, 5) | ^$hits 0 27\$"; fi
if plugin ocaml; then alone "$cache/languages/plugins/ocaml.wasm" plugin-ocaml -exports damage; says "plugin-ocaml | plugin-ocaml.wasm | | | | run _start; damage(12, 5) | ^$hits 0 27\$"; fi
for one in java dart moonbit; do if plugin $one; then alone "$cache/languages/plugins/$one.wasm" plugin-$one; says "plugin-$one | plugin-$one.wasm | | | | damage(12, 5) | ^$hits 27\$"; fi; done
# Engines that read a script from a file, which comes from the server as the engine does.
if has quickjs quickjs; then small "$made/quickjs.wasm" quickjs; says 'javascript | quickjs.wasm | wasi.wasm | .: words.js | qjs --std /words.js | run _start | @words.txt'; fi
if has lua lua; then small "$made/lua.wasm" lua; says 'lua | lua.wasm | wasi.wasm | .: words.lua | lua /words.lua | run _start | @words.txt'; fi
if has python python; then small "$made/python.wasm" python; mkdir "$to/python"; cp "$cache/languages/work/python/words.py" "$to/python/"; mkdir -p "$to/python/lib/python3.15/lib-dynload"; echo > "$to/python/lib/python3.15/lib-dynload/none"; cp "$cache/languages/work/python/lib/python315.zip" "$to/python/lib/"
  says 'python | python.wasm | wasi.wasm | python: words.py lib/python315.zip lib/python3.15/lib-dynload/none | python -B /words.py | run _start | @words.txt'; fi
# Files that stay.
rustc -C opt-level=s -C strip=symbols --target wasm32-wasip1 -o "$to/scores.wasm" "$core/samples/files/scores.rs"
says 'files | scores.wasm | wasi.wasm | | scores Ada 120 | run _start; file scores.txt | ^120 Ada\noutside the folder: .*\n=> 0 120 Ada\n$'

# Components, which the converter made ordinary modules of when somebody published them.
join="$core/plugins/components/made"; wasm-tools parse "$here/files/component.wat" -o "$out/component.wasm"
known() { node "$core/plugins/components/join/join.mjs" --known "$join/join.wasm" "$@"; }
known "$out/component.wasm" "$to/component.wasm"
says 'component | component.wasm | | | | >greet("Ada"); lucky(5) | ^=> Hello, Ada 6$'
says 'component-async | component.wasm | | | | slow(5); slow(6) | ^=> 89 90$'
programs="$(python3 "$core/test/ComponentPrograms/prepare.py")"; FLAGS='-DROOT="fs-tests.dir"' "$core/plugins/components/build.sh" wasi3 "$out/tests.wasm"; mkdir "$to/start"; cp "$programs/three/fs-tests.dir"/*.txt "$to/start/"
begin="start: $(cd "$to/start"; echo *.txt)"
# Its name in the module has the version that the component was made for.
main() { node -e 'console.log(WebAssembly.Module.exports(new WebAssembly.Module(require("fs").readFileSync(process.argv[1]))).find(x => x.name.startsWith("wasi:cli/run@" + process.argv[2])).name)' "$to/$1.wasm" "$2"; }
two() { known "$programs/$2.wasm" "$join/wasi2.wasm" "$to/$1.wasm"; says "$1 | $1.wasm | | ${3:-} | test.wasm | run $(main "$1" 0.2) | => 0\$"; }
three() { known "$programs/$2.wasm" "$join/wasi2.wasm" "${4:-$join/wasi3.wasm}" "$to/$1.wasm"; says "$1 | $1.wasm | | ${3:-} | test.wasm | run $(main "$1" 0.3) | => 0\$"; }
two wasi-0.2-files 1-rust-file_pread_pwrite "$begin"; two wasi-0.2-clock 1-rust-clock_time_get; two wasi-0.2-random 1-rust-big_random_buf
three wasi-0.3-files 3-filesystem-io "$begin" "$out/tests.wasm"; three wasi-0.3-clocks 3-multi-clock-wait; three wasi-0.3-random 3-random; three wasi-0.3-streams 3-cli-stdio
# Requests to a server, which this one asks by itself: only those that the game has allowed.
asks="$(FILL=1 "$core/test/WasiHttp/run.sh" 2> /dev/null | tail -1)"; answers='^get: 200 (?s:.*)another server: error ErrorCode::HttpRequestDenied(?s:.*)=> 0$'
if [ -s "$asks/asks3.wasm" ]; then
  known "$asks/asks2.wasm" "$join/wasi2http.wasm" "$to/asks2.wasm"; says "http-0.2 | asks2.wasm | | | asks https://later.example https://other.example | run $(main asks2 0.2) | $answers"
  known "$asks/asks3.wasm" "$join/wasi2.wasm" "$join/wasi3.wasm" "$join/http3.wasm" "$to/asks3.wasm"; says "http-0.3 | asks3.wasm | | | asks https://later.example https://other.example | run $(main asks3 0.3) | $answers"
  denied='^get: error ErrorCode::HttpRequestDenied\n(?s:.*)=> 0$'; says "http-0.2-not-there | asks2.wasm | no requests | | asks https://later.example https://other.example | run $(main asks2 0.2) | $denied"; says "http-0.3-not-there | asks3.wasm | no requests | | asks https://later.example https://other.example | run $(main asks3 0.3) | $denied"
else lacks http "$asks/rust.txt" || true; fi

# ---- the game with nothing but the component and the kit
if [ -n "$kit" ]; then
  live="$out/live"; phone="$out/phone"; mkdir "$phone"
  publish() { node "$core/samples/live-game/publish.mjs" "$live" "$@" > "$out/publish.txt" 2>&1 || { cat "$out/publish.txt"; code=1; }; }
  says_() { # WHAT WANTED: one start of the app on this phone, after one that hears of the plan
    local got; got="$(dotnet "$kit/kit.dll" "$phone" "$live" | sed 's/^Error: //; /^    at /d' | cut -c1-300)" || true; grep -qP "(?s)^$2\$" <<< "${got//$'\n'/;}" && echo "ok     kit: $1" || { echo "WRONG  kit: $1: ${got//$'\n'/;}"; code=1; }
  }
  for one in 1:visit:3 2:again:0 3:once-more:0 4:breaks:8; do IFS=: read -r version word deep <<< "$one"
    SAYS="$word" DEEP="$deep" rustc -C opt-level=s -C strip=symbols --target wasm32-wasip1 -o "$out/visits$version.wasm" "$here/files/visits.rs"; alone "$out/visits$version.wasm" "kit$version"; done; mv "$to/kit4.wasm" "$to/kit-breaks.wasm"
  publish later 1 "$to/kit1.wasm" --percent 100
  says_ "the first start of all" 'later\.1\.wasm: visit 1;the game drew few frames'
  says_ "a file of the plugin stays" 'later\.1\.wasm: visit 2;the game drew few frames'
  # The third visit goes deep, and the app allows less than that.
  says_ "deeper than the app allows" 'later\.1\.wasm: visit 3;WebAssembly: later\.1\.wasm: could not call _start: Limit: call stack exhausted.*'
  rm -r "$phone"; mkdir "$phone"; publish later --depth 100000 --registers no-limit
  for i in 1 2; do says_ "visit $i of another phone" "later\.1\.wasm: visit $i;the game drew few frames"; done
  says_ "the plan allows more" 'later\.1\.wasm: visit 3;later\.1\.wasm: 20000 calls deep;the game drew few frames'
  publish later 2 "$to/kit2.wasm" --percent 100
  says_ "the start that hears of version 2" 'later\.1\.wasm: visit 4;the game drew few frames'
  says_ "version 2 has the files of version 1" 'later\.2\.wasm: again 5;the game drew few frames'
  publish later --back
  says_ "the start that hears of the way back" 'later\.1\.wasm: visit 6;the game drew few frames'
  publish later 4 "$to/kit-breaks.wasm" --percent 100 --depth 100
  says_ "back" 'later\.1\.wasm: visit 7;the game drew few frames'
  # It counts, and breaks: the version before goes on from there, in the same start.
  says_ "a version that breaks" 'later\.4\.wasm: breaks 8;.*could not call _start: Limit: call stack exhausted;.*later\.\d\.wasm: (visit|again) 9;the game drew few frames'
  publish later 5 "$to/kit3.wasm" --percent 100 --folder-megabytes none
  says_ "the start that hears of version 5" 'later\.4\.wasm: breaks 10;the game drew few frames'
  says_ "a folder that the plan takes away" 'later\.5\.wasm: it cannot keep a file: .*;the game drew few frames'
  if (cd "$here/files" && GOOS=wasip1 GOARCH=wasm GO111MODULE=off go build -ldflags "-s -w" -o "$out/naps.wasm" naps.go 2> "$out/go.txt"); then
    alone "$out/naps.wasm" kit4; rm -r "$phone" "$live"; mkdir "$phone"; publish later 1 "$to/kit4.wasm" --percent 100 --start-milliseconds-per-frame 2
    says_ "a program in Go that sleeps" 'later\.1\.wasm: good night;later\.1\.wasm: first second;later\.1\.wasm: good morning true;the game drew on'
  else echo "NOT TRIED the program that sleeps: $(tail -1 "$out/go.txt")"; [ -n "${HAVE:-}" ] || code=1; fi
  [ $# -eq 0 ] || exit $code
fi

[ -z "${FILL:-}" ] || { [ -z "$missing" ] || echo "not in it:$missing" >&2; echo "$to"; exit $code; }
if [ $how = web ]; then
  mapfile -t names < <(if [ $# -gt 0 ]; then printf '%s\n' "$@"; else sed -n 's/^\([^#|]*[^ #|]\) *|.*/\1/p' "$to/list.txt"; fi); wrong=0
  for browser in ${BROWSERS:-chromium}; do i=0; mkdir "$out/$browser"
    # Three at a time: a page takes up to 1 GB.
    for name in "${names[@]}"; do
      (node "$bench/web.mjs" "${app[0]}" --browser "$browser" --time "${SECONDS_EACH:-300}" --files "$to" -- "$to" "$out/empty" "$name" > "$out/$browser/$name.txt" 2>&1 || true) & i=$((i + 1)); [ $((i % 3)) -ne 0 ] || wait; done; wait
    for name in "${names[@]}"; do grep -v '^later:' "$out/$browser/$name.txt" | cut -c1-600 | sed "1{/^\(ok\|WRONG\) /!s/^/WRONG  $name: /}" || echo "WRONG  $name: it said nothing"; grep -q "^ok  *$name\$" "$out/$browser/$name.txt" || wrong=$((wrong + 1)); done
    echo "later, $browser: ${#names[@]} plugins came after the game, $wrong wrong${missing:+, NOT TRIED:$missing}"; [ $wrong = 0 ] || code=1; wrong=0; done
  exit $code
fi
said="$("${app[@]}" "$to" "$out/empty" "$@")" || code=1; echo "$said${missing:+, NOT TRIED:$missing}"
exit $code
