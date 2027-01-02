#!/usr/bin/env bash
# il2cpp.sh [spec|random|safety|phones|stacks|use|wasi|components|programs|http|sockets|more|converter|tasks|guests|ages|repairs|open-door|lower|later|extism|languages|web...]: the tests as programs that Unity's il2cpp makes, for Linux: faults that .NET hides show there. Without a name: all but extism, which needs cargo and go, languages, which runs what test/Languages/run.sh built, and web: the official tests of 3.0 in Chromium, built with Unity's own emscripten and without the checks, as a game for WebGL, the limits of the stack there, what a page has room for (Page/run.sh), and modules in the browser's own engine (Browser/web.sh). It needs Playwright, and for the stack of an iPhone jsc (Ubuntu: libjavascriptcoregtk-bin).
# What it needs and where it writes: bench/README.md. TICKS: the parts of the core, all of them without it. OPT: -O3 or -Os. ARCH: x64, or arm64, which qemu runs, some 20 times slower.
# SAFETY: the parts of safety, "callbacks edges attacks" without it.
# CHECKS=off: as Unity builds for WebGL when a game leaves "Enable Exceptions" as it is, without the checks of arrays and of null that a class does not ask for. Then a fault is a write outside of an array, so it also looks through the C++.
set -euo pipefail
command -v wasm-tools > /dev/null || export PATH="$PATH:$HOME/.cache/tools/cargo/bin"
here="$(cd "$(dirname "$0")" && pwd)"; . "$here/../bench/common.sh"; "$bench/unity.sh" >&2; [ "${ARCH:-x64}" = x64 ] || "$bench/arm64.sh" >&2
[ "${ARCH:-x64}" = x64 ] || export SLOWER=20
cache="${TESTS:-$HOME/.cache/pocketwasm-tests}"; export OPT="${OPT:--O3}"
ticks="${TICKS-WASM_SIGNATURES}"
[ $# -gt 0 ] || set -- spec random safety phones stacks use wasi components programs http sockets more converter tasks guests ages repairs lower later open-door open-door
dll="$(mktemp -d "$BENCH/build/dll.XXXX")"; library "$dll" "$ticks"
program() { # NAME FOLDER: prints the folder of the program
  { echo "-define:$ticks"; sources "$here/$2" | grep -v -e /programs/ -e /wrong/ -e /page/ -e /Repairs/Size.cs; case $1 in objects) echo "-define:TRANSLATED"; echo "$here/Safety/Atomics.cs"; echo "$here/Safety/Build.cs" ;; use | together) echo "$here/Safety/Build.cs" ;; wasi) echo "$here/Safety/Build.cs"; echo "$here/../plugins/files/RealFolder.cs" ;; extism) echo "$here/Safety/Build.cs"; sources "$here/../plugins/extism" ;; languages) echo "$here/Safety/Build.cs"; sources "$here/../plugins/languages" ;; http) echo "$here/Safety/Build.cs"; sources "$here/../plugins/components/host" ;; more) sources "$here/../plugins/components/host" ;; guests | ages) generator ;; repairs) generator; echo "$here/../samples/repairs/Repairs.cs"; ls "$made"/*.cs ;; programs) echo "$here/Wasi/Raw.cs" ;; random) echo "$here/Slices.cs" ;; spec) echo "$here/Slices.cs"; echo "$here/Safety/Build.cs" ;; esac; } > "$dll/$1.rsp"
  il2cpp "test-$1" "$dll" "@$dll/$1.rsp" Experimental
}
# The main loop that phones have: LoopTwice.cs.
phones() { ticks="$ticks;WASM_SECOND_SWITCH"; dll="$(mktemp -d "$BENCH/build/dll.XXXX")"; library "$dll" "$ticks"; one "$1"; }
one() { # NAME: one kind of test
  local code=0 out
  case $1 in
    spec) python3 "$here/Spec/prepare.py"; app="$(program spec Spec)"
      for v in 2.0 3.0 own custom-page-sizes; do run "$app" "$cache/tests-$v" -known "$here/Spec/known.txt" | grep -v '^left out' || code=1; done
      [[ "$ticks" != *WASM_ATOMICS* ]] || run "$app" "$cache/tests-threads" -known "$here/Spec/known.txt" | grep -v '^left out' || code=1
      SLICES=1 run "$app" "$cache/tests-3.0" -known "$here/Spec/known.txt" | grep -v '^left out' || code=1 ;;
    web) "$bench/web.sh" >&2; python3 "$here/Spec/prepare.py" > /dev/null; app="$(WEB="${WEB:-js}" CHECKS=off KEEP=1 program spec Spec)"
      node "$bench/web.mjs" "$app" --files "$cache/tests-3.0" --files "$here/Spec" -- "$cache/tests-3.0" -known "$here/Spec/known.txt" | grep -v '^left out' || code=1
      { read -r app; read -r files; } < <(CHECKS=off "$here/AttackAround/stack.sh" web 2> /dev/null); how=(--with chromium); ! command -v jsc > /dev/null || how+=(--with jsc --stack 1024)
      for one in "${how[*]:0:2}" "${how[*]:2}"; do [ -n "$one" ] || { echo "NOT TRIED: the stack of an iPhone, for there is no jsc"; continue; }; read -ra one <<< "$one"
        said="$(node "$here/AttackAround/web-stack.mjs" "$app" "$files" --hold 0 0 "${one[@]}")" || { code=1; grep -E "THE PAGE ENDS|FAILED|ended with" <<< "$said"; }; echo "stack, ${one[*]:1}: $(grep -c HELD <<< "$said") ways hold, $(grep -c "THE PAGE ENDS" <<< "$said") end the page"; done
      # A module may not end the page.
      "$here/Page/run.sh" || code=1
      # Plugins that came after the game, and scripts: interpreted, and in the browser's own engine.
      HAVE=1 "$here/Later/run.sh" web || code=1; "$here/../docs/research/scripts/later-on-the-web/fast.sh" test || code=1
      # Modules in the browser's own engine.
      "$here/Browser/web.sh" || code=1 ;;
    random) where=where; [[ "$ticks" != *WASM_NO_TRACES* ]] || where=""; app="$(program random Random)"; out="$(mktemp -d "$cache/random.XXXX")"
      for i in 0 1 2 3 4; do parts=("" "$where simd tail exceptions memories" "simd" "tail exceptions" "$where simd operations")
        node --experimental-wasm-exnref "$here/Random/make.js" $((5000 + i)) $((i < 4 ? 3000 : 30)) "${parts[$i]}" > "$out/$i.txt"; [[ "${parts[$i]}" = where* ]] && more=("" -where) || more=(); run "$app" "$out/$i.txt" "${more[@]}" || code=1
      done
      [[ "$ticks" != *WASM_ATOMICS* ]] || for i in 7 8; do parts[7]="$where simd tail exceptions memories atomics"; parts[8]="$where simd atomics operations"
        node --experimental-wasm-exnref "$here/Random/make.js" $((5000 + i)) $((i < 8 ? 3000 : 1)) "${parts[$i]}" > "$out/$i.txt"; [[ "${parts[$i]}" = where* ]] && more=("" -where) || more=(); run "$app" "$out/$i.txt" "${more[@]}" || code=1
      done
      [[ "$ticks" = *WASM_NO_GC* ]] || for i in 5 6; do parts[5]=""; parts[6]="$where simd exceptions"
        node --experimental-wasm-exnref "$here/Random/objects.js" $((5000 + i)) 3000 "${parts[$i]}" > "$out/$i.txt"; [[ "${parts[$i]}" = where* ]] && more=("" -where) || more=(); run "$app" "$out/$i.txt" "${more[@]}" || code=1
      done ;;
    safety) app="$(program safety Safety)"; out="$(mktemp -d "$cache/safety.XXXX")"
      for part in ${SAFETY:-callbacks edges attacks}; do [ $part = callbacks ] && stack=$([ "$OPT" = -O0 ] && echo 512 || echo 256) || stack=""; STACK=$stack run "$app" $part > "$out/$part.txt" || { code=1; grep WRONG "$out/$part.txt" || tail -3 "$out/$part.txt"; }; echo "$part: $(tail -1 "$out/$part.txt")"; done
      node --experimental-wasm-exnref "$here/Random/make.js" 78 2000 "simd tail exceptions" > "$out/modules.txt"
      [[ "$ticks" = *WASM_NO_GC* ]] || node --experimental-wasm-exnref "$here/Random/objects.js" 79 1000 "simd exceptions" | grep ^G >> "$out/modules.txt"
      for off in "" -off; do run "$app" damage 5 10000 "$out/modules.txt" $off | cut -c1-300 || code=1; done ;;
    together) app="$(program together Sanitizers/together)"; out="$(mktemp -d "$cache/together.XXXX")"
      node --experimental-wasm-exnref "$here/Random/make.js" 71 "${COUNT:-60}" "simd tail exceptions memories" | grep ^M > "$out/modules.txt"; node --experimental-wasm-exnref "$here/Random/objects.js" 72 "${COUNT:-60}" "simd exceptions" | grep ^G >> "$out/modules.txt"
      run "$app" "$out/modules.txt" || code=1 ;;
    stacks) app="$(program stacks Stacks)"; file="$(FILL=1 TICKS="$ticks" "$here/Stacks/run.sh")"; run "$app" "$file" $((100000 / ${SLOWER:-1})) || code=1; run "$app" "$file" $((300000 / ${SLOWER:-1})) time
      [[ "$ticks" = *WASM_NO_GC* || "$ticks" = *WASM_NO_EXCEPTIONS* ]] || run "$app" official "$(FILL=1 env -u FLAGS "$here/Stacks/proposal.sh" 2> /dev/null)" || code=1 ;;
    use) app="$(program use Use)"; run "$app" "$(FILL=1 env -u FLAGS "$here/Use/run.sh")" || code=1 ;;
    components | programs | http | sockets | more) ticks="$ticks;WASM_COMPONENTS;WASM_SOCKETS"; dll="$(mktemp -d "$BENCH/build/dll.XXXX")"; library "$dll" "$ticks" ;;&
    # TIME=time: what a call costs, with MANY marked functions.
    repairs) ticks="$ticks;WASM_GUESTS"; dll="$(mktemp -d "$BENCH/build/dll.XXXX")"; library "$dll" "$ticks"; made="$(FILL=1 "$here/Repairs/run.sh")"; app="$(program repairs Repairs)"; run "$app" "$made" ${TIME:-} || code=1 ;;
    guests) all="$(FILL=1 env -u FLAGS "$here/Guests/run.sh" | tail -1)"; (ticks="$ticks;WASM_GUESTS"; dll="$(mktemp -d "$BENCH/build/dll.XXXX")"; library "$dll" "$ticks"; app="$(program guests Guests)"; run "$app" "$all") || code=1
      # As a new project of Unity has them.
      (ticks="$(python3 "$here/../unity/parts.py" tiny);WASM_GUESTS"; dll="$(mktemp -d "$BENCH/build/dll.XXXX")"; library "$dll" "$ticks"; app="$(program guests Guests)"; bad=0; for part in changes JavaScript Lua $([ ! -f "$all/python.wasm" ] || echo Python); do run "$app" "$all" $part || bad=1; done; [ ! -d "$all/new" ] || run "$app" "$all/new" kotlin-lowered || bad=1; exit $bad) || code=1 ;;
    # One plugin in an old app and in a new one, each with all parts and with those of a new project.
    ages) all="$(FILL=1 env -u FLAGS "$here/Ages/run.sh" | tail -1)"; for age in "" ";NEWER"; do for parts in full tiny; do
        (more="$ticks"; [ $parts = full ] || more="$(python3 "$here/../unity/parts.py" tiny)"; ticks="$more;WASM_GUESTS$age"; dll="$(mktemp -d "$BENCH/build/dll.XXXX")"; library "$dll" "$ticks"; app="$(program ages Ages)"; run "$app" "$all/$parts"/*.wasm) || code=1; done; done ;;
    components) tests="$(python3 "$here/Components/prepare.py")"; app="$(program components Components)"
      run "$app" bombs | grep -E "WRONG|did harm" || code=1; run "$app" host "$tests-own/host.wasm" || code=1; run "$app" "$tests-own" -words || code=1
      for steps in "" 7; do SLICES=$steps run "$app" "$tests" -known "$here/Components/known.txt" || code=1; done ;;
    programs) app="$(program programs ComponentPrograms)"; read -ra arguments <<< "$(FILL=1 env -u FLAGS "$here/ComponentPrograms/run.sh")"; BEFORE="$here/Sockets/six.sh" run "$app" "${arguments[@]}" || code=1 ;;
    sockets) app="$(program sockets Sockets)"; APP="$app/app" "$here/Sockets/each.sh" "$(FILL=1 env -u FLAGS "$here/Sockets/run.sh" | tail -1)" || code=1 ;;
    more) app="$(program more WasiMore)"; read -ra arguments <<< "$(FILL=1 env -u FLAGS "$here/WasiMore/run.sh")"; run "$app" "${arguments[@]}" || code=1 ;;
    converter | tasks) [ "${ARCH:-x64}" = x64 ] || { echo "NOT TRIED $1: only for x64"; return 0; }; if [ "$1" = tasks ]; then "$here/ComponentConverter/tasks.sh" il2cpp; else "$here/ComponentConverter/run.sh" il2cpp; fi || code=1 ;;
    http) app="$(program http WasiHttp)"; APP="$app/app" "$here/WasiHttp/each.sh" "$(FILL=1 env -u FLAGS "$here/WasiHttp/run.sh" | tail -1)" || code=1 ;;
    wasi) app="$(program wasi Wasi)"; read -ra arguments <<< "$(FILL=1 env -u FLAGS "$here/Wasi/run.sh")"; BEFORE="$here/Wasi/small.sh" run "$app" "${arguments[@]}" || code=1 ;;
    # numbers: double.Parse of Unity is wrong in the last bit for 27 of 20,000 texts, so 54 checks fail.
    languages) app="$(program languages Languages)"; [ "${ARCH:-x64}" = x64 ] || { echo "only for x64"; return 1; }; RUNNER="$app/app" "$here/Languages/run.sh" again || code=1; for part in hostile\ 30 "numbers $cache/languages/work/numbers.txt 60" "libraries $cache/languages/work/side-main.wasm $cache/languages/work/side.wasm $cache/languages/work/parser.wasm $cache/languages/tools/grammars/node_modules/tree-sitter-wasms/out"; do "$app/app" $part || code=1; done ;;
    # On a core without the parts of 3.0.
    lower) ticks="TRANSLATED;WASM_NO_SIMD;WASM_NO_RELAXED_SIMD;WASM_NO_EXCEPTIONS;WASM_NO_TAIL_CALLS;WASM_NO_FUNCTION_REFERENCES;WASM_NO_GC;WASM_NO_MEMORIES"; dll="$(mktemp -d "$BENCH/build/dll.XXXX")"; library "$dll" "$ticks"; apps="$(mktemp -d "$BENCH/build/apps.XXXX")"
      for name in spec:Spec random:Random objects:Lower languages:Languages stacks:Stacks; do ln -s "$(program ${name%:*} ${name#*:})" "$apps/${name#*:}"; done
      APPS="$apps" "$here/Lower/run.sh" official random objects stacks module programs || code=1 ;;
    # A game with Tiny, and all that comes after it.
    later) [ "${ARCH:-x64}" = x64 ] || { echo "NOT TRIED later: only for x64"; return 0; }; HAVE=1 "$here/Later/run.sh" il2cpp || code=1 ;;
    open-door) "$here/OpenDoor/il2cpp.sh" || code=1 ;;
    extism) app="$(program extism Extism)"; read -ra arguments <<< "$(FILL=1 env -u FLAGS "$here/Extism/run.sh")"; run "$app" "${arguments[@]}" || code=1 ;;
  esac
  return $code
}
out="$(mktemp -d "$BENCH/build/said.XXXX")"; whole=1; . "$here/pool.sh"
for test in "$@"; do if [ "$test" = phones ]; then for part in spec random safety; do start "il2cpp-phones-$part" phones $part; done; else start "il2cpp-$test" one "$test"; fi; done
go; exit $code
