#!/usr/bin/env bash
# tasks.sh: components with async functions, streams and futures, and programs for WASI 0.3, after the converter. They need the class Stacks, which the core does not have yet: this makes a copy of the core and applies the two patches of docs/research/scripts to it.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; core="$here/../.."; cache="${TESTS:-$HOME/.cache/csharp-wasm-core-tests}"; mkdir -p "$cache/converter"; out="$(mktemp -d "$cache/converter/tasks.XXXX")"; mkdir "$out/files"; code=0
if [ -f "$core/src/WasmCore/Stacks.cs" ]; then source="$core/src/WasmCore"; else
  mkdir "$out/core"; cp -r "$core/src" "$out/core/"; git -C "$out/core" init -q .
  for one in door-for-tasks door-that-waits; do git -C "$out/core" apply --include='src/WasmCore/*' "$core/docs/research/scripts/$one.patch"; done; source="$out/core/src/WasmCore"; fi
"$core/plugins/components/join/build.sh" "$out/join.wasm"; for one in wasi2 wasi3; do "$core/plugins/components/build.sh" $one "$out/$one.wasm"; done
FLAGS='-DROOT="fs-tests.dir"' "$core/plugins/components/build.sh" wasi3 "$out/tests.wasm" # see test/ComponentPrograms/run.sh
build() { # NAME TICKS SOURCE...
  local name="$1" ticks="$2"; shift 2; mkdir "$out/$name"
  { echo "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><LangVersion>9.0</LangVersion><InvariantGlobalization>true</InvariantGlobalization><EnableDefaultCompileItems>false</EnableDefaultCompileItems><DefineConstants>\$(DefineConstants);WASM_STACKS;$ticks</DefineConstants></PropertyGroup><ItemGroup>"
    for one in "$source/*.cs" "$core/plugins/components/host/ConvertedComponent.cs" "$core/plugins/components/host/ComponentTasks.cs" "$core/plugins/components/host/ComponentConverter.cs" "$@"; do echo "<Compile Include=\"$one\" />"; done; echo "</ItemGroup></Project>"; } > "$out/$name/$name.csproj"
  dotnet build "$out/$name" -c Release -v q -nologo -clp:NoSummary -o "$out/$name/bin" > "$out/$name.txt" || { grep -m 10 error "$out/$name.txt" | sort -u; exit 1; }; }

build official "WASM_CONVERTED;WASM_PROPOSALS" "$core/test/Components/Program.cs" "$core/test/Components/Host.cs"
wasm-tools parse "$core/test/Components/own/host.wat" -o "$out/host.wasm"; CONVERTER="$out/join.wasm" dotnet "$out/official/bin/official.dll" host "$out/host.wasm" || code=1
for slices in "" 7; do
  CONVERTER="$out/join.wasm" SLICES=$slices dotnet "$out/official/bin/official.dll" "$(python3 "$core/test/Components/prepare.py")" > "$out/official.txt" || code=1; tail -1 "$out/official.txt"
  grep -qE ": 1575 passed, .* 0 failed, .* 5 left out, 296 wrong ones taken" "$out/official.txt" || { echo "WRONG official tests: not 1575, 5 and 296"; code=1; }
done
# Programs at random with streams, futures, sets, tasks and threads. What they say comes from the loader. An engine that takes other steps runs out of fuel at another place.
around="$(ONLY=comp "$core/test/AttackAround/build.sh")"; mkdir "$out/random" "$out/ready"
for one in both threads; do dotnet "$around/comp/bin/comp.dll" async "$around/components" $one "$out/random/$one.wast" "${SEED:-1}" "${COUNT:-400}" | tail -1; sed -i '/;; WasmTrap Limit/d' "$out/random/$one.wast"; done
python3 "$core/test/Components/prepare.py" "$out/random" "$out/ready"; CONVERTER="$out/join.wasm" dotnet "$out/official/bin/official.dll" "$out/ready" > "$out/random.txt" || { code=1; head -5 "$out/random.txt" | cut -c1-300; }; echo "at random: $(tail -1 "$out/random.txt")"
build programs "" "$here/Program.cs" "$here/Values.cs" "$here/Programs.cs" "$here/Hurt.cs"
dotnet "$out/programs/bin/programs.dll" programs "$out/join.wasm" "$out/wasi2.wasm" "$(python3 "$core/test/ComponentPrograms/prepare.py")" "$out/files" "$core/test/ComponentPrograms/known.txt" "$out/wasi3.wasm" "$out/tests.wasm" || code=1
# wasi:http 0.2 and 0.3, with the rules of WasiHttp.cs.
build http WASM_CONVERTED "$core/test/WasiHttp/*.cs" "$core/test/Safety/Build.cs" "$core/plugins/components/host/WasiHttp.cs"
CONVERTER="$out/join.wasm" APP="dotnet $out/http/bin/http.dll" REAL=real "$core/test/WasiHttp/each.sh" "$(FILL=1 "$core/test/WasiHttp/run.sh" | tail -1)" || code=1
wasm-tools parse "$here/hogs.wat" -o "$out/hogs.wasm"; dotnet "$out/programs/bin/programs.dll" hogs "$out/join.wasm" "$out/hogs.wasm" || code=1
(cd "$out"; dotnet "$out/programs/bin/programs.dll" hurt "$out/join.wasm" "$(python3 "$core/test/Components/prepare.py")" 1 3000) || code=1
exit $code
