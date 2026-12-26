#!/usr/bin/env bash
# speed.sh [NAME...]: the programs of programs/Loads.cs as Unity's IL2CPP builds them, on one core. NAME: ours, waas (WaaS 0.5.0), wacs (WACS 0.18.1, register mode), wasm3 (in C, no C# at all), javascript=FOLDER (our JavaScript engine in C#, which is not public yet; with ONLY="JS "), NAME=FOLDER, this core from another checkout,
#   or NAME:TICKS, this core with other parts. Without one: ours waas wacs. ONLY: a part of the names of the programs. ORDERS: in how many orders the linker puts the functions, 3 without it; the place of a function
#   changes its time by some percent, so a cell is the geometric mean of the best time of each order. OPT: -O3 or -Os. In brackets: how many times as long as the first column.
# The other engines are downloaded by hash and never go into the repository. Nothing in $BENCH may be published. Leave the machine alone while it measures.
set -euo pipefail
. "$(dirname "$0")/common.sh"
"$bench/unity.sh"; modules="$(JZ=1 "$bench/modules.sh")"
[ $# -gt 0 ] || set -- ours waas wacs
export OPT="${OPT:--O3}"; orders=${ORDERS:-3}; mkdir -p "$BENCH/dll"
unsafe="$(package system.runtime.compilerservices.unsafe 6.0.0 6c41b53e70e9eee298cff3a02ce5acdd15b04125589be0273f0566026720a762)/lib/netstandard2.0/System.Runtime.CompilerServices.Unsafe.dll"
times="$(mktemp -d "$BENCH/times.XXXX")"; names=(); apps=()
for one in "$@"; do
  name="${one%%[=:]*}"; adaptor="$bench/programs/Ours.cs"; dll="$(mktemp -d "$BENCH/build/dll.XXXX")"
  case "$one" in
    wasm3)
      from="$BENCH/wasm3-28ecb9af"; app="$BENCH/build/speed-wasm3"
      [ -d "$from/source" ] || { git init -q "$from"; git -C "$from" fetch -q --depth 1 https://github.com/wasm3/wasm3.git 28ecb9af6d2040e474a70f7cb7f43666740141fb; git -C "$from" checkout -q FETCH_HEAD; }
      mkdir -p "$app"; clang -c -O3 -Wall -Werror "-I$from/source" "$bench/programs/wasm3.c" -o "$app/main.o"; clang -O3 -DNDEBUG -DM3_VERBOSE_ERROR_MESSAGES=0 -w "-I$from/source" "$from"/source/*.c "$app/main.o" -lm -o "$app/app-1"
      for order in $(seq 2 "$orders"); do cp "$app/app-1" "$app/app-$order"; done
      names+=("$name"); apps+=("$app"); continue ;;
    waas) adaptor="$bench/programs/Waas.cs"; cp "$(package waas.core 0.5.0 b9272ab9a8ce1aa1f90cc6a7ac03bfe821167b8628570e30462cd7398b66c7ae)/lib/netstandard2.1/WaaS.Core.dll" "$unsafe" "$dll/" ;;
    wacs) adaptor="$bench/programs/Wacs.cs"; cp "$(package wacs 0.18.1 103d53527e2484a6907caa6780c4af3a3b47985bce76ad8458b0ea864bea2de5)/lib/netstandard2.1/Wacs.Core.dll" "$unsafe" "$dll/" ;;
    javascript=*) # only the scripts can run on it: ONLY="JS "
      adaptor="$bench/programs/JavaScript.cs"; csc "$dll" -target:library "-out:$dll/JsEngine.dll" $(sources "$(realpath "${one#*=}")") ;;
    *=*) adaptor="$(realpath "${one#*=}")/bench/programs/Ours.cs"; (project="$(cd "${one#*=}" && pwd)"; library "$dll" "") ;;
    *:*) library "$dll" "${one#*:}" ;;
    *) library "$dll" "" ;;
  esac
  printf '%s\n' "$bench/programs/Loads.cs" "$adaptor" > "$dll/files.rsp"
  app="$(KEEP=1 il2cpp "speed-$name" "$dll" "@$dll/files.rsp" Minimal)"
  for order in $(seq "$orders"); do
    [ -f "$app/app-$order" ] || { KEEP=1 ORDER=$order python3 "$bench/build.py" "$UNITY/il2cpp" "$app/cpp" "$app" "$BENCH/build/libil2cpp-x64$OPT" x64 > "$app/log" 2>&1; cp "$app/app" "$app/app-$order"; }
  done
  names+=("$name"); apps+=("$app")
done
for order in $(seq "$orders"); do for i in $(shuf -i 0-$((${#names[@]} - 1))); do
  (cd "${apps[$i]}" && timeout 900 taskset -c "${CPU:-$(($(nproc) - 1))}" "./app-$order" "$modules/plain.wasm" "$modules/quickjs-alone.wasm" "$bench/programs/games.js" ${ONLY:+"$ONLY"}) > "$times/${names[$i]}.$order"
done; done
python3 - "$times" "$orders" "${names[@]}" <<'PY'
import math, sys
folder, orders, names = sys.argv[1], int(sys.argv[2]), sys.argv[3:]
rows, results = {}, {}
for n in names:
    for o in range(1, orders + 1):
        for line in open("%s/%s.%d" % (folder, n, o)):
            what, time, result = line.rstrip("\n").split("\t")
            rows.setdefault(what, {}).setdefault(n, []).append(float(time))
            if results.setdefault(what, result) != result:
                print("DIFFERENT RESULTS: %s: %s gives %s and not %s" % (what, n, result, results[what]))
mean = lambda x: math.exp(sum(map(math.log, x)) / len(x))  # noqa: E731
print("| ms | " + " | ".join(names) + " |\n|---|" + "---:|" * len(names))
all_ratios = {n: [] for n in names}
for what, by in rows.items():
    cells = []
    for n in names:
        t = mean(by[n]) if n in by else None
        if t is None:
            cells.append("")
            continue
        all_ratios[n].append(t / mean(by[names[0]]))
        cells.append("%.*f" % (2 if t < 10 else 1 if t < 100 else 0, t) + (" (%.2f)" % all_ratios[n][-1] if n != names[0] else ""))
    print("| %s | %s |" % (what, " | ".join(cells)))
print("| **mean of the ratios** | " + " | ".join("**%.2f**" % mean(all_ratios[n]) for n in names) + " |")
PY
