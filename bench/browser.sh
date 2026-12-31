#!/usr/bin/env bash
# browser.sh speed|size [BROWSER]...: what the browser's own engine (src/PocketWasm/Browser.cs) gives a WebGL game and what it costs, built with Unity's own emscripten and without il2cpp's checks of arrays. BROWSER: chromium without it, or those that web.mjs knows, one after the other. OPT, WEB: common.sh.
#   speed  the 20 programs of programs/Loads.cs: interpreted, as C# (tools/to-csharp), and in the browser. Milliseconds, the best of three rounds in changing order.
#   size   .js, .wasm and metadata, each with Brotli 11 as Unity compresses them, less the same program with empty classes (programs/Empty.cs)
set -euo pipefail
. "$(dirname "$0")/common.sh"; "$bench/web.sh" >&2; jslib="$project/unity/Browser/WasmBrowser.jslib"
export WEB="${WEB:-js}" CHECKS=off OPT="${OPT:--O3}" LINK="--js-library $jslib -DJSLIB=$(sha256sum "$jslib" | cut -c1-12)"
work="$(mktemp -d "$BENCH/build/speed.XXXX")"
build() { # NAME TICKS SOURCES...: the program, with the core in work/NAME
  local name="$1" ticks="$2"; shift 2; { echo "-define:$ticks"; printf '%s\n' "$@"; } > "$work/$name.rsp"; il2cpp "bench-$name" "$work/$name" "@$work/$name.rsp" Experimental 2> "$work/$name.log" | head -1
}
case "${1:-}" in
speed) modules="$("$bench/modules.sh")"; cp "$bench/programs/Ours.cs" "$work/"; python3 "$project/tools/find_code.py" "$work/Ours.cs" "new Module(b)" "Made(b)"
  made() { echo "static partial class Engine { static PocketWasm.Module Made(byte[] b) { var m = new PocketWasm.Module(b); $2 return m; } }" > "$work/$1.cs"; }
  made interpreted ""; made browser 'if (!PocketWasm.Browser.TryUse(m, out string why)) throw new System.Exception(why);'
  made csharp 'if (!PocketWasm.Plain.Attach(m) && !PocketWasm.Quick.Attach(m)) throw new System.Exception("not attached");'
  # As C#, the two modules belong to the assembly of the core.
  dotnet build "$project/tools/to-csharp" -c Release -v q -nologo -clp:NoSummary -o "$work/tool" > "$work/tool.log"; mkdir "$work/made" "$work/csharp"
  for one in "plain Plain" "quickjs-alone Quick"; do read -r file name <<< "$one"; dotnet "$work/tool/to-csharp.dll" "$modules/$file.wasm" "$work/made/$name.cs" -class "$name" > /dev/null; done
  library "$work/interpreted" ""; library "$work/browser" WASM_BROWSER
  # shellcheck disable=SC2046 # one argument per file
  csc "$work/csharp" -target:library "-define:WASM_COMPILED" "-out:$work/csharp/PocketWasm.dll" $(sources "$project/src/PocketWasm") "$work"/made/*.cs
  declare -A apps; names=(interpreted csharp browser)
  for one in "${names[@]}"; do apps[$one]="$(build "$one" NONE "$bench/programs/Loads.cs" "$work/Ours.cs" "$work/$one.cs")"; [ -f "${apps[$one]}/app.wasm" ] || { tail -5 "$work/$one.log"; exit 1; }; done
  shift; [ $# -gt 0 ] || set -- chromium
  for browser in "$@"; do echo "$browser"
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
    best = {n: min(by[n]) for n in names}
    for n in names:
        faster[n].append(best[names[0]] / best[n])
    print("| %s | %s |" % (what, " | ".join("%.3g" % best[n] for n in names)))
print("| **mean, times as fast** | " + " | ".join("%.1f" % math.exp(sum(map(math.log, faster[n])) / len(faster[n])) for n in names) + " |")
P
  done
  ;;
size) none="$(sed -n 's/^none="\(.*\)"$/\1/p' "$bench/size.sh" | sed 's/WASM_NO_VALIDATOR;//')"
  weigh() { node -e 'const z = require("zlib"), f = require("fs"); console.log(process.argv.slice(1).reduce((n, x) => n + z.brotliCompressSync(f.readFileSync(x)).length, 0), f.statSync(process.argv[2]).size)' "$1/app.js" "$1/app.wasm" "$(find "$1/Data" -name global-metadata.dat)"; }
  sed 's|^#if !WASM_NO_WASI|if (!Browser.TryUse(module, out string why)) Console.WriteLine(why);\n&|' "$bench/programs/Size.cs" > "$work/Size.cs"
  mkdir "$work/empty"; csc "$work/empty" -target:library "-out:$work/empty/PocketWasm.dll" "$bench/programs/Empty.cs"; library "$work/core" "$none"; library "$work/both" "$none;WASM_BROWSER"
  read -r base wasm0 <<< "$(weigh "$(build empty "NONE;$none" "$bench/programs/Size.cs")")"
  read -r core wasm <<< "$(weigh "$(build core "NONE;$none" "$bench/programs/Size.cs")")"; echo "$OPT, the core with the validator: $((core - base)) bytes with Brotli, $((wasm - wasm0)) of .wasm"
  read -r both wasm <<< "$(weigh "$(build both "NONE;$none" "$work/Size.cs")")"; echo "$OPT, and the browser's engine: $((both - base)) bytes with Brotli, $((wasm - wasm0)) of .wasm" ;;
*) sed -n '2,/^set/s/^# \?//p' "$0" | sed '$d'; exit 2 ;;
esac
