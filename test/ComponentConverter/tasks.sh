#!/usr/bin/env bash
# tasks.sh [il2cpp]: components with async functions, streams and futures, and programs for WASI 0.3, after the converter. All official tests of the Component Model. run.sh has the rest.
# il2cpp: the same as programs that Unity's il2cpp makes, for x64. SEED, COUNT: of the programs at random. FILL=1: only makes the files, and prints their folder. Needs what run.sh needs.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; core="$(cd "$here/../.." && pwd)"; cache="${TESTS:-$HOME/.cache/csharp-wasm-core-tests}"; mkdir -p "$cache/converter"; out="$(mktemp -d "$cache/converter/tasks.XXXX")"; mkdir "$out/files" "$out/random" "$out/ready"; code=0; what="${1:-}"
"$core/plugins/components/join/build.sh" "$out/join.wasm"; for one in wasi2 wasi3; do "$core/plugins/components/build.sh" $one "$out/$one.wasm"; done; export CONVERTER="$out/join.wasm"
FLAGS='-DROOT="fs-tests.dir"' "$core/plugins/components/build.sh" wasi3 "$out/tests.wasm" # see test/ComponentPrograms/run.sh
wasm-tools parse "$core/test/Components/own/host.wat" -o "$out/host.wasm"; wasm-tools parse "$here/hogs.wat" -o "$out/hogs.wasm"
# Programs at random with streams, futures, sets, tasks and threads. What they say comes from the loader. An engine that takes other steps runs out of fuel at another place.
around="$(ONLY=comp "$core/test/AttackAround/build.sh")"
for one in both threads; do dotnet "$around/comp/bin/comp.dll" async "$around/components" $one "$out/random/$one.wast" "${SEED:-1}" "${COUNT:-400}" | tail -1; sed -i '/;; WasmTrap Limit/d' "$out/random/$one.wast"; done
python3 "$core/test/Components/prepare.py" "$out/random" "$out/ready"
[ -z "${FILL:-}" ] || { echo "$out"; exit 0; }
if [ "$what" = il2cpp ]; then . "$core/bench/common.sh"; "$bench/unity.sh" >&2; export OPT="${OPT:--O3}"; fi
build() { # NAME TICKS SOURCE...: a program, and in "$out/run-NAME" the command that runs it
  local name="$1" ticks="$2" dll; shift 2; set -- "$@" "$core"/plugins/components/host/{ConvertedComponent,ComponentTasks,ComponentConverter}.cs
  if [ "$what" = il2cpp ]; then
    dll="$(mktemp -d "$BENCH/build/dll.XXXX")"; library "$dll" "$ticks"; { echo "-define:$ticks"; printf '%s\n' "$@"; } > "$dll/main.rsp"
    echo "$(il2cpp "tasks-$name" "$dll" "@$dll/main.rsp" Experimental)/app" > "$out/run-$name"; return
  fi
  mkdir "$out/$name"
  { echo "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><LangVersion>9.0</LangVersion><InvariantGlobalization>true</InvariantGlobalization><EnableDefaultCompileItems>false</EnableDefaultCompileItems><DefineConstants>\$(DefineConstants);$ticks</DefineConstants></PropertyGroup><ItemGroup>"
    for one in "$core/src/WasmCore/*.cs" "$@"; do echo "<Compile Include=\"$one\" />"; done; echo "</ItemGroup></Project>"; } > "$out/$name/$name.csproj"
  dotnet build "$out/$name" -c Release -v q -nologo -clp:NoSummary -o "$out/$name/bin" > "$out/$name.txt" || { grep -m 10 error "$out/$name.txt" | sort -u; exit 1; }
  echo "dotnet $out/$name/bin/$name.dll" > "$out/run-$name"
}
run() { local app; read -ra app < "$out/run-$1"; shift; "${app[@]}" "$@"; }

build official "WASM_CONVERTED;WASM_PROPOSALS" "$core"/test/Components/{Program,Host}.cs
run official host "$out/host.wasm" || code=1
tests="$(python3 "$core/test/Components/prepare.py")"
for slices in "" 7; do
  SLICES=$slices run official "$tests" > "$out/official.txt" || code=1; tail -1 "$out/official.txt"
  grep -qE ": 1575 passed, .* 0 failed, .* 5 left out, 296 wrong ones taken" "$out/official.txt" || { echo "WRONG official tests: not 1575, 5 and 296"; code=1; }
done
run official "$out/ready" > "$out/random.txt" || { code=1; head -5 "$out/random.txt" | cut -c1-300; }; echo "at random: $(tail -1 "$out/random.txt")"

build programs WASM_CONVERTED "$here"/{Program,Values,Programs,Hurt}.cs
run programs values "$out/join.wasm" "$(FILL=1 "$here/run.sh" | tail -1)/values" || code=1
run programs programs "$out/join.wasm" "$out/wasi2.wasm" "$(python3 "$core/test/ComponentPrograms/prepare.py")" "$out/files" "$core/test/ComponentPrograms/known.txt" "$out/wasi3.wasm" "$out/tests.wasm" || code=1
# wasi:http 0.2 and 0.3, with the rules of WasiHttp.cs. il2cpp has no server.
build http WASM_CONVERTED "$core"/test/WasiHttp/*.cs "$core/test/Safety/Build.cs" "$core/plugins/components/host/WasiHttp.cs"
real=real; [ "$what" != il2cpp ] || real=""
APP="$(cat "$out/run-http")" REAL=$real "$core/test/WasiHttp/each.sh" "$(FILL=1 "$core/test/WasiHttp/run.sh" | tail -1)" || code=1
run programs hogs "$out/join.wasm" "$out/hogs.wasm" || code=1
(cd "$out"; run programs hurt "$out/join.wasm" "$tests" 1 3000) || code=1
exit $code
