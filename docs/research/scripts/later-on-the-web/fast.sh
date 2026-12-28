#!/usr/bin/env bash
# fast.sh test|speed: the ticks Fast JavaScript and Fast Lua in a program for a browser, made by Unity's il2cpp and emscripten without il2cpp's checks of arrays. BROWSERS: "chromium" without it.
#   test   the tests of the guests, test/Guests, without the ticks and with them, and its scripts with the engine in the browser's own one. They say how many functions reach into an array without a check
#   speed  nine small games and nine kinds of calls, bench/programs/Calls.cs, best of 3 pages: interpreted, with the ticks, and in the browser's own engine. Leave the machine alone meanwhile
# The ticks went on 2026-12-28 (../../2026-12-27-fast-scripts-with-one-tick.md), and "test" has no part for them since. "speed" needs a commit with them.
# Needs what test/Guests/run.sh and bench/web.sh need. Nothing that it builds may be published.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; . "$here/../../../../bench/common.sh"; "$bench/unity.sh" >&2; "$bench/web.sh" >&2; jslib="$project/unity/Browser/WasmBrowser.jslib"
export WEB="${WEB:-js}" CHECKS=off OPT="${OPT:--O3}" LINK="--js-library $jslib -DJSLIB=$(sha256sum "$jslib" | cut -c1-12)"; code=0; fast="WASM_COMPILED;WASM_FAST_JAVASCRIPT;WASM_FAST_LUA"
build() { # NAME TICKS FILES...: prints the folder of the program
  local name="$1" ticks="$2" dll; shift 2; dll="$(mktemp -d "$BENCH/build/dll.XXXX")"; library "$dll" "$ticks" >&2
  { echo "-define:$ticks"; generator; printf '%s\n' "$@"; } > "$dll/main.rsp"; il2cpp "$name" "$dll" "@$dll/main.rsp" Experimental > "$dll/said" || { cat "$dll/said" >&2; return 1; }; grep "of an array" "$dll/said" >&2 || true; tail -1 "$dll/said"; }
page() { node "$bench/web.mjs" "$1" --browser "$2" --time 500 --files "$3" -- "${@:4}" 2>&1; } # APP BROWSER FOLDER ARGUMENTS
case "${1:-}" in
test) files="${FILES:-$(FILL=1 "$project/test/Guests/run.sh" | tail -1)}"; mapfile -t tests < <(sources "$project/test/Guests" | grep -v -e /programs/ -e /wrong/ -e /page/)
  for more in ${ONLY-"" ";WASM_BROWSER"}; do app="$(build web-guests "WASM_SIGNATURES;WASM_GUESTS$more" "${tests[@]}")"
    parts=(plugins kotlin kotlin-lowered others shapes offers JavaScript Lua); [ "$more" != ";WASM_BROWSER" ] || parts=(JavaScript Lua); said="$(mktemp -d "$BENCH/build/guests.XXXX")"
    for browser in ${BROWSERS:-chromium}; do echo "== $browser, ${more:-interpreted}"; i=0
      for part in "${parts[@]}"; do (page "$app" "$browser" "$files" "$files" "$part" > "$said/$browser.$part" || echo "WRONG $part ended so") & i=$((i + 1)); [ $((i % 3)) -ne 0 ] || wait; done; wait
      for part in "${parts[@]}"; do sed "s/^/$part: /" "$said/$browser.$part" | tail -20 | cut -c1-400; grep -q ' checks, 0 wrong$' "$said/$browser.$part" || code=1; done; done; done ;;
speed) work="$(mktemp -d "$BENCH/build/fast.XXXX")"; cp "$project"/plugins/guests/engines/{quickjs,lua}.wasm "$work/"; games="$project/docs/research/scripts/engines"
  cp "$games/games.lua" "$work/lua.games"; { echo -n "const GAMES = "; cat "$bench/programs/games.js" "$games/driver.js"; } > "$work/quickjs.games"
  declare -A apps; for one in "interpreted=NONE" "ticks=$fast" "browser=WASM_BROWSER"; do apps[${one%%=*}]="$(build "web-calls-${one%%=*}" "WASM_GUESTS;WASM_NO_GUEST_PLUGINS;${one#*=}" "$bench/programs/Calls.cs")"; done
  for browser in ${BROWSERS:-chromium}; do for _ in 1 2 3; do for how in interpreted ticks browser; do for engine in quickjs lua; do
    page "${apps[$how]}" "$browser" "$work" "$work/$engine.wasm" games "$work/$engine.games" | sed "s/^/$browser $how $engine /"; page "${apps[$how]}" "$browser" "$work" "$work/$engine.wasm" 2000 20 | sed "s/^/$browser $how $engine /"; done; done; done; done > "$work/all.txt"
  python3 -I - "$work/all.txt" <<'P'
import math, sys
best, order = {}, []
for line in open(sys.argv[1]):
    w = line.split()
    if len(w) < 6 or w[5] not in ("ms", "ns"):
        print("SAID", line.strip()[:300]); continue
    key = (w[0], w[2], w[5], w[3])
    if key not in order: order.append(key)
    best[key, w[1]] = min(float(w[4]), best.get((key, w[1]), 1e99))
hows = ("interpreted", "ticks", "browser")
print("| Browser | Script | | Interpreted | Ticks | Browser's engine |\n|---|---|---|---:|---:|---:|")
for key in order:
    if key[3] != "empty": print("| %s | %s | %s, %s | %s |" % (key[0], key[1], key[3], key[2], " | ".join("%.3g" % best.get((key, h), float("nan")) for h in hows)))
for group in dict.fromkeys(k[:3] for k in order):
    keys = [k for k in order if k[:3] == group and k[3] != "empty"]
    print("%s, %s: mean of %d, times as fast as interpreted: ticks %.1f, browser %.1f; interpreted %.3g %s" % (group[0], group[1], len(keys), *(math.exp(sum(math.log(best[k, "interpreted"] / best[k, h]) for k in keys) / len(keys)) for h in hows[1:]), math.exp(sum(math.log(best[k, "interpreted"]) for k in keys) / len(keys)), group[2]))
P
  ;;
*) sed -n '2,/^set/s/^# \?//p' "$0" | sed '$d'; exit 2 ;;
esac
exit $code
