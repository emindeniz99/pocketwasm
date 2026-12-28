#!/usr/bin/env bash
# shares.sh [SHARE...]: how much of the engines for scripts is worth being C#, as a table: for each share of the steps in plugins/guests/engines/*.profile what the functions with it add to a game, and how many times as fast scripts are. Without SHARE: 90 95 98 99 100. Some three minutes for each; leave the machine alone meanwhile.
# KB: machine code and metadata, each zipped, for ARM64 with Android's -Os and the stripping level Minimal. Times: IL2CPP for x64 with -O3, calls.sh says how. Games: the mean of nine. Calls: the mean of nine kinds.
set -euo pipefail
bench="$(cd "$(dirname "$0")" && pwd)"; work="$(mktemp -d)"; trap 'rm -r "$work"' EXIT
[ $# -gt 0 ] || set -- 90 95 98 99 100
GAMES=1 "$bench/calls.sh" > "$work/0" 2> "$work/log" || { tail -5 "$work/log" >&2; exit 1; }
for share in "$@"; do
  COMPILED="$share" SIZES=1 "$bench/calls.sh" > "$work/$share.size" 2> "$work/log" && GAMES=1 COMPILED="$share" "$bench/calls.sh" > "$work/$share" 2> "$work/$share.log" || { tail -5 "$work/log" "$work/$share.log" >&2; exit 1; }
done
python3 -I - "$work" "$@" <<'P'
import math, re, sys
work, shares = sys.argv[1], sys.argv[2:]
def read(share):
    r = {}
    for line in open("%s/%s" % (work, share)):
        engine, what, n, unit = line.split()[:4]
        r[engine, unit, what] = float(n)
    return r
base = read(0)
print("| Of the steps | Functions | KB | Games | Calls | Slowest game | Slowest call |\n|---|---:|---:|---:|---:|---:|---:|")
for engine in ("quickjs", "lua"):
    print("| **%s**, interpreted | | | %s | | |" % ({"quickjs": "JavaScript", "lua": "Lua"}[engine], " | ".join("%.3g %s" % (math.exp(sum(map(math.log, x)) / len(x)), unit) for unit in ("ms", "ns") for x in [[v for k, v in base.items() if k[:2] == (engine, unit)]])))
    for i, share in enumerate(shares):
        now = read(share)
        ratio = {unit: [v / now[k] for k, v in base.items() if k[:2] == (engine, unit)] for unit in ("ms", "ns")}
        mean = {unit: math.exp(sum(map(math.log, x)) / len(x)) for unit, x in ratio.items()}
        size = int(re.search(r"^%s as C#: (\d+)" % engine, open("%s/%s.size" % (work, share)).read(), re.M)[1])
        functions = re.findall(r"^(\d+) functions, ", open("%s/%s.log" % (work, share)).read(), re.M)[("quickjs", "lua").index(engine)]
        print("| %s %% | %s | %.0f | %.1f | %.1f | %.1f | %.1f |" % (share, functions, size / 1000, mean["ms"], mean["ns"], min(ratio["ms"]), min(ratio["ns"])))
P
