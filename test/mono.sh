#!/usr/bin/env bash
# mono.sh: the tests on Mono, which Unity's editor uses in a version of its own. Needs mono-runtime and libmono-cil-dev of Ubuntu, and what test/check.sh needs: run that first, it downloads the tests.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; cache="${TESTS:-$HOME/.cache/csharp-wasm-core-tests}"; out="$(mktemp -d "$cache/mono.XXXX")"; library=/usr/lib/mono/4.5
sdk="$(dirname "$(realpath "$(command -v dotnet)")")"; csc="$(find "$sdk"/sdk -path '*/Roslyn/bincore/csc.dll' | sort -V | tail -1)"
objects=""  # the ticks for objects, when they are in
program() { # FOLDER
  local more=(); [ "$1" != Use ] || more=("$here/Safety/Build.cs")
  mkdir -p "$out/$1"
  dotnet "$csc" -nologo -noconfig -nostdlib -optimize+ -langversion:9.0 -warn:0 "-define:WASM_SIMD;WASM_EXCEPTIONS;WASM_TAIL_CALLS;WASM_WASI;WASM_LOADER$objects" -r:$library/mscorlib.dll -r:$library/System.dll -r:$library/System.Core.dll \
    "-out:$out/$1/app.exe" "$here"/../src/WasmCore/*.cs "$here/$1"/*.cs "${more[@]}" >&2 || return 1
  echo "$out/$1/app.exe"
}
code=0
app="$(program Spec)"; for v in 2.0 3.0 own; do mono "$app" "$cache/tests-$v" -known "$here/Spec/known.txt" | grep -v '^left out' || code=1; done
app="$(program Safety)"; for part in callbacks edges attacks; do mono "$app" $part > "$out/$part.txt" || { code=1; grep WRONG "$out/$part.txt"; }; echo "$part: $(tail -1 "$out/$part.txt")"; done
app="$(program Use)"; mono "$app" "$(FILL=1 "$here/Use/run.sh")" || code=1
app="$(program Random)"
for i in 0 1 2; do parts=("simd tail exceptions" "" "simd operations")
  node --experimental-wasm-exnref "$here/Random/make.js" $((8000 + i)) $((i < 2 ? 2000 : 30)) "${parts[$i]}" > "$out/$i.txt"; mono "$app" "$out/$i.txt" || code=1
done
objects=";WASM_RELAXED_SIMD;WASM_FUNCTION_REFERENCES;WASM_GC"
app="$(program Spec)"; for v in 3.0 own; do mono "$app" "$cache/tests-$v" -known "$here/Spec/known.txt" | grep -v '^left out' || code=1; done
app="$(program Safety)"; for part in callbacks edges attacks; do mono "$app" $part > "$out/$part.txt" || { code=1; grep WRONG "$out/$part.txt"; }; echo "$part, objects: $(tail -1 "$out/$part.txt")"; done
app="$(program Random)"; node --experimental-wasm-exnref "$here/Random/objects.js" 8000 1000 "simd exceptions" > "$out/objects.txt"; mono "$app" "$out/objects.txt" || code=1
exit $code
