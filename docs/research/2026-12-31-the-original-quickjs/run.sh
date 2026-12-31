#!/usr/bin/env bash
# run.sh NAME=SWITCHES...: builds QuickJS-ng 0.19.0 with some of the changes that we had in 0.18.0, and prints for each file its KB, zipped, its steps, and its milliseconds in the nine games as IL2CPP code for x64, the best of ROUNDS (24) that take turns. Such as: run.sh original= shapes=SHAPES two="SHAPES SPREAD"
# The switches: HINTS COUNTER HASH NUMBERS TEXTS LITERAL SHAPES SPREAD APPLY FOROF MALLOC FREE ARENA NEXT LET. FILE.wasm in place of NAME=SWITCHES: a file that is there. CORE: the processor for the times, the last one.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; . "$here/../../../bench/common.sh"; guests="$project/plugins/guests"; . "$guests/tools.sh"; engines="$here/../scripts/engines"; work="$(mktemp -d "$BENCH/original.XXXX")"
git -C "$project" show 8192d22d:plugins/guests/quickjs.patch > "$work/old.patch"; python3 "$here/changes.py" "$work/old.patch" "$QUICKJS/quickjs.c" "$work/changed.c"
files=()
for one in "$@"; do
  if [ -f "$one" ]; then cp "$one" "$work/"; files+=("$(basename "$one" .wasm)"); continue; fi
  name="${one%%=*}"; flags=""; for s in HINTS COUNTER HASH NUMBERS TEXTS LITERAL SHAPES SPREAD APPLY FOROF MALLOC FREE ARENA NEXT LET; do [[ " ${one#*=} " = *" $s "* ]] && flags+=" -D$s=1" || flags+=" -D$s=0"; done
  cp -r "$guests" "$work/guests-$name"; sed -i "s|name=\"the original\"|cp $work/changed.c \"\$work/quickjs.c\"; name=\"a trial\"|; s|-DNDEBUG |&$flags |" "$work/guests-$name/build.sh"
  "$work/guests-$name/build.sh" quickjs "$work/$name.wasm" > /dev/null; files+=("$name")
done
for f in "${files[@]}"; do echo "$f: $(gzip -9 < "$work/$f.wasm" | wc -c) bytes zipped, $("$here/../scripts/quickjs/try.sh" steps "$work/$f.wasm" | tail -1) thousand steps"; done
{ echo -n "const GAMES = "; cat "$bench/programs/games.js" "$engines/driver.js"; } > "$work/games.js"; "$bench/unity.sh" >&2; library "$work/dll" ""; app="$(OPT=-O3 il2cpp engines "$work/dll" "$engines/Engines.cs" Minimal)"
for _ in $(seq "${ROUNDS:-24}"); do for f in "${files[@]}"; do taskset -c "${CORE:-$(($(nproc) - 1))}" "$app/app" guests-quickjs "$work/$f.wasm" "$work/games.js" | sed -n "s/^  \(entities .*\)  mean.*/$f \1/p"; done; done | python3 -I -c '
import math, sys
best = {}
for line in sys.stdin:
    f, *w = line.split()
    b = best.setdefault(f, {})
    for name, ms in zip(w[::2], w[1::2]):
        b[name] = min(b.get(name, 1e9), float(ms))
for f, b in best.items():
    print("%s: %.1f ms" % (f, math.exp(sum(map(math.log, b.values())) / len(b))), *("%s %.1f" % x for x in b.items()))'
rm -r "$work"
