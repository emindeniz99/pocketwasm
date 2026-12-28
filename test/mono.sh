#!/usr/bin/env bash
# mono.sh: the tests on Mono, which Unity's editor uses in a version of its own. The guests have the ticks for fast scripts, which have to do nothing there. Needs mono-runtime and libmono-cil-dev of Ubuntu, and what test/check.sh needs: run that first, it downloads the tests. TICKS: the parts of the core.
set -euo pipefail
command -v wasm-tools > /dev/null || export PATH="$PATH:$HOME/.cache/tools/cargo/bin"
here="$(cd "$(dirname "$0")" && pwd)"; cache="${TESTS:-$HOME/.cache/csharp-wasm-core-tests}"; out="$(mktemp -d "$cache/mono.XXXX")"; ticks="${TICKS:-WASM_SIGNATURES}"; library=/usr/lib/mono/4.5
sdk="$(dirname "$(realpath "$(command -v dotnet)")")"; csc="$(find "$sdk"/sdk -path '*/Roslyn/bincore/csc.dll' | sort -V | tail -1)"
program() { # FOLDER
  local parts=("$here"/../src/WasmCore/*.cs) ticks="$ticks"; [[ "$1" != Component* && "$1" != Wasi?* ]] || { parts+=("$here"/../src/WasmCore.Components/*.cs); ticks+=";WASM_COMPONENTS"; }
  local flags=(); [[ "$1" != Guests ]] || { parts+=("$here"/../src/WasmCore.Guests/*.cs); ticks+=";WASM_GUESTS;WASM_COMPILED;WASM_FAST_JAVASCRIPT;WASM_FAST_LUA"; flags=("$(. "$here/../bench/common.sh"; generator)"); }
  local more=(); case $1 in ComponentPrograms) more=("$here/Wasi/Raw.cs") ;; Use) more=("$here/Safety/Build.cs") ;; Lower) more=(-define:TRANSLATED "$here/Safety/Atomics.cs" "$here/Safety/Build.cs") ;; Wasi) more=("$here/Safety/Build.cs" "$here/../plugins/files/RealFolder.cs") ;; WasiHttp) more=("$here/Safety/Build.cs" "$here"/../plugins/components/host/*.cs) ;; WasiMore) more=("$here"/../plugins/components/host/*.cs) ;; Random) more=("$here/Slices.cs") ;; Languages) more=("$here/Safety/Build.cs" "$here"/../plugins/languages/*.cs) ;; Spec) more=("$here/Slices.cs" "$here/Safety/Build.cs") ;; esac
  mkdir -p "$out/$1"
  dotnet "$csc" -nologo -noconfig -nostdlib -optimize+ -langversion:9.0 -warn:0 "-define:ENABLE_MONO;$ticks" -r:$library/mscorlib.dll -r:$library/System.dll -r:$library/System.Core.dll ${flags[@]+"${flags[@]}"} \
    "-out:$out/$1/app.exe" "${parts[@]}" "$here/$1"/*.cs "${more[@]}" >&2 || return 1
  echo "$out/$1/app.exe"
}
code=0
app="$(program Spec)"; for v in 2.0 3.0 own custom-page-sizes $([[ "$ticks" != *WASM_ATOMICS* ]] || echo threads); do mono "$app" "$cache/tests-$v" -known "$here/Spec/known.txt" | grep -v '^left out' || code=1; done
app="$(program Safety)"; for part in callbacks edges attacks; do mono "$app" $part > "$out/$part.txt" || { code=1; grep WRONG "$out/$part.txt"; }; echo "$part: $(tail -1 "$out/$part.txt")"; done
app="$(program Stacks)"; mono "$app" "$(FILL=1 TICKS="$ticks" "$here/Stacks/run.sh")" 100000 || code=1
app="$(program Use)"; mono "$app" "$(FILL=1 "$here/Use/run.sh")" || code=1
app="$(program Wasi)"; read -ra arguments <<< "$(FILL=1 "$here/Wasi/run.sh")"; "$here/Wasi/small.sh" mono "$app" "${arguments[@]}" || code=1
app="$(program Components)"; tests="$(python3 "$here/Components/prepare.py")"
mono "$app" bombs | grep -E "WRONG|did harm" || code=1; mono "$app" host "$tests-own/host.wasm" || code=1; mono "$app" "$tests" -known "$here/Components/known.txt" || code=1
app="$(program ComponentPrograms)"; read -ra arguments <<< "$(FILL=1 "$here/ComponentPrograms/run.sh")"; mono "$app" "${arguments[@]}" || code=1
app="$(program WasiHttp)"; APP="mono $app" "$here/WasiHttp/each.sh" "$(FILL=1 "$here/WasiHttp/run.sh" | tail -1)" || code=1
app="$(program WasiMore)"; read -ra arguments <<< "$(FILL=1 "$here/WasiMore/run.sh")"; mono "$app" "${arguments[@]}" || code=1
app="$(program Guests)"; mono "$app" "$(FILL=1 "$here/Guests/run.sh" | tail -1)" || code=1
app="$(program Random)"
for i in 0 1 2; do parts=("simd tail exceptions" "" "simd operations")
  node --experimental-wasm-exnref "$here/Random/make.js" $((8000 + i)) $((i < 2 ? 2000 : 30)) "${parts[$i]}" > "$out/$i.txt"; mono "$app" "$out/$i.txt" || code=1
done
[[ "$ticks" != *WASM_ATOMICS* ]] || { node --experimental-wasm-exnref "$here/Random/make.js" 8003 2000 "simd tail exceptions memories atomics" > "$out/3.txt"; mono "$app" "$out/3.txt" || code=1; }
node --experimental-wasm-exnref "$here/Random/objects.js" 8000 1000 "where simd exceptions" > "$out/objects.txt"; mono "$app" "$out/objects.txt" "" -where || code=1
# Modules that tools/lower has translated, on a core without the parts of 3.0.
ticks="TRANSLATED;WASM_NO_SIMD;WASM_NO_RELAXED_SIMD;WASM_NO_EXCEPTIONS;WASM_NO_TAIL_CALLS;WASM_NO_FUNCTION_REFERENCES;WASM_NO_GC;WASM_NO_MEMORIES"
for name in Spec Random Lower Languages Stacks; do app="$(program $name)"; mkdir -p "$out/apps/$name"; printf '#!/bin/sh\nexec mono "%s" "$@"\n' "$app" > "$out/apps/$name/app"; chmod +x "$out/apps/$name/app"; done
APPS="$out/apps" "$here/Lower/run.sh" official random objects stacks module programs || code=1
exit $code
