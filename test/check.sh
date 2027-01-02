#!/usr/bin/env bash
# check.sh [PART...]: all tests on .NET, as many at a time as there are cores, or some parts of them. Ends with 1 when one fails.
#   core        the form of the C#, the checks of arrays that WebGL needs, the links of the pages, the files in plugins/components/made, builds with each part taken out, and with each two parts together or not, lines of traps, WASI, signatures, QuickJS, Lua and a program of 3 MB, random modules against V8, arrays that find no memory, whether the app of unity/Trial compiles, what fuzzers kept, and what goes into modules for a browser
#   spec        the official tests: 2.0, 3.0, proposals, in slices, the smallest build
#   components  the Component Model, its programs and attacks, wasi:http, sockets and the like
#   guests      classes with [Guest]: plugins, one of them for apps of two ages, scripts, the types for editors, a sample in five languages, and attacks on all of it
#   fast        guests once more with quickjs-fast.wasm, the engine with our patch
#   pages       what the pages show, as somebody who copies it, and the website out of them, with its links
#   languages   programs of 14 languages, and programs and components that others published. The first time downloads them and the tools, 1.2 GB
#   lower       modules that tools/lower made simple before: official tests, random, damaged and hostile ones, two languages
#   safety      damaged and hostile modules
#   coverage    test/coverage.sh: each branch of Tiny is taken, or test/Coverage/why.txt says why not
#   compiled    modules as C#, which tools/to-csharp writes
#   sizes       fails when the tables of sizes are of another core. Only when it is named: a full run says it in a note, because tools/sizes.py takes ten minutes and one run before a release does for many changes
# LONG=1, before a release: the random tests that found their planted faults with a part of their seeds play all of them.
# Not here: test/il2cpp.sh, test/mono.sh, most parts of test/AttackAround, test/Sanitizers/run.sh, test/Fuzz/run.sh TARGET, test/Faults/plant.py, test/Faults/guests.py, test/Faults/apps.py, test/Faults/converter.py, test/Pages/faults.py, test/Lower/faults.py, proof/run.py and proof/test/run.sh, which take longer.
set -uo pipefail
case "${1:-}" in -*) sed -n '2,/^set/s/^# \?//p' "$0" | sed '$d'; exit 2 ;; esac
for one in "$@"; do case $one in core | spec | components | guests | fast | pages | languages | lower | safety | coverage | compiled | sizes) ;; *) echo "no part $one: test/check.sh -help" >&2; exit 2 ;; esac; done
"$(dirname "$0")/needs.sh" || exit 2
# Each run keeps its folder, such as wasi.x2Bq, so that you can look at what failed. After a day it goes: some 1,700 of them took 18 GB.
find "${TESTS:-$HOME/.cache/pocketwasm-tests}" -mindepth 1 -maxdepth 2 -type d -mtime +0 2> /dev/null | grep -E '\.[A-Za-z0-9_]{4,8}$' | while read -r old; do rm -rf -- "$old"; done
parts=" ${*:-core spec components guests fast pages languages lower safety coverage compiled} "; part() { [[ "$parts" = *" $1 "* ]]; }
here="$(cd "$(dirname "$0")" && pwd)"; out="$(mktemp -d "${TMPDIR:-/tmp}/check.XXXX")"
command -v wasm-tools > /dev/null || export PATH="$PATH:$HOME/.cache/tools/cargo/bin"
. "$here/pool.sh"
# GitHub's workflow has the names above in PARTS, and some tests read that word as names of their own parts.
unset PARTS
# Once for all, before many tests want it at the same time.
scripts="$here/../tools/scripts"; [ -d "$scripts/node_modules/jz" ] || ! command -v pnpm > /dev/null || pnpm --dir "$scripts" install --frozen-lockfile >&2 || exit 2
none="WASM_NO_SIMD WASM_NO_RELAXED_SIMD WASM_NO_EXCEPTIONS WASM_NO_TAIL_CALLS WASM_NO_FUNCTION_REFERENCES WASM_NO_GC WASM_NO_WASI WASM_NO_LOADER WASM_NO_PAUSE WASM_NO_JOIN WASM_NO_SERVICES WASM_NO_FILES WASM_NO_PIECES WASM_NO_MEMORIES WASM_NO_TRACES WASM_NO_SNAPSHOTS WASM_NO_STACKS WASM_NO_LOWERED WASM_NO_SOCKETS"
if part core; then
  start format "$here/../tools/format.sh" -check
  start without "$here/without.sh"; start pairs env JOBS=2 "$here/pairs.sh"
  start checks python3 "$here/../tools/checks.py"
  # Events are made simple by lower.wasm: an older one lacks the repairs of tools/lower.
  if [ -d "$here/../tools/scripts/node_modules/jz" ] && command -v cargo > /dev/null; then start lower-file env CHECK=1 "$here/../tools/scripts/lower.sh"
  else echo "NOT TRIED lower-file: pnpm --dir tools/scripts install --frozen-lockfile, and cargo"; fi
  start grows "$here/grows.sh"
  # unity/Trial/check.sh needs Unity's files, which GitHub does not have, and twice its stand-in for Unity did not compile any more before somebody saw it. This part needs none of them.
  # test.sh compiles it, and looks for the faults of others: each in known.txt has its check, and each that goes or comes is found.
  start trial-compiles "$here/../unity/Trial/test.sh"; start phones python3 "$here/../unity/Trial/phones_test.py"
  python3 "$here/../tools/sizes.py" check > "$out/sizes" 2>&1 || echo "note   $(sed 's/^WRONG: //' "$out/sizes")"
  start links python3 "$here/../tools/links.py"
  start research python3 "$here/../tools/research.py" -check
  start copies python3 "$here/Attack/guarded.py"
  # The converter of components that lies in the repository is the one of its sources.
  start made node "$here/../plugins/components/made/made.mjs" -check
  start where node "$here/Where/where.mjs"
  start wasi "$here/Wasi/run.sh"
  start started "$here/../tools/started/test/run.sh"
  start signatures "$here/Signatures/run.sh"
  # What phones and servers have of before, and next versions of the core.
  start versions "$here/Versions/run.sh"
  # A program of 3 MB that nobody made for this core, on all of it and on the smallest one.
  start verifier "$here/Verifier/run.sh"; start verifier-core env TICKS="$none" "$here/Verifier/run.sh"
  # Languages on top of each other: each floor reaches the game.
  start tower "$here/Tower/run.sh"
  # The files of a release, and a program that has only them.
  release() { local to; to="$(mktemp -d)"; "$here/../tools/release/release.sh" try "$to/out"; local code=$?; rm -rf "$to"; return $code; }; start release release; start run "$here/../tools/run/test/run.sh"; start typescript "$here/../tools/typescript/test/run.sh"; start apps "$here/../tools/apps/test/run.sh"
  start use "$here/Use/run.sh"; start random "$here/Random/run.sh" 1000
  start branches "$here/Branches/run.sh"; start branches-tiny env TICKS="$(python3 "$here/../unity/parts.py" tiny)" "$here/Branches/run.sh"
  start random-phones env TICKS=WASM_SECOND_SWITCH "$here/Random/run.sh" 500 3
  # Each module a second time in a new store, with the code that the first one made.
  start random-again env AGAIN=1 "$here/Random/run.sh" 500 9
  start stacks "$here/Stacks/run.sh"; start stacks-atomics env TICKS="WASM_ATOMICS;WASM_NO_GC" "$here/Stacks/run.sh" 3000; start stacks-proposal env TICKS="WASM_SWITCHING;WASM_ATOMICS;WASM_PROPOSALS" "$here/Stacks/proposal.sh"
  # The counter that modules get for a browser, run by the interpreter.
  start browser "$here/Browser/run.sh"; start browser-core env TICKS="${none// /;}" "$here/Browser/run.sh" 300
  # Each array of the core that finds no memory, and one module for several threads. The same with clang's sanitizers: test/Sanitizers/run.sh.
  start no-memory "$here/NoMemory/run.sh" 2; start together "$here/Sanitizers/together/run.sh"
  # What fuzzers found worth keeping, once each. Hours of them: test/Fuzz/run.sh TARGET.
  start fuzz "$here/Fuzz/run.sh"
  start random-slices env SLICES=1 "$here/Random/run.sh" 300 7
fi
if part sizes; then start sizes python3 "$here/../tools/sizes.py" check; fi
if part spec; then
  start spec-2.0 "$here/Spec/run.sh" 2.0
  start spec-own "$here/Spec/run.sh" own; start spec-pages "$here/Spec/run.sh" custom-page-sizes
  for one in compact-import-section wide-arithmetic; do start spec-$one env TICKS=WASM_PROPOSALS "$here/Spec/run.sh" $one; done
  start spec-threads env TICKS=WASM_ATOMICS "$here/Spec/run.sh" threads; AFTER=spec-own start spec-own-atomics env TICKS=WASM_ATOMICS "$here/Spec/run.sh" own; start threads "$here/Threads/run.sh"
  start spec-3.0 "$here/Spec/run.sh" 3.0
  # The main loop that phones have: LoopTwice.cs.
  AFTER=spec-3.0 start spec-phones env TICKS=WASM_SECOND_SWITCH "$here/Spec/run.sh" 3.0; AFTER=spec-own start spec-own-phones env TICKS="WASM_SECOND_SWITCH WASM_ATOMICS" "$here/Spec/run.sh" own
  # The same in short runs with pauses between.
  AFTER=spec-3.0 start spec-slices env SLICES=1 "$here/Spec/run.sh" 3.0
  AFTER=spec-2.0 start spec-2.0-core env TICKS="$none" "$here/Spec/run.sh" 2.0
  # What the smallest build promises: Lime1, the features that compilers of C and Rust agree on.
  start lime1 env TICKS="$none" "$here/Spec/run.sh" lime1
fi
if part components; then
  start components "$here/Components/run.sh"; start programs "$here/ComponentPrograms/run.sh"
  start components-attack env ONLY=comp PARTS=comp "$here/AttackAround/run.sh"
  start converter "$here/ComponentConverter/run.sh"; start converter-tasks "$here/ComponentConverter/tasks.sh"; start attack-tasks "$here/AttackTasks/run.sh"
  start http "$here/WasiHttp/run.sh"; start sockets "$here/Sockets/run.sh"; start more "$here/WasiMore/run.sh"
  AFTER=components start components-core env TICKS=WASM_NO_VALIDATOR "$here/Components/run.sh"
  AFTER=components start components-sync env TICKS=WASM_NO_ASYNC "$here/Components/run.sh"; AFTER=programs start programs-sync env TICKS=WASM_NO_ASYNC "$here/ComponentPrograms/run.sh"
  AFTER=components start components-least env TICKS="WASM_NO_ASYNC WASM_NO_VALIDATOR" "$here/Components/run.sh"
fi
if part guests; then
  # One class for every guest: compiled plugins, scripts, and what editors say of the generated types.
  start guests "$here/Guests/run.sh"; start ages "$here/Ages/run.sh"; start guest-types "$here/Guests/types/run.sh"; start one-game "$here/../samples/one-game/run.sh"; start sql "$here/Sql/run.sh"; start repairs "$here/Repairs/run.sh"
  # The same guests as components that plugins/components/join makes plain again.
  start guests-converted "$here/ComponentConverter/guests.sh"
  start open-door "$here/OpenDoor/run.sh"
  # Games that are only scripts: they change while they play, from tools/live and from a web page.
  start script-games "$here/ScriptGames/run.sh"
  # Windows that a server sends later, filled and moved by a script.
  start windows "$here/Windows/run.sh"
  # The game of the demo page: an offer, daily rewards and a wheel, with those windows.
  start event-demo "$here/EventDemo/run.sh"
  # The rule on the front page of the website does the same in each language that stands there.
  start rule "$here/Rule/run.sh"
  start guests-attack "$here/AttackGuests/run.sh"; start guests-attack2 "$here/AttackGuests2/run.sh"
fi
# A check of its own in there, so not beside others.
if part fast; then AFTER=all start fast "$here/fast.sh"; fi
if part pages; then
  # What the pages show, as somebody who copies it.
  start pages python3 "$here/Pages/pages.py"
  # The website out of the guides: no new page is forgotten, and each link and anchor leads somewhere. In a browser: site/test.mjs.
  start site "$here/../site/check.sh"
  # The kit of docs/live-game.md, with the class on that page.
  start live-game "$here/../samples/live-game/run.sh"
  # What the editor of the demo page knows of a game. It names the files of a sample one by one, and nothing else here makes that page.
  mkdir "$out/page"; start page-types dotnet run --project "$here/../tools/page/types" -c Release --artifacts-path "$out/page/work" -- "$out/page"
fi
if part languages; then
  # Programs of 14 languages. The first time downloads their tools, 900 MB.
  start languages "$here/Languages/run.sh"; for one in known hostile libraries; do AFTER=languages start languages-$one "$here/Languages/run.sh" $one; done
  # Programs that others published. The database in a file wants the wasi-sdk that languages brought.
  start ready "$here/../samples/ready/run.sh"; AFTER=languages start sqlite "$here/../samples/sqlite/run.sh"
  AFTER=languages start published "$here/Published/run.sh"
  AFTER=languages start write-component python3 "$here/Pages/pages.py" own
  AFTER=languages start language-components "$here/LanguageComponents/run.sh"
  # What a server can bring to a game with Tiny, in the languages that are built here.
  AFTER=languages start later env HAVE=1 "$here/Later/run.sh"
  # On one with Full, and one with all that there is. Then on each app that is with players already.
  AFTER=later start later-full env HAVE=1 TICKS= "$here/Later/run.sh"; AFTER=later start later-all env HAVE=1 TICKS="WASM_ATOMICS;WASM_SWITCHING;WASM_PROPOSALS" "$here/Later/run.sh"
  AFTER=later start later-frozen env HAVE=1 "$here/Later/run.sh" frozen
fi
if part lower; then
  AFTER=languages start lower "$here/Lower/run.sh"
fi
if part safety; then
  attack() { "$here/Attack/build.sh" && { "$here/Attack/misbehave.sh" && "$here/Attack/objects.sh" && "$here/Attack/heap.sh"; } | grep -E "WRONG|DIFFERS|REPAIRED|tests,|programs,|slowest:" ; test "${PIPESTATUS[0]}" = 0; }
  start safety "$here/Safety/run.sh" 5000
  start safety-proposals env TICKS=WASM_PROPOSALS "$here/Safety/run.sh" 1000
  start safety-phones env TICKS=WASM_SECOND_SWITCH "$here/Safety/run.sh" 2000 3
  start safety-atomics env TICKS="WASM_ATOMICS;${none// /;}" "$here/Safety/run.sh" 1000
  start safety-core env TICKS="${none// /;}" "$here/Safety/run.sh" 1000
  AFTER=all start attack attack
  start review "$here/Review/run.sh"
  # From a server to the phone: the loader, the component and the sample.
  AFTER=components-attack start around env PARTS="loader unity examples" "$here/AttackAround/run.sh"
  # The host of events: its own tests, and attacks on its building blocks. tools/scripts/test/run.sh has them too, with the panel.
  start host "$here/../samples/scripts/host/run.sh"; start blocks "$here/AttackBlocks/run.sh"
  start way "$here/AttackWay/run.sh"; start order "$here/AttackOrder/run.sh"; start tools "$here/AttackTools/run.sh"; start month "$here/Month/run.sh"; start world "$here/World/run.sh" 14400; start endure "$here/Endure/run.sh"; start files-attack "$here/AttackFiles/run.sh"
fi
if part coverage; then start coverage "$here/coverage.sh"; fi
if part compiled; then
  # The same modules as C#, which tools/to-csharp writes.
  compiled="$here/../tools/to-csharp/test/run.sh"
  start compiled-limits "$compiled" net limits; start compiled-attack "$here/Attack/compiled.sh"
  start compiled-spec "$compiled" net spec 3.0; start compiled-half env HALF=3 SLICES=1 "$compiled" net spec 3.0
  start compiled-random env HALF=5 "$compiled" net random 5 400 "tail exceptions memories"
fi
go
exit $code
