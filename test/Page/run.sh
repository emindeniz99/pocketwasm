#!/usr/bin/env bash
# run.sh [garbage|compiled|sample]...: a module may never end the page. As programs for a browser, with Unity's own il2cpp and emscripten, and 1 MB for all calls, which the main thread of an iPhone has.
#   garbage   modules that make C# throw memory away without end, at the usual limits (Program.cs). A browser frees it between two frames only
#   compiled  the official tests that go too deep, with their modules as C# (tools/to-csharp): the limits have to stop them before the browser's stack ends, for C# cannot catch that
#   sample    the class Enemies, as docs/browser.md shows it, interpreted and in the browser's own engine: both say the same (Sample.cs)
# TICKS: parts of the core for garbage. WASM_NO_PIECES and WASM_SWITCHING have garbage of their own.
# BROWSERS: "webkitgtk jsc chromium" without it: a page in WebKitGTK, the engine of Safari as a program, and Chromium. firefox with FIREFOX, the path of one from Mozilla. bench/README.md says what they need.
set -euo pipefail
command -v wasm-tools > /dev/null || export PATH="$PATH:$HOME/.cache/tools/cargo/bin"
here="$(cd "$(dirname "$0")" && pwd)"; test="$(dirname "$here")"; . "$here/../../bench/common.sh"; "$bench/web.sh" >&2
[ $# -gt 0 ] || set -- garbage compiled sample
cache="${TESTS:-$HOME/.cache/csharp-wasm-core-tests}"; export WEB="${WEB:-js}" CHECKS=off; code=0; work="$(mktemp -d "$cache/page.XXXX")"
have=(); for one in ${BROWSERS:-webkitgtk jsc chromium}; do case $one in webkitgtk) [ -n "$(find /usr/lib -name MiniBrowser 2> /dev/null | head -1)" ] && command -v xvfb-run > /dev/null ;; jsc) command -v jsc > /dev/null ;; esac && have+=("$one") || echo "NOT TRIED: $one, which is not here"; done
page() { # BROWSER APP ARGUMENTS
  local how="$1" app="$2" stack=(--stack 1024); shift 2; [ "$how" != chromium ] || stack=(); timeout 120 node "$bench/web.mjs" "$app" --browser "$how" "${stack[@]}" --time 100 "${files[@]}" -- "$@" 2>&1; }
for part in "$@"; do case $part in
  garbage) for one in garbage alone switching; do wasm-tools parse "$here/$one.wat" -o "$work/$one.wasm"; done; files=(--files "$work"); jslib="$project/unity/Browser/WasmBrowser.jslib"
    dll="$(mktemp -d "$BENCH/build/dll.XXXX")"; ticks="WASM_BROWSER${TICKS:+;$TICKS}"; library "$dll" "$ticks" >&2; printf '%s\n' "-define:$ticks" "$here/Program.cs" > "$dll/files.rsp"
    app="$(LINK="--js-library $jslib -DJSLIB=$(sha256sum "$jslib" | cut -c1-12)" il2cpp page "$dll" "@$dll/files.rsp" Experimental | tail -1)"
    # A page for each, three at a time: they take 0.5 GB.
    names="$(page "${have[0]}" "$app" "$work" names)"; for how in "${have[@]}"; do i=0
      while read -r name; do (page "$how" "$app" "$work" "$name" > "$work/$how.$((i)).txt" || echo "FAILED $name" >> "$work/$how.$((i)).txt") < /dev/null & i=$((i + 1)); [ $((i % 3)) -ne 0 ] || wait; done <<< "$names"; wait
      said="$(cat "$work/$how".*.txt)"; grep -E 'WRONG|FAILED|PAGE|NOT DONE|ended with' <<< "$said" | cut -c1-250 && code=1; good=$(grep -c '^ok' <<< "$said" || true); echo "garbage, $how: $good of $i right"; [ "$good" = "$i" ] || code=1; done ;;
  compiled) python3 "$test/Spec/prepare.py" 3.0 > /dev/null; deep="$(grep -l exhaust "$cache"/tests-3.0/*.txt | xargs -n 1 basename -s .txt)"; mkdir -p "$work/src" "$work/deep"
    for one in $deep; do ln -s "$cache/tests-3.0/$one" "$cache/tests-3.0/$one.txt" "$work/deep/"; done; files=(--files "$work/deep" --files "$test/Spec")
    dotnet build "$project/tools/to-csharp" -c Release -v q -nologo -clp:NoSummary -o "$work/tool" > "$work/tool.txt"; cp "$project"/src/WasmCore/*.cs "$work/src/"
    line=$'if (check) new Validator(this, work).Check();\n#endif'; python3 "$project/tools/find_code.py" "$work/src/Module.cs" "$line" "$line"$'\nAttached.To(this);'
    dotnet "$work/tool/to-csharp.dll" -many "$work/deep" "$work/src/made" 0 > "$work/made.txt"
    # shellcheck disable=SC2046 # one argument per file
    dll="$(mktemp -d "$BENCH/build/dll.XXXX")"; csc "$dll" -target:library "-define:WASM_COMPILED" "-out:$dll/WasmCore.dll" $(sources "$work/src"); printf '%s\n' "-define:WASM_COMPILED" "$test/Spec/Program.cs" "$test/Slices.cs" "$test/Safety/Build.cs" > "$dll/files.rsp"
    app="$(il2cpp page-deep "$dll" "@$dll/files.rsp" Experimental | tail -1)"
    for how in "${have[@]}"; do said="$(page "$how" "$app" "$work/deep" -known "$test/Spec/known.txt")" || code=1; echo "compiled, $how: $(grep -m 1 "THE PAGE ENDS" <<< "$said" || tail -1 <<< "$said" | cut -c1-200)"; done ;;
  sample) wasm-tools parse "$here/enemies.wat" -o "$work/enemies.wasm"; files=(--files "$work"); jslib="$project/unity/Browser/WasmBrowser.jslib"
    python3 -I -c 'import re, sys; print(*[b for b in re.findall(r"^```csharp\n(.*?)^```", open(sys.argv[1]).read(), re.M | re.S) if "class Enemies" in b])' "$project/docs/browser.md" > "$work/Enemies.cs"
    dll="$(mktemp -d "$BENCH/build/dll.XXXX")"; library "$dll" WASM_BROWSER >&2; printf '%s\n' -define:WASM_BROWSER "$here/Sample.cs" "$work/Enemies.cs" > "$dll/files.rsp"
    app="$(LINK="--js-library $jslib -DJSLIB=$(sha256sum "$jslib" | cut -c1-12)" il2cpp page-sample "$dll" "@$dll/files.rsp" Experimental | tail -1)"
    for how in "${have[@]}"; do said="$(page "$how" "$app" "$work")" || code=1; grep -E 'runs in|parts|WRONG' <<< "$said" | sed "s/^/sample, $how: /"; grep -q '^ok' <<< "$said" && echo "sample, $how: $(grep '^ok' <<< "$said")" || { code=1; tail -3 <<< "$said"; }; done ;;
  *) echo "no part $part" >&2; exit 2 ;;
esac; done
exit $code
