#!/usr/bin/env bash
# calls.sh [NAME]: what a call between a script and C# costs, as IL2CPP code for x64 with -O3 and High. Without NAME: nanoseconds and steps of each kind of call in QuickJS and Lua, the best of 3 processes with 20 rounds of 2,000 calls. Two minutes; leave the machine alone meanwhile. With one, such as number: where the machine instructions of that call go, by callgrind of valgrind.
# COMPILED=99: the functions of both engines in which 99 percent of the steps ran run as C# of tools/to-csharp, by plugins/guests/engines/*.profile. SIZES=1 with it: only what that C# adds to a game, zipped, for ARM64 with -Os and Minimal.
# GAMES=1: also milliseconds of nine small games in each engine, best of 9.
# ENGINES: a folder with another quickjs.wasm and lua.wasm, and with their profiles. Nothing that it builds may be published.
set -euo pipefail
. "$(dirname "$0")/common.sh"; "$bench/unity.sh" >&2; engines="$(realpath "${ENGINES:-$project/plugins/guests/engines}")"; out="$(mktemp -d "$BENCH/build/calls.XXXX")"; ticks="WASM_GUESTS;WASM_NO_GUEST_PLUGINS"; core="$project/src/WasmCore"
if [ -n "${COMPILED:-}" ]; then
  mkdir "$out/src" "$out/fast"; cp "$core"/*.cs "$out/src/"; dotnet build "$project/tools/to-csharp" -c Release -v q -nologo -clp:NoSummary >&2
  for engine in quickjs lua; do dotnet "$project/tools/to-csharp/bin/Release/net10.0/to-csharp.dll" "$engines/$engine.wasm" "$out/fast/$engine.cs" -class "Fast$engine" -profile "$engines/$engine.profile" -share "$COMPILED" >&2; cp "$out/fast/$engine.cs" "$out/src/Fast$engine.cs"; done
  ticks+=";WASM_COMPILED"; core="$out/src"
fi
build() { # NAME LEVEL: prints the folder of the program
  local dll; dll="$(mktemp -d "$BENCH/build/dll.XXXX")"
  # shellcheck disable=SC2046 # one argument per file
  csc "$dll" -target:library "-define:$ticks" "-out:$dll/WasmCore.dll" $(sources "$core") $(sources "$project/src/WasmCore.Guests" | grep -v /Generator/) >&2
  { echo "-define:$ticks"; generator; echo "$bench/programs/Calls.cs"; } > "$dll/main.rsp"; il2cpp "$1" "$dll" "@$dll/main.rsp" "$2"
}
if [ -n "${SIZES:-}" ]; then
  export ARCH=arm64 OPT=-Os; "$bench/arm64.sh" >&2
  only() { # ENGINE or none: the zipped bytes of a game with this engine alone as C#
    for engine in quickjs lua; do if [ $engine = "$1" ]; then cp "$out/fast/$engine.cs" "$out/src/Fast$engine.cs"; else echo "public static class Fast$engine { public static bool Attach(WasmCore.Module m) { return false; } }" > "$out/src/Fast$engine.cs"; fi; done
    size_of "$(build "calls-$1" Minimal)" | awk '{ print $3 + $4 }'
  }
  empty="$(only none)"; for engine in quickjs lua; do echo "$engine as C#: $(($(only $engine) - empty)) bytes zipped"; done; exit
fi
app="$(build calls Experimental)"; cd "$app"
for engine in quickjs lua; do
  if [ -z "${1:-}" ]; then
    for _ in 1 2 3; do taskset -c "${CPU:-$(($(nproc) - 1))}" ./app "$engines/$engine.wasm" 2000 20; done | awk -v e=$engine '{ if (!($1 in ns)) o[++n] = $1; if (!($1 in ns) || $2 < ns[$1]) ns[$1] = $2; s[$1] = $4 } END { for (i = 2; i <= n; i++) printf "%-8s %-8s %6d ns %6d steps\n", e, o[i], ns[o[i]], s[o[i]] }'
    [ -z "${GAMES:-}" ] || { games="$project/docs/research/scripts/engines"; case $engine in lua) cat "$games/games.lua" ;; *) echo -n "const GAMES = "; cat "$bench/programs/games.js" "$games/driver.js" ;; esac > "$out/games"
      for _ in 1 2 3; do taskset -c "${CPU:-$(($(nproc) - 1))}" ./app "$engines/$engine.wasm" games "$out/games"; done | awk -v e=$engine '{ if (!($1 in ms)) o[++n] = $1; if (!($1 in ms) || $2 < ms[$1]) ms[$1] = $2 } END { for (i = 1; i <= n; i++) printf "%-8s %-10s %8.3f ms\n", e, o[i], ms[o[i]] }'; }
  else
    for n in 100 1100; do for one in empty "$1"; do valgrind --tool=callgrind --callgrind-out-file="$out/$engine.$one.$n" ./app "$engines/$engine.wasm" "$n" 1 "$one" > /dev/null 2>&1 & done; done; wait
    for one in "$out/$engine".*; do callgrind_annotate --threshold=100 "$one" > "$one.txt"; done
    python3 -I - "$out/$engine" "$1" <<'P'
import re, sys
def read(f):
    r = {}
    for line in open(f + ".txt"):
        m = re.match(r"\s*([\d,]+) \([ \d.]+%\)\s+\S*?:(\S.*?)(?: \[.*)?$", line)
        if m:
            name = re.sub(r"_m[0-9A-F]{40}.*", "", m[2]); r[name] = r.get(name, 0) + int(m[1].replace(",", ""))
    return r
f, name = sys.argv[1:]; a, b, c, d = (read("%s.%s.%s" % (f, w, n)) for w, n in ((name, 1100), (name, 100), ("empty", 1100), ("empty", 100)))
r = {k: (a.get(k, 0) - b.get(k, 0) - c.get(k, 0) + d.get(k, 0)) / 1000 for k in a}
print(f.split("/")[-1], name, "%.0f machine instructions for a call" % sum(r.values()))
for k, v in sorted(r.items(), key=lambda x: -x[1])[:32]:
    if v >= 5: print("%7.0f  %s" % (v, k))
P
  fi
done
