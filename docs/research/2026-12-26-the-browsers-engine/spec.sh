#!/usr/bin/env bash
# spec.sh [VERSION]: the official tests, 3.0 without it, with each module that the trial takes in the browser's own engine and the others interpreted. HOW: chromium jsc.
# In Chromium with checks written out and without five files that go through a null reference: V8 waits for a signal there, which a container may not give. Says what did not go as the standard wants, without traps that only have other words.
set -euo pipefail
here="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"; . "$here/../../../bench/common.sh"; cache="${TESTS:-$HOME/.cache/csharp-wasm-core-tests}/tests-${1:-3.0}"; test="$project/test"
python3 "$test/Spec/prepare.py" "${1:-3.0}" > /dev/null
app="$(EVERY=1 "$here/build.sh" "$test/Spec/Program.cs" "$test/Slices.cs" "$test/Safety/Build.cs" 2> "$BENCH/build/spec.log" | tail -1)"; [ -n "$app" ] || { tail -5 "$BENCH/build/spec.log"; exit 1; }
all="$(basename -s .txt "$cache"/*.txt | grep -vxE 'known|texts')"
for how in ${HOW:-chromium jsc}; do
  echo "== $how"; files="$all"; [ "$how" = jsc ] || files="$(echo "$all" | grep -vxE 'gc_array|gc_array_fill|gc_array_init_elem|gc_struct|ref_as_non_null')"
  # In parts: no page holds more than about 120 memories.
  echo "$files" | xargs -n 65 -P "${JOBS:-4}" sh -c 'out="$(mktemp)"; node "$@" > "$out" 2>&1; cat "$out"; rm "$out"' x "$bench/web.mjs" "$app" --browser "$how" --flag=--js-flags=--wasm-enforce-bounds-checks --files "$cache" --files "$test/Spec" -- "$cache" -known "$test/Spec/known.txt" > "$BENCH/build/spec-$how.txt" || true
  grep -vE '^left out| passed, |ended in Trap: .*; expected trap |^  at|^$' "$BENCH/build/spec-$how.txt" || true
  awk '/ files, .* passed, /{gsub(/[,:]/,""); n+=$1; p+=$7; for(i=1;i<NF;i++){if($(i+1)=="refused")r+=$i; if($(i+1)=="failed"&&$(i+2)!="for")f+=$i; if($(i+1)=="left")l+=$i}} / ended in Trap: .*; expected trap /{w++} END{print n " files: " p " passed, " w+0 " traps with other words, " f-w " wrong, " l " left out"}' "$BENCH/build/spec-$how.txt"
done
