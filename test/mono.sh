#!/usr/bin/env bash
# mono.sh: the tests on Mono, which Unity's editor uses in a version of its own. Needs mono-runtime and libmono-cil-dev of Ubuntu, and what test/check.sh needs: run that first, it downloads the tests. TICKS: the parts of the core.
set -euo pipefail
command -v wasm-tools > /dev/null || export PATH="$PATH:$HOME/.cache/tools/cargo/bin"
here="$(cd "$(dirname "$0")" && pwd)"; cache="${TESTS:-$HOME/.cache/pocketwasm-tests}"; out="$(mktemp -d "$cache/mono.XXXX")"; ticks="${TICKS:-WASM_SIGNATURES}"; library=/usr/lib/mono/4.5
sdk="$(dirname "$(realpath "$(command -v dotnet)")")"; csc="$(find "$sdk"/sdk -path '*/Roslyn/bincore/csc.dll' | sort -V | tail -1)"
program() { # FOLDER
  local parts=("$here"/../src/PocketWasm/*.cs) ticks="$ticks"; [[ "$1" != Component* && "$1" != Wasi?* && "$1" != Sockets ]] || { parts+=("$here"/../src/PocketWasm.Components/*.cs); ticks+=";WASM_COMPONENTS;WASM_SOCKETS"; }
  local flags=(); [[ "$1" != Guests ]] || { parts+=("$here"/../src/PocketWasm.Guests/*.cs); ticks+=";WASM_GUESTS"; flags=("$(. "$here/../bench/common.sh"; generator)"); }
  local more=(); case $1 in ComponentPrograms) more=("$here/Wasi/Raw.cs") ;; Use) more=("$here/Safety/Build.cs") ;; Lower) more=(-define:TRANSLATED "$here/Safety/Atomics.cs" "$here/Safety/Build.cs") ;; Wasi) more=("$here/Safety/Build.cs" "$here/../plugins/files/RealFolder.cs") ;; WasiHttp) more=("$here/Safety/Build.cs" "$here"/../plugins/components/host/*.cs) ;; WasiMore | ComponentNames) more=("$here"/../plugins/components/host/*.cs) ;; Random) more=("$here/Slices.cs") ;; Languages) more=("$here/Safety/Build.cs" "$here"/../plugins/languages/*.cs) ;; Spec) more=("$here/Slices.cs" "$here/Safety/Build.cs") ;; esac
  mkdir -p "$out/$1"
  dotnet "$csc" -nologo -noconfig -nostdlib -optimize+ -langversion:9.0 -warn:0 "-define:ENABLE_MONO;$ticks" -r:$library/mscorlib.dll -r:$library/System.dll -r:$library/System.Core.dll ${flags[@]+"${flags[@]}"} \
    "-out:$out/$1/app.exe" "${parts[@]}" "$here/$1"/*.cs "${more[@]}" >&2 || return 1
  echo "$out/$1/app.exe"
}
spec() { local code=0 app v; app="$(program Spec)"; for v in 2.0 3.0 own custom-page-sizes $([[ "$ticks" != *WASM_ATOMICS* ]] || echo threads); do mono "$app" "$cache/tests-$v" -known "$here/Spec/known.txt" | grep -v '^left out' || code=1; done; return $code; }
safety() { local code=0 app part; app="$(program Safety)"; for part in callbacks edges attacks; do mono "$app" $part > "$out/$part.txt" || { code=1; grep WRONG "$out/$part.txt"; }; echo "$part: $(tail -1 "$out/$part.txt")"; done; return $code; }
# with FOLDER BEFORE...: the program on the folder that its run.sh fills.
with() { local app arguments; app="$(program "$1")"; read -ra arguments <<< "$(FILL=1 TICKS="$ticks" "$here/$1/run.sh" | tail -1)"; "${@:2}" mono "$app" "${arguments[@]}" $([ "$1" != Stacks ] || echo 100000); }
components() { local code=0 app tests; app="$(program Components)"; tests="$(python3 "$here/Components/prepare.py")"
  mono "$app" bombs | grep -E "WRONG|did harm" || code=1; mono "$app" host "$tests-own/host.wasm" || code=1; mono "$app" hostile "$tests-own/hostile" > "$out/hostile.txt" || { code=1; grep WRONG "$out/hostile.txt"; }; mono "$app" "$tests" -known "$here/Components/known.txt" || code=1; return $code; }
# Names of one hash code, which only Mono has: test/ComponentNames/Program.cs.
names() { mono "$(program ComponentNames)"; }
http() { APP="mono $(program WasiHttp)" "$here/WasiHttp/each.sh" "$(FILL=1 "$here/WasiHttp/run.sh" | tail -1)"; }
sockets() { APP="mono $(program Sockets)" "$here/Sockets/each.sh" "$(FILL=1 "$here/Sockets/run.sh" | tail -1)"; }
random() { local code=0 app parts i; app="$(program Random)"
  for i in 0 1 2; do parts=("simd tail exceptions" "" "simd operations")
    node --experimental-wasm-exnref "$here/Random/make.js" $((8000 + i)) $((i < 2 ? 2000 : 30)) "${parts[$i]}" > "$out/$i.txt"; mono "$app" "$out/$i.txt" || code=1
  done
  [[ "$ticks" != *WASM_ATOMICS* ]] || { node --experimental-wasm-exnref "$here/Random/make.js" 8003 2000 "simd tail exceptions memories atomics" > "$out/3.txt"; mono "$app" "$out/3.txt" || code=1; }
  node --experimental-wasm-exnref "$here/Random/objects.js" 8000 1000 "where simd exceptions" > "$out/objects.txt"; mono "$app" "$out/objects.txt" "" -where || code=1; return $code; }
# Modules that tools/lower has translated, on a core without the parts of 3.0.
lower() { local app name; ticks="TRANSLATED;WASM_NO_SIMD;WASM_NO_RELAXED_SIMD;WASM_NO_EXCEPTIONS;WASM_NO_TAIL_CALLS;WASM_NO_FUNCTION_REFERENCES;WASM_NO_GC;WASM_NO_MEMORIES"; out="$out/lowered"
  for name in Spec Random Lower Languages Stacks; do app="$(program $name)"; mkdir -p "$out/apps/$name"; printf '#!/bin/sh\nexec mono "%s" "$@"\n' "$app" > "$out/apps/$name/app"; chmod +x "$out/apps/$name/app"; done
  APPS="$out/apps" "$here/Lower/run.sh" official random objects stacks module programs; }
whole=1; . "$here/pool.sh"
for one in spec safety components names http sockets random lower; do start mono-$one $one; done
for one in Stacks Use WasiMore Guests; do start mono-$one with $one env; done; start mono-ComponentPrograms with ComponentPrograms "$here/Sockets/six.sh"; start mono-open-door "$here/OpenDoor/mono.sh"; start mono-Wasi with Wasi "$here/Wasi/small.sh"
go; exit $code
