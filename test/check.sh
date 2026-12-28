#!/usr/bin/env bash
# check.sh [PART...]: all tests on .NET, side by side, or some parts of them. Ends with 1 when one fails. Ten minutes with 4 cores.
#   core        the form of the C#, the checks of arrays that WebGL needs, the links of the pages, the files in plugins/components/made, builds with each part taken out, lines of traps, WASI, signatures, QuickJS, Lua and a program of 3 MB, random modules against V8, arrays that find no memory, what fuzzers kept, and what goes into modules for a browser
#   spec        the official tests: 2.0, 3.0, proposals, in slices, the smallest build
#   components  the Component Model, its programs and attacks, wasi:http and the like
#   guests      classes with [Guest]: plugins, scripts, the types for editors, a sample in five languages, and attacks on all of it
#   pages       what the pages show, as somebody who copies it
#   languages   programs of 14 languages, and programs and components that others published. The first time downloads them and the tools, 1.2 GB
#   lower       modules that tools/lower made simple before: official tests, random, damaged and hostile ones, two languages
#   safety      damaged and hostile modules
#   coverage    test/coverage.sh: each branch of Tiny is taken, or test/Coverage/why.txt says why not
#   compiled    modules as C#, which tools/to-csharp writes
#   sizes       fails when the tables of sizes are of another core. Only when it is named: a full run says it in a note, because tools/sizes.py takes ten minutes and one run before a release does for many changes
# Not here: test/il2cpp.sh, test/mono.sh, most parts of test/AttackAround, test/Sanitizers/run.sh, test/Fuzz/run.sh TARGET, test/Faults/plant.py, test/Faults/guests.py, test/Faults/converter.py, test/Lower/faults.py, proof/run.py and proof/test/run.sh, which take longer.
set -uo pipefail
case "${1:-}" in -*) sed -n '2,/^set/s/^# \?//p' "$0" | sed '$d'; exit 2 ;; esac
for one in "$@"; do case $one in core | spec | components | guests | pages | languages | lower | safety | coverage | compiled | sizes) ;; *) echo "no part $one: test/check.sh -help" >&2; exit 2 ;; esac; done
"$(dirname "$0")/needs.sh" || exit 2
# Each run keeps its folder, such as wasi.x2Bq, so that you can look at what failed. After a day it goes: some 1,700 of them took 18 GB.
find "${TESTS:-$HOME/.cache/csharp-wasm-core-tests}" -mindepth 1 -maxdepth 2 -type d -mtime +0 2> /dev/null | grep -E '\.[A-Za-z0-9_]{4,8}$' | while read -r old; do rm -rf -- "$old"; done
parts=" ${*:-core spec components guests pages languages lower safety coverage compiled} "; part() { [[ "$parts" = *" $1 "* ]]; }
here="$(cd "$(dirname "$0")" && pwd)"; out="$(mktemp -d "${TMPDIR:-/tmp}/check.XXXX")"
command -v wasm-tools > /dev/null || export PATH="$PATH:$HOME/.cache/tools/cargo/bin"
declare -A pids; all=()
start() { local name="$1"; shift; "$@" > "$out/$name" 2>&1 & pids[$name]=$!; all+=("$name"); }
# The builds share folders, so each kind of test builds once before the next starts.
wait_for() { local name="$1"; if wait "${pids[$name]}"; then echo "ok     $name: $(grep -v "^/" "$out/$name" | tail -1)"; else echo "FAILED $name:"; grep -m 5 "WRONG" "$out/$name"; tail -5 "$out/$name"; code=1; fi; }
code=0
none="WASM_NO_SIMD WASM_NO_RELAXED_SIMD WASM_NO_EXCEPTIONS WASM_NO_TAIL_CALLS WASM_NO_FUNCTION_REFERENCES WASM_NO_GC WASM_NO_WASI WASM_NO_LOADER WASM_NO_PAUSE WASM_NO_JOIN WASM_NO_SERVICES WASM_NO_FILES WASM_NO_PIECES WASM_NO_MEMORIES WASM_NO_TRACES WASM_NO_SNAPSHOTS WASM_NO_STACKS WASM_NO_LOWERED"
# Every part that is on or off alone compiles.
without() { for one in WASM_PROPOSALS WASM_ATOMICS WASM_SWITCHING WASM_BROWSER WASM_SECOND_SWITCH UNITY_ANDROID UNITY_IOS WASM_NO_SAVED_START WASM_PROFILE WASM_COMPILED WASM_NO_VALIDATOR $none; do more=""; case $one in WASM_NO_SIMD) more=";WASM_NO_RELAXED_SIMD" ;; WASM_NO_FUNCTION_REFERENCES) more=";WASM_NO_GC" ;; esac; dotnet build "$here/../src/WasmCore" -c Release -v q -nologo -clp:NoSummary "-p:Ticks=\"$one$more\"" -o "$out/one" | grep -m 1 "error" && return 1; done
  # And each alone, with what it needs.
  for one in WASM_NO_VALIDATOR $none; do more=" $none WASM_NO_VALIDATOR "; more="${more/ $one / }"; case $one in WASM_NO_RELAXED_SIMD) more="${more/ WASM_NO_SIMD / }" ;; WASM_NO_GC) more="${more/ WASM_NO_FUNCTION_REFERENCES / }" ;; WASM_NO_FILES) more="${more/ WASM_NO_SERVICES / }" ;; WASM_NO_LOWERED) more="${more/ WASM_NO_PIECES / }" ;; esac; more="${more# }"; more="${more% }"
    dotnet build "$here/../src/WasmCore" -c Release -v q -nologo -clp:NoSummary "-p:Ticks=\"${more// /;}\"" -o "$out/one" | grep -m 1 "error" && return 1; done
  dotnet build "$here/../src/WasmCore" -c Release -v q -nologo -clp:NoSummary "-p:Ticks=\"WASM_ATOMICS;WASM_COMPILED;WASM_PROFILE;WASM_NO_VALIDATOR;${none// /;}\"" -o "$out/one" | grep -m 1 "error" && return 1
  # The main loop of phones with the least and with what adds a case.
  for one in "${none// /;};WASM_NO_VALIDATOR" "WASM_ATOMICS;WASM_COMPILED;WASM_PROFILE;WASM_PROPOSALS;WASM_SWITCHING"; do dotnet build "$here/../src/WasmCore" -c Release -v q -nologo -clp:NoSummary "-p:Ticks=\"WASM_SECOND_SWITCH;$one\"" -o "$out/one" | grep -m 1 "error" && return 1; done
  # What only a browser has, with all and with the least.
  for one in "" ";WASM_COMPILED;WASM_ATOMICS;WASM_PROPOSALS" ";${none// /;}"; do dotnet build "$here/../src/WasmCore" -c Release -v q -nologo -clp:NoSummary "-p:Ticks=\"WASM_BROWSER;UNITY_WEBGL$one\"" -o "$out/one" | grep -m 1 "error" && return 1; done
  # The Component Model beside each part. It needs pausing.
  for one in WASM_PROPOSALS WASM_PROFILE WASM_COMPILED WASM_NO_VALIDATOR ${none/WASM_NO_PAUSE /}; do more=""; case $one in WASM_NO_SIMD) more=";WASM_NO_RELAXED_SIMD" ;; WASM_NO_FUNCTION_REFERENCES) more=";WASM_NO_GC" ;; esac; dotnet build "$here/../src/WasmCore.Components" -c Release -v q -nologo -clp:NoSummary "-p:Ticks=\"$one$more\"" -o "$out/one" | grep -m 1 "error" && return 1; done
  # Classes with [Guest] beside each part. Nothing of them needs one.
  for one in WASM_NO_VALIDATOR WASM_NO_SNAPSHOTS WASM_NO_PAUSE "$none WASM_NO_VALIDATOR"; do dotnet build "$here/../src/WasmCore.Guests" -c Release -v q -nologo -clp:NoSummary "-p:Ticks=\"${one// /;}\"" -o "$out/one" | grep -m 1 "error" && return 1; done
  echo "72 builds, each part taken out alone and left in alone"; }
if part core; then
  start format "$here/../tools/format.sh" -check; wait_for format
  start without without; wait_for without
  start checks python3 "$here/../tools/checks.py"; wait_for checks
  # Events are made simple by lower.wasm: an older one lacks the repairs of tools/lower.
  if [ -d "$here/../tools/scripts/node_modules/jz" ] && command -v cargo > /dev/null; then start lower-file env CHECK=1 "$here/../tools/scripts/lower.sh"; wait_for lower-file
  else echo "NOT TRIED lower-file: npm ci --prefix tools/scripts --ignore-scripts, and cargo"; fi
  start grows "$here/grows.sh"; wait_for grows
  python3 "$here/../tools/sizes.py" check > "$out/sizes" 2>&1 || echo "note   $(sed 's/^WRONG: //' "$out/sizes")"
  start links python3 "$here/../tools/links.py"; wait_for links
  start research python3 "$here/../tools/research.py" -check; wait_for research
  # The converter of components that lies in the repository is the one of its sources.
  start made node "$here/../plugins/components/made/made.mjs" -check; wait_for made
  start where node "$here/Where/where.mjs"; wait_for where
  start wasi "$here/Wasi/run.sh"; wait_for wasi
  start started "$here/../tools/started/test/run.sh"; wait_for started
  start signatures "$here/Signatures/run.sh"; wait_for signatures
  # What phones and servers have of before, and next versions of the core.
  start versions "$here/Versions/run.sh"; wait_for versions
  # A program of 3 MB that nobody made for this core, on all of it and on the smallest one.
  start verifier "$here/Verifier/run.sh"; wait_for verifier; start verifier-core env TICKS="$none" "$here/Verifier/run.sh"; wait_for verifier-core
  # Languages on top of each other: each floor reaches the game.
  start tower "$here/Tower/run.sh"; wait_for tower
  start use "$here/Use/run.sh"; start random "$here/Random/run.sh" 1000; wait_for use; wait_for random
  start branches "$here/Branches/run.sh"; wait_for branches; start branches-tiny env TICKS="$(python3 "$here/../unity/parts.py" tiny)" "$here/Branches/run.sh"; wait_for branches-tiny
  start random-phones env TICKS=WASM_SECOND_SWITCH "$here/Random/run.sh" 500 3; wait_for random-phones
  # Each module a second time in a new store, with the code that the first one made.
  start random-again env AGAIN=1 "$here/Random/run.sh" 500 9; wait_for random-again
  start stacks "$here/Stacks/run.sh"; wait_for stacks; start stacks-atomics env TICKS="WASM_ATOMICS;WASM_NO_GC" "$here/Stacks/run.sh" 3000; wait_for stacks-atomics; start stacks-proposal env TICKS="WASM_SWITCHING;WASM_ATOMICS;WASM_PROPOSALS" "$here/Stacks/proposal.sh"; wait_for stacks-proposal
  # The counter that modules get for a browser, run by the interpreter.
  start browser "$here/Browser/run.sh"; wait_for browser; start browser-core env TICKS="${none// /;}" "$here/Browser/run.sh" 300; wait_for browser-core
  # Each array of the core that finds no memory, and one module for several threads. The same with clang's sanitizers: test/Sanitizers/run.sh.
  start no-memory "$here/NoMemory/run.sh" 2; wait_for no-memory; start together "$here/Sanitizers/together/run.sh"; wait_for together
  # What fuzzers found worth keeping, once each. Hours of them: test/Fuzz/run.sh TARGET.
  start fuzz "$here/Fuzz/run.sh"; wait_for fuzz
  start random-slices env SLICES=1 "$here/Random/run.sh" 300 7; wait_for random-slices
fi
if part sizes; then start sizes python3 "$here/../tools/sizes.py" check; wait_for sizes; fi
if part spec; then
  start spec-2.0 "$here/Spec/run.sh" 2.0; wait_for spec-2.0
  start spec-own "$here/Spec/run.sh" own; wait_for spec-own; start spec-pages "$here/Spec/run.sh" custom-page-sizes; wait_for spec-pages
  for one in compact-import-section wide-arithmetic; do start spec-$one env TICKS=WASM_PROPOSALS "$here/Spec/run.sh" $one; wait_for spec-$one; done
  start spec-threads env TICKS=WASM_ATOMICS "$here/Spec/run.sh" threads; wait_for spec-threads; start spec-own-atomics env TICKS=WASM_ATOMICS "$here/Spec/run.sh" own; wait_for spec-own-atomics; start threads "$here/Threads/run.sh"; wait_for threads
  start spec-3.0 "$here/Spec/run.sh" 3.0; wait_for spec-3.0
  # The main loop that phones have: LoopTwice.cs.
  start spec-phones env TICKS=WASM_SECOND_SWITCH "$here/Spec/run.sh" 3.0; wait_for spec-phones; start spec-own-phones env TICKS="WASM_SECOND_SWITCH WASM_ATOMICS" "$here/Spec/run.sh" own; wait_for spec-own-phones
  # The same in short runs with pauses between.
  start spec-slices env SLICES=1 "$here/Spec/run.sh" 3.0; wait_for spec-slices
  start spec-2.0-core env TICKS="$none" "$here/Spec/run.sh" 2.0; wait_for spec-2.0-core
  # What the smallest build promises: Lime1, the features that compilers of C and Rust agree on.
  start lime1 env TICKS="$none" "$here/Spec/run.sh" lime1; wait_for lime1
fi
if part components; then
  start components "$here/Components/run.sh"; wait_for components; start programs "$here/ComponentPrograms/run.sh"; wait_for programs
  start components-attack env ONLY=comp PARTS=comp "$here/AttackAround/run.sh"; wait_for components-attack
  start converter "$here/ComponentConverter/run.sh"; wait_for converter; start converter-tasks "$here/ComponentConverter/tasks.sh"; wait_for converter-tasks; start attack-tasks "$here/AttackTasks/run.sh"; wait_for attack-tasks
  start http "$here/WasiHttp/run.sh"; wait_for http; start more "$here/WasiMore/run.sh"; wait_for more
  start components-core env TICKS=WASM_NO_VALIDATOR "$here/Components/run.sh"; wait_for components-core
  start components-sync env TICKS=WASM_NO_ASYNC "$here/Components/run.sh"; wait_for components-sync; start programs-sync env TICKS=WASM_NO_ASYNC "$here/ComponentPrograms/run.sh"; wait_for programs-sync
  start components-least env TICKS="WASM_NO_ASYNC WASM_NO_VALIDATOR" "$here/Components/run.sh"; wait_for components-least
fi
if part guests; then
  # One class for every guest: compiled plugins, scripts, and what editors say of the generated types.
  start guests "$here/Guests/run.sh"; wait_for guests; start guest-types "$here/Guests/types/run.sh"; start one-game "$here/../samples/one-game/run.sh"; wait_for guest-types; wait_for one-game
  # The same guests as components that plugins/components/join makes plain again.
  start guests-converted "$here/ComponentConverter/guests.sh"; wait_for guests-converted
  start guests-attack "$here/AttackGuests/run.sh"; wait_for guests-attack; start guests-attack2 "$here/AttackGuests2/run.sh"; wait_for guests-attack2
fi
if part pages; then
  # What the pages show, as somebody who copies it.
  start pages python3 "$here/Pages/pages.py"; wait_for pages
  # The kit of docs/live-game.md, with the class on that page.
  start live-game "$here/../samples/live-game/run.sh"; wait_for live-game
fi
if part languages; then
  # Programs of 14 languages. The first time downloads their tools, 900 MB.
  start languages "$here/Languages/run.sh"; wait_for languages; for one in known hostile libraries; do start languages-$one "$here/Languages/run.sh" $one; wait_for languages-$one; done
  # Programs that others published. The database in a file wants the wasi-sdk that languages brought.
  start ready "$here/../samples/ready/run.sh"; wait_for ready; start sqlite "$here/../samples/sqlite/run.sh"; wait_for sqlite
  start published "$here/Published/run.sh"; wait_for published
  start write-component python3 "$here/Pages/pages.py" own; wait_for write-component
  start language-components "$here/LanguageComponents/run.sh"; wait_for language-components
  # What a server can bring to a game with Tiny, in the languages that are built here.
  start later env HAVE=1 "$here/Later/run.sh"; wait_for later
  # On one with Full, and one with all that there is. Then on each app that is with players already.
  start later-full env HAVE=1 TICKS= "$here/Later/run.sh"; wait_for later-full; start later-all env HAVE=1 TICKS="WASM_ATOMICS;WASM_SWITCHING;WASM_PROPOSALS" "$here/Later/run.sh"; wait_for later-all
  start later-frozen env HAVE=1 "$here/Later/run.sh" frozen; wait_for later-frozen
fi
if part lower; then
  start lower "$here/Lower/run.sh"; wait_for lower
fi
if part safety; then
  attack() { "$here/Attack/build.sh" && { "$here/Attack/misbehave.sh" && "$here/Attack/objects.sh"; } | grep -E "WRONG|REPAIRED|tests,|slowest:" ; test "${PIPESTATUS[0]}" = 0; }
  start safety "$here/Safety/run.sh" 5000; wait_for safety
  start safety-proposals env TICKS=WASM_PROPOSALS "$here/Safety/run.sh" 1000; wait_for safety-proposals
  start safety-phones env TICKS=WASM_SECOND_SWITCH "$here/Safety/run.sh" 2000 3; wait_for safety-phones
  start safety-atomics env TICKS="WASM_ATOMICS;${none// /;}" "$here/Safety/run.sh" 1000; wait_for safety-atomics
  start safety-core env TICKS="${none// /;}" "$here/Safety/run.sh" 1000; wait_for safety-core
  start attack attack; wait_for attack
  start review "$here/Review/run.sh"; wait_for review
  # From a server to the phone: the loader, the component and the sample.
  start around env PARTS="loader unity examples" "$here/AttackAround/run.sh"; wait_for around
  start way "$here/AttackWay/run.sh"; wait_for way; start order "$here/AttackOrder/run.sh"; wait_for order; start tools "$here/AttackTools/run.sh"; wait_for tools; start stage "$here/AttackStage/run.sh"; wait_for stage; start month "$here/Month/run.sh"; wait_for month; start world "$here/World/run.sh" 14400; wait_for world; start files-attack "$here/AttackFiles/run.sh"; wait_for files-attack
fi
if part coverage; then start coverage "$here/coverage.sh"; wait_for coverage; fi
if part compiled; then
  # The same modules as C#, which tools/to-csharp writes.
  compiled="$here/../tools/to-csharp/test/run.sh"
  start compiled-limits "$compiled" net limits; wait_for compiled-limits; start compiled-attack "$here/Attack/compiled.sh"; wait_for compiled-attack
  start compiled-spec "$compiled" net spec 3.0; start compiled-half env HALF=3 SLICES=1 "$compiled" net spec 3.0; wait_for compiled-spec; wait_for compiled-half
  start compiled-random env HALF=5 "$compiled" net random 5 400 "tail exceptions memories"; wait_for compiled-random
fi
exit $code
