#!/usr/bin/env bash
# again.sh PASSES NAME=PROGRAM...: runs programs that bench/speed.sh has built, by turns and in several passes, and takes the best time of each order. On a shared machine one pass is not enough. PROGRAM: a folder speed-NAME-... in $BENCH/build. ORDERS: 3 without it.
set -euo pipefail
here="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"; . "$here/../../../bench/common.sh"; modules="$BENCH/modules"; passes="$1"; shift
times="$(mktemp -d "$BENCH/times.XXXX")"; orders="${ORDERS:-3}"
for pass in $(seq "$passes"); do for order in $(seq "$orders"); do for one in $(printf '%s\n' "$@" | shuf); do
  (cd "${one#*=}" && taskset -c "${CPU:-$(($(nproc) - 1))}" "./app-$order" "$modules/plain.wasm" "$modules/quickjs-alone.wasm" "$bench/programs/games.js" ${ONLY:+"$ONLY"}) > "$times/${one%%=*}.$order.$pass"
done; done; done
python3 -I - "$times" "$orders" "$passes" "${@%%=*}" <<'P'
import math, sys
folder, orders, passes, names = sys.argv[1], int(sys.argv[2]), int(sys.argv[3]), sys.argv[4:]
t = {}
for n in names:
    for o in range(1, orders + 1):
        for p in range(1, passes + 1):
            for line in open("%s/%s.%d.%d" % (folder, n, o, p)):
                what, ms, _ = line.rstrip("\n").split("\t")
                t.setdefault(what, {}).setdefault((n, o), []).append(float(ms))
mean = lambda x: math.exp(sum(map(math.log, x)) / len(x))  # noqa: E731
print("| ms | " + " | ".join(names) + " |\n|---|" + "---:|" * len(names))
ratios = {n: [] for n in names}
for what, by in t.items():
    v = {n: mean([min(by[n, o]) for o in range(1, orders + 1)]) for n in names}
    for n in names:
        ratios[n].append(v[n] / v[names[0]])
    print("| %s | %s |" % (what, " | ".join("%.3g" % v[n] + (" (%.2f)" % (v[n] / v[names[0]]) if n != names[0] else "") for n in names)))
print("| **mean of the ratios** | " + " | ".join("**%.2f**" % mean(ratios[n]) for n in names) + " |")
P
