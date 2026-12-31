#!/usr/bin/env bash
# speed.sh [NAME...]: the programs of the project's bench/programs/Loads.cs with il2cpp, on one core, or with MODULE=lua those of Lua.cs. NAME: interpreted; compiled, all functions as C#; NAME=LIST, only those of a list (to-csharp's -only) for QuickJS or Lua; NAME=FILE:SHARE, with -profile and -share; NAME@FOLDER, with the to-csharp of another checkout.
# Without one: interpreted compiled. OPT: -O3 (without it) or -Os. ARCH=arm64: only the sizes. ONLY: a part of the names of the programs. TIMES: how often each program runs, 1 without it.
# KEEP=1: keeps the C++ and prints its size, and stack.py needs it. TICKS: more defines, such as WASM_NO_PIECES.
# Prints what each adds in bytes too: machine code, the program and its metadata compressed.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; mine="$(dirname "$here")"; . "$mine/../../bench/common.sh"
"$bench/unity.sh"; modules="$("$bench/modules.sh")"; [ "${ARCH:-x64}" = x64 ] || "$bench/arm64.sh"; export OPT="${OPT:--O3}"
[ $# -gt 0 ] || set -- interpreted compiled
work="$(mktemp -d "$BENCH/to-csharp.XXXX")"
cp "$bench/programs/Ours.cs" "$work/"; python3 "$project/tools/find_code.py" "$work/Ours.cs" "new Module(b)" "Made(b)"
names=(); program=("$bench/programs/Loads.cs" "$work/Ours.cs"); module="$modules/quickjs-alone.wasm"; arguments=("$modules/plain.wasm" "$module" "$bench/programs/games.js" ${ONLY:+"$ONLY"})
if [ "${MODULE:-}" = lua ]; then program=("$here/Lua.cs"); module="$modules/lua.wasm"; arguments=("$module"); fi
for one in "$@"; do
  from="$mine"; case "$one" in *@*) from="${one#*@}"; one="${one%%@*}" ;; esac
  name="${one%%=*}"; src="$work/$name/src"; dll="$work/$name/dll"; mkdir -p "$dll"
  dotnet build "$from" -c Release -v q -nologo -clp:NoSummary > /dev/null
  mkdir -p "$src"; cp "$from"/../../src/PocketWasm/*.cs "$src/"
  attach=""
  if [ "$one" != interpreted ]; then
    only=(); list="${one#*=}"; case "$one" in *=*:*) only=(-profile "${list%:*}" -share "${list##*:}") ;; *=*) only=(-only "$list") ;; esac
    dotnet "$from/bin/Release/net10.0/to-csharp.dll" "$modules/plain.wasm" "$src/Plain.cs" -class Plain > /dev/null
    dotnet "$from/bin/Release/net10.0/to-csharp.dll" "$module" "$src/Quick.cs" -class Quick "${only[@]}" >&2
    attach='if (!PocketWasm.Plain.Attach(m) && !PocketWasm.Quick.Attach(m)) throw new System.Exception("not attached");'
  fi
  echo "static partial class Engine { static PocketWasm.Module Made(byte[] b) { var m = new PocketWasm.Module(b); $attach return m; } }" > "$work/$name/Attach.cs"
  # shellcheck disable=SC2046
  csc "$dll" -target:library "-define:WASM_COMPILED${TICKS:+;$TICKS}" "-out:$dll/PocketWasm.dll" $(sources "$src")
  printf '%s\n' "${program[@]}" "$work/$name/Attach.cs" > "$dll/files.rsp"
  start=$SECONDS; app="$(il2cpp "to-csharp${MODULE:+-$MODULE}-$name" "$dll" "@$dll/files.rsp" Minimal)"
  echo "$name: $app, built in $((SECONDS - start)) s, clang alone $(python3 -c 'import sys; l = [x.split("\t") for x in open(sys.argv[1]) if x[0] != "#"]; print(sum(int(x[1]) - int(x[0]) for x in l) // 1000)' "$app/.ninja_log") s of one core; ${KEEP:+C++ $(cat "$app"/cpp/PocketWasm*.cpp | wc -c) bytes; }machine code, metadata, both compressed: $(size_of "$app")" >&2
  ln -sfn "$app" "$work/$name/app"; names+=("$name")
done
[ "${ARCH:-x64}" = x64 ] || exit 0 # sizes only: qemu says nothing about speed
for i in $(seq "${TIMES:-1}"); do for name in "${names[@]}"; do
  (cd "$work/$name/app" && timeout 900 taskset -c "$(($(nproc) - 1))" ./app "${arguments[@]}") > "$work/$name.$i"
done; done
python3 - "$work" "${TIMES:-1}" "${names[@]}" <<'PY'
import math, sys
folder, times, names = sys.argv[1], int(sys.argv[2]), sys.argv[3:]
rows, results = {}, {}
for n in names:
    for i in range(1, times + 1):
        for line in open("%s/%s.%d" % (folder, n, i)):
            what, time, result = line.rstrip("\n").split("\t")
            rows.setdefault(what, {}).setdefault(n, []).append(float(time))
            if results.setdefault(what, result) != result:
                print("DIFFERENT RESULTS: %s: %s gives %s and not %s" % (what, n, result, results[what]))
print("| ms | " + " | ".join(names) + " |\n|---|" + "---:|" * len(names))
faster = {n: [] for n in names}
for what, by in rows.items():
    # Other modules than those that were compiled: the JZ programs of bench/speed.sh.
    if len(by) < len(names):
        continue
    cells = []
    for n in names:
        t = min(by[n]); f = min(by[names[0]]) / t; faster[n].append(f)
        cells.append("%.3g" % t + (" (%.1f times faster)" % f if n != names[0] else ""))
    print("| %s | %s |" % (what, " | ".join(cells)))
print("| **mean** | " + " | ".join("%.1f" % math.exp(sum(map(math.log, faster[n])) / len(faster[n])) for n in names) + " |")
PY
