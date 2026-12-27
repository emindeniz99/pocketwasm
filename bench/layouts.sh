#!/usr/bin/env bash
# layouts.sh NAME=FOLDER...: the programs of speed.sh for several checkouts of the core, each built with several alignments of the blocks inside of the main loop, and all of them in turn.
# The place of the blocks changes the time of the same source by up to a tenth, and speed.sh keeps that place, so it cannot tell a gain of 10% from luck.
# LAYOUTS: clang's -align-all-nofallthru-blocks, 0 is none. REPS: rounds. ONLY: a part of the names of the programs. OPT, TICKS.
# In brackets: the geometric mean over the layouts against the first column. Leave the machine alone while it measures.
set -euo pipefail
[ $# -gt 0 ] || { sed -n '2,/^set/s/^# \?//p' "$0" | sed '$d'; exit 2; }
. "$(dirname "$0")/common.sh"; "$bench/unity.sh"; export OPT="${OPT:--O3}" KEEP=1
modules="$(JZ=1 "$bench/modules.sh")"; layouts="${LAYOUTS:-0 4 5 6}"; times="$(mktemp -d "$BENCH/times.XXXX")"
names=(); declare -A apps
for one in "$@"; do
	n="${one%%=*}"; names+=("$n")
	dll="$(mktemp -d "$BENCH/build/dll.XXXX")"; (project="$(cd "${one#*=}" && pwd)"; library "$dll" "${TICKS:-}")
	printf '%s\n' "$bench/programs/Loads.cs" "$bench/programs/Ours.cs" > "$dll/files.rsp"
	app="$(il2cpp "speed-$n" "$dll" "@$dll/files.rsp" Minimal)"; apps[$n]="$app"
	# Compiles the file with the main loop once for each layout, and links each with the rest as it is.
	python3 - "$app" $layouts <<'P'
import re
import subprocess
import sys
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path
app, layouts = Path(sys.argv[1]), sys.argv[2:]
ninja = (app / "build.ninja").read_text()
main = re.compile(r"^IL2CPP_EXTERN_C IL2CPP_METHOD_ATTR void Store_Run_m[0-9A-F]+ \([^;]*\)\s*\n\{", re.M)
[source] = [f.name for f in (app / "cpp").glob("*.cpp") if main.search(f.read_text(errors="replace"))]
made, code, flags = re.search(r"build (\S*%s\.o): cxx (\S+)\n  flags = (.*)" % re.escape(source), ninja).groups()
link = re.search(r"rule link\n  command = (.*)", ninja)[1]
parts = re.search(r"build \S+/app: link (.*)", ninja)[1]


def build(layout):
    out, o = "%s/app-l%s" % (app, layout), "%s/obj/run-%s.o" % (app, layout)
    if Path(out).exists():
        return
    align = "" if layout == "0" else "-mllvm -align-all-nofallthru-blocks=" + layout
    subprocess.run("clang++ -std=c++17 -fno-rtti -c %s %s %s -o %s" % (flags, align, code, o), shell=True, check=True)
    Path(out + ".rsp").write_text(parts.replace(made, o))
    subprocess.run(link.replace("@$out.rsp", "@" + out + ".rsp").replace("$out", out), shell=True, check=True)


with ThreadPoolExecutor(4) as pool:
    list(pool.map(build, layouts))
P
done
for ((i = 0; i < ${REPS:-3}; i++)); do for l in $layouts; do for n in $(shuf -e "${names[@]}"); do
	(cd "${apps[$n]}"; timeout 300 taskset -c "$(($(nproc) - 1))" "./app-l$l" "$modules/plain.wasm" "$modules/quickjs-alone.wasm" "$bench/programs/games.js" ${ONLY:+"$ONLY"} 2> /dev/null) >> "$times/$n.$l"
done; done; done
python3 - "$times" "$layouts" "${names[@]}" <<'P'
import math
import sys
folder, layouts, names = sys.argv[1], sys.argv[2].split(), sys.argv[3:]
best, results = {}, {}


def mean(numbers):
    numbers = list(numbers)
    return math.exp(sum(map(math.log, numbers)) / len(numbers))


for n in names:
    for l in layouts:
        for line in open("%s/%s.%s" % (folder, n, l)):
            what, time, result = line.rstrip("\n").split("\t")
            of = best.setdefault(what, {}).setdefault(n, {})
            of[l] = min(of.get(l, 1e9), float(time))
            if results.setdefault(what, result) != result:
                print("DIFFERENT", what, n, result, results[what])
first = {what: mean(best[what][names[0]].values()) for what in best}
print("| ms | " + " | ".join(names) + " |\n|---|" + "---:|" * len(names))
for what in best:
    print("| %s | " % what + " | ".join("%.3g (%.2f)" % (mean(best[what][n].values()), mean(best[what][n].values()) / first[what]) for n in names) + " |")
print("| mean | " + " | ".join("%.3f" % mean(mean(best[what][n].values()) / first[what] for what in best) for n in names) + " |")
for l in layouts:
    print("| layout %s | " % l + " | ".join("%.3f" % mean(best[what][n][l] / first[what] for what in best) for n in names) + " |")
P
