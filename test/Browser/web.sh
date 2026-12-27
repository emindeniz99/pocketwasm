#!/usr/bin/env bash
# web.sh [PART...]: modules in the browser's own engine, below the core as a WebGL game has it, with Unity's own emscripten and without il2cpp's checks. In Chromium, and in jsc, the engine of Safari, with 1 MB for all calls as an iPhone has it. BROWSERS: other ones that bench/web.mjs knows, such as firefox with FIREFOX.
#   game      what a game does, in the browser and in the interpreter; what only the browser has; the end of the stack
#   spec      the official tests of 3.0: whatever the browser takes runs there. What fails and why: known.txt
#   random    random modules, against what V8 of Node says
#   attacks   modules that do not want to end: the counter stops each, and how long a step takes
#   damaged   damaged modules, without the validator
#   costs     how long single things take. Only when you name it
# Without a name: all but costs. WEB=wasm: exceptions of WebAssembly itself. Needs what bench/README.md says for the browser, wasm-tools, and rustc with wasm32-wasip1.
# The counter itself is tested without a browser: run.sh.
set -euo pipefail
command -v wasm-tools > /dev/null || export PATH="$PATH:$HOME/.cache/tools/cargo/bin"
here="$(cd "$(dirname "$0")" && pwd)"; test="$(dirname "$here")"; . "$here/../../bench/common.sh"; "$bench/web.sh" >&2
[ $# -gt 0 ] || set -- game attacks damaged spec random
cache="${TESTS:-$HOME/.cache/csharp-wasm-core-tests}"; jslib="$project/unity/Browser/WasmBrowser.jslib"
export WEB="${WEB:-js}" CHECKS=off KEEP=1 OPT="${OPT:--O3}" LINK="--js-library $jslib -DJSLIB=$(sha256sum "$jslib" | cut -c1-12)"
ticks="WASM_BROWSER${TICKS:+;$TICKS}"; dll="$(mktemp -d "$BENCH/build/dll.XXXX")"; library "$dll" "$ticks" >&2
program() { local name="$1"; shift; { echo "-define:$ticks"; printf '%s\n' "$@"; } > "$dll/$name.rsp"; il2cpp "browser-$name" "$dll" "@$dll/$name.rsp" Experimental | tee "$dll/$name.txt" >&2; head -1 "$dll/$name.txt"; }
# A container may not give V8 the signals that it waits for at the end of a memory, so there it writes the checks out. "costs" is without that.
code=0; careful=(--flag=--js-flags=--wasm-enforce-bounds-checks); plain=("${careful[@]}")
run() { # BROWSER PROGRAM ARGUMENTS: files of this computer have the same names there
  local how="$1" app="$2" stack=8192; shift 2; [ "$how" = chromium ] || stack="${CALLS:-1024}"; [ -n "$app" ] || { echo "no program"; return 1; }
  node "$bench/web.mjs" "$app" --browser "$how" --stack "$stack" "${plain[@]}" "${files[@]}" -- "$@"
}
for part in "$@"; do for how in ${BROWSERS:-chromium jsc}; do
  [ "$how" != jsc ] || command -v jsc > /dev/null || { echo "NOT TRIED: $part in jsc, which is not here (Ubuntu: libjavascriptcoregtk-bin)"; continue; }
  case $part in
    game | costs | attacks | damaged) modules="$("$bench/modules.sh")"; for one in game stacks through; do wasm-tools parse "$here/$one.wat" -o "$modules/$one.wasm"; done; rustc --target wasm32-wasip1 -O -C strip=symbols "$here/wasi.rs" -o "$modules/wasi.wasm"
      mkdir -p "$modules/attacks"; for one in "$here"/attacks/*.wat; do wasm-tools parse "$one" -o "$modules/attacks/$(basename "$one" .wat).wasm"; done
      node --experimental-wasm-exnref "$test/Random/make.js" 77 600 "simd tail exceptions alone" > "$modules/random.txt"
      files=(--files "$modules"); app="$(program game "$here/Game.cs" 2> /dev/null)"
      case $part in costs) what=(costs); plain=() ;; attacks) what=(attacks); plain=() ;; damaged) what=("damaged 5 ${COUNT:-20000}") ;; *) what=(compare edge)
          # C# that the end of the stack cut off may not go on.
          said="$(run "$how" "$app" "$modules" cut 2>&1 || true)"; if grep -q "THE PAGE ENDS" <<< "$said" && ! grep -q "goes on" <<< "$said"; then echo "$how: C# that was cut off ends the page"; else code=1; echo "$how: WRONG, C# was cut off: $(head -5 <<< "$said")"; fi ;; esac
      # shellcheck disable=SC2086 # several arguments
      for one in "${what[@]}"; do said="$(run "$how" "$app" "$modules" $one)" || code=1; echo "$how: $said"; done; plain=("${careful[@]}") ;;
    spec) python3 "$test/Spec/prepare.py" > /dev/null; tests="$cache/tests-3.0"; files=(--files "$tests" --files "$test/Spec" --files "$here"); app="$(program spec "$test/Spec/Program.cs" "$test/Slices.cs" "$test/Safety/Build.cs" 2> /dev/null)"
      # Five files go through a null reference, for which V8 needs a signal too. bench/web.mjs shows a page without any of our code that ends the same way.
      all="$(basename -s .txt "$tests"/*.txt)"; [ "$how" != chromium ] || all="$(grep -vxE 'gc_array|gc_array_fill|gc_array_init_elem|gc_struct|ref_as_non_null' <<< "$all")"
      # shellcheck disable=SC2086 # one argument for each
      run "$how" "$app" "$tests" -known "$test/Spec/known.txt" -known "$here/known.txt" -known "$here/known-$how.txt" $all | grep -v '^left out' | sed "s/^/$how: /" || code=1 ;;
    random) work="$(mktemp -d "$cache/random.XXXX")"; files=(--files "$work"); app="$(program random "$test/Random/Program.cs" "$test/Slices.cs" 2> /dev/null)"
      for i in 1 2 3; do parts=("" "simd tail exceptions alone" "tail alone" "alone"); node --experimental-wasm-exnref "$test/Random/make.js" $((9000 + i)) "${COUNT:-1000}" "${parts[$i]}" > "$work/$i.txt"
        said="$(run "$how" "$app" "$work/$i.txt")" || code=1; echo "$how: $said"; done ;;
    *) echo "no part $part: see the first lines of web.sh" >&2; exit 2 ;;
  esac
done; done
exit $code
