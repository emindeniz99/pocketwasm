#!/usr/bin/env bash
# run.sh [il2cpp] [PART]: async functions, streams and several components at a time, against the C# of a game: after the converter and with the loader. CORE: the project that is attacked. il2cpp: as programs of Unity's il2cpp too, with OPT.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; core="$(cd "${CORE:-$here/../..}" && pwd)"; cache="${TESTS:-$HOME/.cache/csharp-wasm-core-tests}/attack-tasks"; mkdir -p "$cache"; out="$(mktemp -d "$cache/run.XXXX")"; mkdir "$out/loader" "$out/converter"; code=0; export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
what=dotnet; [ "${1:-}" != il2cpp ] || { what=il2cpp; shift; . "$core/bench/common.sh"; "$bench/unity.sh" >&2; export OPT="${OPT:--O3}"; }
host="$core/plugins/components/host"; "$core/plugins/components/join/build.sh" "$out/join.wasm"; "$core/plugins/components/build.sh" wasi3 "$out/wasi3.wasm"
for f in "$here"/parts/*.wat; do wasm-tools parse "$f" -o "$out/loader/$(basename "$f" .wat).wasm"; done
build() { # NAME TICKS SOURCE...: a program, and in "$out/run-NAME" the command that runs it
  local name="$1" ticks="$2" dll; shift 2; set -- "$here/Tasks.cs" "$@"
  if [ $what = il2cpp ]; then
    dll="$(mktemp -d "$BENCH/build/dll.XXXX")"; library "$dll" "$ticks"; { echo "-define:$ticks"; printf '%s\n' "$@"; } > "$dll/main.rsp"
    echo "$(il2cpp "attack-tasks-$name" "$dll" "@$dll/main.rsp" Experimental)/app" > "$out/run-$name"; return
  fi
  mkdir "$out/$name-build"
  { echo "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><LangVersion>9.0</LangVersion><InvariantGlobalization>true</InvariantGlobalization><EnableDefaultCompileItems>false</EnableDefaultCompileItems><DefineConstants>\$(DefineConstants);$ticks</DefineConstants></PropertyGroup><ItemGroup>"
    for one in "$core/src/WasmCore/*.cs" "$core/src/WasmCore.Components/*.cs" "$@"; do echo "<Compile Include=\"$one\" />"; done; echo "</ItemGroup></Project>"; } > "$out/$name-build/$name.csproj"
  dotnet build "$out/$name-build" -c Release -v q -nologo -clp:NoSummary -o "$out/$name-build/bin" > "$out/$name.txt" || { grep -m 10 error "$out/$name.txt" | sort -u; exit 1; }
  echo "dotnet $out/$name-build/bin/$name.dll" > "$out/run-$name"
}
build converter WASM_CONVERTED "$host"/{ConvertedComponent,ComponentTasks,ComponentConverter}.cs & build loader WASM_COMPONENTS & wait
read -ra app < "$out/run-converter"; for f in "$out"/loader/*.wasm; do plugins=(); [[ "$f" != */sleeper.wasm ]] || plugins=("$out/wasi3.wasm"); "${app[@]}" convert "$out/converter/$(basename "$f")" "$out/join.wasm" "$f" "${plugins[@]}"; done
if [ -z "${*:-}" ] || [ "${1:-}" = lies ]; then
  read -ra app < "$out/run-converter"; echo "== lies"; python3 "$here/lies.py" "$out/converter" "$out/lies" "${SEED:-1}" "$here/known.txt" "${app[@]}" || code=1; [ "${1:-}" != lies ] || exit $code
fi
for name in converter loader; do read -ra app < "$out/run-$name"; echo "== $name"; "${app[@]}" "$out/$name" "$here/known.txt" "$@" || code=1
  # Components that call each other without end. A full stack ends the process.
  [ -z "${*:-}" ] || continue
  end="$( (ulimit -s 1024; "${app[@]}" deep "$out/$name" 60 1024) 2> /dev/null || true)"; is=wrong; [[ "$end" != Limit* ]] || is=right; was=right; ! grep -q "^$name deep |" "$here/known.txt" || was=wrong
  if [ $is = $was ]; then echo "60 components that call each other on a stack of 1 MB: $is, as known"; else echo "WRONG deep: ${end:-the process ended}, or take it out of known.txt"; code=1; fi
done
exit $code
