#!/usr/bin/env bash
# pairs.sh [NUMBER...]: builds of the core that have each two parts together, each one without the other, and neither, and in each of them the official tests, random modules against V8, both also in slices, and what test/Safety, test/Use, test/Stacks and the scripts of test/Guests ask, as far as the build has it. A module whose part is not there has to end with the name of the part.
# The parts and what needs what are those of unity/Editor/WasmSettings.cs. The builds are the same each time. NUMBER: only these. LIST=1: only says what they have. JOBS: so many at a time, without it one for each core. Some six minutes with 4 cores.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; project="$here/.."; cache="${TESTS:-$HOME/.cache/csharp-wasm-core-tests}"; mkdir -p "$cache"; out="$(mktemp -d "$cache/pairs.XXXX")"
python3 - "$(python3 "$project/unity/parts.py" all)" "$(python3 "$project/unity/parts.py" rules)" > "$out/all" <<'P'
import itertools, random, sys
# What only Unity compiles is in unity/check.sh.
names = [x for x in sys.argv[1].split() if x not in ("WASM_NO_BEHAVIOUR", "WASM_NO_URL", "WASM_NO_HTTP", "WASM_NO_SECOND_SWITCH")] + ["WASM_SECOND_SWITCH", "WASM_PROPOSALS", "WASM_PROFILE", "WASM_SWITCHING"]
# The first one is in only where the second one is.
needs = [x for x in map(tuple, map(str.split, sys.argv[2].splitlines())) if set(x) <= set(names)] + [("WASM_SWITCHING", x) for x in ("WASM_NO_GC", "WASM_NO_EXCEPTIONS", "WASM_NO_STACKS")]

def whole(some):
    """The rest that these force, or None when they cannot be together. True: the part is in."""
    some, more = dict(some), True
    while more:
        more = False
        for a, b in needs:
            for x, y, now in ((a, b, True), (b, a, False)):
                if some.get(x) is now and some.get(y) is not now:
                    if y in some:
                        return None
                    some[y], more = now, True
    return some

ways = [((a, x), (b, y)) for a, b in itertools.combinations(names, 2) for x in (True, False) for y in (True, False)]
left = {w for w in ways if whole(w)}
chance = random.Random(1)
while left:
    best = None
    for _ in range(60):
        one = {}
        for w in chance.sample(sorted(left), min(len(left), 40)):
            one = whole({**one, **dict(w)}) if all(one.get(n, v) is v for n, v in w) and whole({**one, **dict(w)}) else one
        for n in chance.sample(names, len(names)):
            if n not in one:
                counts = {v: sum(((a, x) == (n, v) and one.get(b) is y) or ((b, y) == (n, v) and one.get(a) is x) for (a, x), (b, y) in left) if whole({**one, n: v}) else -1 for v in (True, False)}
                one = whole({**one, n: counts[True] >= counts[False]})
        new = {w for w in left if all(one[n] is v for n, v in w)}
        if best is None or len(new) > len(best[0]):
            best = new, one
    left -= best[0]
    # An extra is a define when it is in, and the others when they are out.
    print(" ".join(n for n in names if best[1][n] is not n.startswith("WASM_NO_")))
P
[ -z "${LIST:-}" ] || { nl -ba "$out/all"; exit; }

export NODE_NO_WARNINGS=1 DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
sdk="$(dirname "$(realpath "$(command -v dotnet)")")"; csc="$(find "$sdk"/sdk -path '*/Roslyn/bincore/csc.dll' | sort -V | tail -1)"
for one in "$(find "$sdk/packs/Microsoft.NETCore.App.Ref" -type d -name net10.0 | sort -V | tail -1)"/*.dll; do echo "-r:$one"; done > "$out/references"
for one in 3.0 own threads; do python3 "$here/Spec/prepare.py" $one; done
dotnet build "$project/src/WasmCore.Guests/Generator" -c Release -v q -nologo -clp:NoSummary -o "$out/generator" > "$out/build.txt" || { cat "$out/build.txt"; exit 1; }
use="$(FILL=1 "$here/Use/run.sh")"
command -v wasm-tools > /dev/null || export PATH="$PATH:$HOME/.cache/tools/cargo/bin"
mkdir "$out/guests"; cp "$project"/plugins/guests/engines/*.wasm "$here"/Guests/script.* "$out/guests/"; sed -n '/^```lua/,/^```/{/^```/!p}' "$project/docs/lua.md" > "$out/guests/older.lua"; for one in partner changes; do wasm-tools parse "$here/Guests/$one.wat" -o "$out/guests/$one.wasm"; done

one() { # NUMBER TICK...
  local n="$1" at="$out/$1" ticks files code=0 name parts="" objects=""; shift; mkdir "$at"; ticks=" $* "; has() { [[ "$ticks" != *" WASM_NO_$1 "* ]]; }; is() { [[ "$ticks" == *" WASM_$1 "* ]]; }
  build() { dotnet "$csc" -shared -nologo -noconfig -optimize+ -langversion:9.0 -warn:0 "-define:$(IFS=';'; echo "$*");$defines" "@$out/references" "-out:$at/$name" "${files[@]}" > "$at/$name.txt" || { echo "WRONG build $n, $name does not compile: $(grep -m 3 error "$at/$name.txt")"; return 1; }; }
  echo '[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("use")]' > "$at/Friends.cs"
  name=WasmCore.dll defines="NET"; files=(-target:library "$at/Friends.cs" "$project"/src/WasmCore/*.cs); ! is GUESTS || files+=("$project"/src/WasmCore.Guests/*.cs); ! is COMPONENTS || files+=("$project"/src/WasmCore.Components/*.cs)
  build "$@" || return 1
  program() { name="$1.dll"; defines="$2"; files=("-r:$at/WasmCore.dll" "${@:3}"); build "${all[@]}" || return 1; echo '{"runtimeOptions": {"tfm": "net10.0", "framework": {"name": "Microsoft.NETCore.App", "version": "10.0.0"}, "configProperties": {"System.Globalization.Invariant": true, "System.Runtime.TieredPGO": false}}}' > "$at/$1.runtimeconfig.json"; }
  # Outside of a page there is no browser, and the tests would look for one.
  local all=(); for name in "$@"; do [ "$name" = WASM_BROWSER ] || all+=("$name"); done
  # The tests of the loader want signed files, so a build without signatures lends that file to them.
  local lent=(); is SIGNATURES || ! has LOADER || lent=("$project/src/WasmCore/Signature.cs")
  run() { local what="$1"; shift; "$@" > "$at/$what.txt" 2>&1 || { echo "WRONG build $n, $what: $(grep -m 3 -E 'WRONG|differ|ended in|Unhandled|:[0-9]+: ' "$at/$what.txt" | cut -c1-300)"; code=1; }; }
  program spec NET "$here/Spec/Program.cs" "$here/Slices.cs" "$here/Safety/Build.cs" && program random NET "$here/Random/Program.cs" "$here/Slices.cs" && program safety NET "$here"/Safety/*.cs && program use "NET;WASM_SIGNATURES" "$here/Use/Program.cs" "$here/Safety/Build.cs" ${lent[@]+"${lent[@]}"} || return 1
  # These read what a module with two memories wrote, which is left out without that part.
  { cat "$here/Spec/known.txt"; has MEMORIES || for name in linking0:42 load1:{25..29}; do echo "3.0 multi-memory_$name the module before it is not here"; done; } > "$at/known.txt"
  run spec dotnet "$at/spec.dll" "$cache/tests-3.0" -known "$at/known.txt"; run spec-own dotnet "$at/spec.dll" "$cache/tests-own" -known "$at/known.txt"
  ! is ATOMICS || ! has PAUSE || run spec-threads dotnet "$at/spec.dll" "$cache/tests-threads" -known "$at/known.txt"
  ! has SIMD || parts+=" simd"; ! has EXCEPTIONS || parts+=" exceptions"; objects="$parts"; ! has TAIL_CALLS || parts+=" tail"; ! has MEMORIES || parts+=" memories"; ! is ATOMICS || parts+=" atomics"
  run make node --experimental-wasm-exnref "$here/Random/make.js" "$n" 400 "$parts"; mv "$at/make.txt" "$at/numbers"; run random dotnet "$at/random.dll" "$at/numbers"
  ! has GC || { run make node --experimental-wasm-exnref "$here/Random/objects.js" "$n" 400 "$objects"; mv "$at/make.txt" "$at/objects"; run objects dotnet "$at/random.dll" "$at/objects"; }
  ! has PAUSE || for name in numbers objects; do [ ! -f "$at/$name" ] || run "$name-slices" env SLICES=1 dotnet "$at/random.dll" "$at/$name"; done
  # Many of these are modules that only the validator refuses.
  ! has VALIDATOR || for name in callbacks edges; do run "safety-$name" dotnet "$at/safety.dll" $name; done
  run use dotnet "$at/use.dll" "$use" short
  if has STACKS && has PAUSE; then program stacks NET "$here/Stacks/Program.cs" "$here/Stacks/Official.cs" && run stacks dotnet "$at/stacks.dll" "$(TICKS="$(IFS=';'; echo "${all[*]}")" FILL=1 "$here/Stacks/run.sh")" 10000 || code=1; fi
  if is GUESTS && has GUEST_SCRIPTS; then program guests NET "-analyzer:$out/generator/WasmCore.Guests.Generator.dll" "$here"/Guests/*.cs && for name in $(! has GUEST_PLUGINS || echo changes) JavaScript Lua; do run "guests-$name" dotnet "$at/guests.dll" "$out/guests" $name; done || code=1; fi
  return $code
}
export -f one; export out csc here project cache use
nl -ba "$out/all" | { if [ $# -gt 0 ]; then grep -E "^ *($(IFS='|'; echo "$*"))	"; else cat; fi; } > "$out/some"
code=0; xargs -P "${JOBS:-$(getconf _NPROCESSORS_ONLN)}" -L 1 bash -c 'one "$@"' _ < "$out/some" || code=1
echo "$(wc -l < "$out/some") builds, each two parts together, one without the other, and neither: $([ $code = 0 ] && echo right || echo "wrong, $out/NUMBER has what each said")"; exit $code
