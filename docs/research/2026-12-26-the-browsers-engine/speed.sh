#!/usr/bin/env bash
# speed.sh [BROWSER]: the 20 programs of bench/programs/Loads.cs in a browser: interpreted, as C# (tools/to-csharp), and by the browser's own engine, with and without the counter for steps. BROWSER: chromium, jsc or webkitgtk. Best of three rounds in changing order.
set -euo pipefail
here="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"; browser="${1:-chromium}"; . "$here/../../../bench/common.sh"; "$bench/web.sh" >&2; modules="$("$bench/modules.sh")"
work="$(mktemp -d "$BENCH/build/speed.XXXX")"; cp "$bench/programs/Ours.cs" "$work/"; python3 "$project/tools/find_code.py" "$work/Ours.cs" "new Module(b)" "Made(b)"
made() { echo "static partial class Engine { static WasmCore.Module Made(byte[] b) { var m = new WasmCore.Module(b); $1 return m; } }" > "$work/$2.cs"; }
made "" interpreted; made 'if (!WasmCore.Browser.Use(m, out string why)) throw new System.Exception(why);' browser
made 'WasmCore.Browser.Counts = false; if (!WasmCore.Browser.Use(m, out string why)) throw new System.Exception(why);' uncounted
# As C#: the same two modules through tools/to-csharp.
dotnet build "$project/tools/to-csharp" -c Release -v q -nologo -clp:NoSummary -o "$work/tool" > "$work/tool.log"; mkdir "$work/made"
dotnet "$work/tool/to-csharp.dll" "$modules/plain.wasm" "$work/made/Plain.cs" -class Plain > /dev/null; dotnet "$work/tool/to-csharp.dll" "$modules/quickjs-alone.wasm" "$work/made/Quick.cs" -class Quick > /dev/null
made 'if (!WasmCore.Plain.Attach(m) && !WasmCore.Quick.Attach(m)) throw new System.Exception("not attached");' csharp
declare -A apps; names=(interpreted csharp browser uncounted)
for one in "${names[@]}"; do export MORE=""; [ "$one" != csharp ] || MORE="$work/made"; apps[$one]="$("$here/build.sh" "$bench/programs/Loads.cs" "$work/Ours.cs" "$work/$one.cs" 2> "$work/$one.log" | tail -1)"; [ -n "${apps[$one]}" ] || { tail -5 "$work/$one.log"; exit 1; }; done
for round in 1 2 3; do for one in $(shuf -e "${names[@]}"); do
  node "$bench/web.mjs" "${apps[$one]}" --browser "$browser" --files "$modules" --files "$bench/programs" -- "$modules/plain.wasm" "$modules/quickjs-alone.wasm" "$bench/programs/games.js" > "$work/$one.$round"
done; done
python3 - "$work" "${names[@]}" <<'P'
import math, sys
folder, names = sys.argv[1], sys.argv[2:]
rows, results = {}, {}
for n in names:
    for i in (1, 2, 3):
        for line in open("%s/%s.%d" % (folder, n, i)):
            p = line.rstrip("\n").split("\t")
            if len(p) != 3:
                print(n, i, line.strip()[:200]); continue
            rows.setdefault(p[0], {}).setdefault(n, []).append(float(p[1]))
            if results.setdefault(p[0], p[2]) != p[2]:
                print("DIFFERENT RESULTS: %s: %s and %s" % (p[0], p[2], results[p[0]]))
print("| ms | " + " | ".join(names) + " |\n|---|" + "---:|" * len(names))
faster = {n: [] for n in names}
for what, by in rows.items():
    cells = []
    for n in names:
        t = min(by.get(n, [float("nan")])); f = min(by[names[0]]) / t if t else float("nan")
        if f == f:
            faster[n].append(f)
        cells.append("%.3g" % t + (" (%.0f times)" % f if n != names[0] else ""))
    print("| %s | %s |" % (what, " | ".join(cells)))
print("| **mean** | " + " | ".join("%.1f" % math.exp(sum(map(math.log, faster[n])) / len(faster[n])) for n in names) + " |")
P
for one in "${names[@]}"; do echo "$one: $(stat -c %s "${apps[$one]}/app.wasm") bytes of .wasm"; done
