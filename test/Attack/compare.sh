#!/usr/bin/env bash
# compare.sh LIST [JOBS]: runs the programs of a list (see Programs.cs) in V8 and in the core, and compares. APP: the folder that il2cpp.sh printed. Without it .NET runs the core: BIN, or what build.sh made.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; list="$(realpath "$1")"; jobs="${2:-4}"; out="$(mktemp -d "$(dirname "$list")/compare.XXXX")"
if [ -n "${APP:-}" ]; then core=("$APP/app"); else core=(dotnet "${BIN:-${TESTS:-$HOME/.cache/csharp-wasm-core-tests}/bin/attack}/attack.dll"); fi
one() { timeout "${SECONDS_EACH:-240}" node --experimental-wasm-exnref --stack-size=3900 "$here/v8.mjs" "$list" "$out/v8.$1" "$1" "$jobs" || echo "V8, part $1: ended with $?"; (cd "$(dirname "${core[-1]}")" && timeout "${SECONDS_EACH:-240}" "${core[@]}" programs "$list" "$out/core.$1" "$1" "$jobs" "$out/v8.$1") || echo "core, part $1: ended with $?"; }
ulimit -s 65536 || true
for i in $(seq 0 $((jobs - 1))); do one "$i" & done; wait
python3 -I - "$out" "$jobs" "$list" <<'PY'
import collections, sys
out, jobs, listed = sys.argv[1], int(sys.argv[2]), [x for x in open(sys.argv[3]) if x.strip()]
def read(who):
    r = {}
    for i in range(jobs):
        try: lines = open(f"{out}/{who}.{i}")
        except FileNotFoundError: continue
        for line in lines:
            f = line.rstrip("\n").split("\t"); r[int(f[0])] = (f[-5], f[-4], f[-3], int(f[-2]), int(f[-1]), "\t".join(f[1:-5]))
    return r
# V8 has one message for two traps of an indirect call. How deep calls may go is each engine's own, so what happens after that says nothing.
same = lambda x: (x[0].replace('uninitialized element', 'indirect call type mismatch'),) + x[1:3] if x[0] != 'endless' and not x[0].startswith('Limit out of fuel') else 'endless'
v8, core = read("v8"), read("core"); differ = deep = unfinished = 0; ends = collections.Counter()
for i in range(len(listed)):
    a, b = v8.get(i), core.get(i)
    if a and b: ends[" ".join(a[0].split()[:2])[:40]] += 1
    if a and b and same(a) != same(b) and "call stack exhausted" in a[0] + b[0]: deep += 1; continue
    if a and b and b[0].startswith("Limit out of fuel") and b[4] >= 4e10: unfinished += 1; print("NOT FINISHED in 40 billion steps", listed[i].strip()[-100:]); continue
    if a is None or b is None or same(a) != same(b):
        differ += 1
        if differ <= 25: print("DIFFERS", i, listed[i].strip()[-150:], "\n   V8  ", a and a[:4], "\n   core", b and tuple(str(x)[:400] for x in b[:4]))
print(f"{len(listed)} programs, {differ} differ, {deep} end at the depth of an engine, {unfinished} not finished; {sum(x[4] for x in core.values()) / 1e9:.2f} billion steps in the core; ends: {dict(ends.most_common(8))}; {out}")
sys.exit(differ > 0)
PY
