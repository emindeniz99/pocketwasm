#!/usr/bin/env bash
# run.sh [made] [NAME...]: components that others published (list.txt, 280 MB the first time), through the loader and through the converter, with a server that is not real.
# made: what the tools of eight languages make today of one interface (made/make.sh, 2 GB of tools the first time).
# IL2CPP=1: as programs of Unity's il2cpp for x64 with -O3, for the times. ONLY=loader or ONLY=converted: one of the two.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; core="$(cd "$here/../.." && pwd)"; cache="${TESTS:-$HOME/.cache/csharp-wasm-core-tests}"; mkdir -p "$cache"; out="$(mktemp -d "$cache/published-run.XXXX")"; code=0
export DOTNET_NOLOGO=1 DOTNET_CLI_TELEMETRY_OPTOUT=1 CONVERTER="$out/join.wasm" FILES_WASM="$core/plugins/files/files.wasm"
"$core/plugins/components/join/build.sh" "$out/join.wasm"; for one in wasi2http wasi3 http3; do "$core/plugins/components/build.sh" $one "$out/$one.wasm"; done
if [ "${1:-}" = made ]; then shift; list="$here/made/list.txt"; files="$cache/published-made"; mkdir -p "$files"; "$here/made/make.sh" "$files" "$@"; else list="$here/list.txt"; files="$(python3 "$here/get.py")"; fi
[ -z "${IL2CPP:-}" ] || { . "$core/bench/common.sh"; "$bench/unity.sh" >&2; export OPT=-O3; }
for way in ${ONLY:-loader converted}; do
  sources=("$here/Program.cs" "$core"/plugins/components/host/Wasi*.cs)
  if [ $way = loader ]; then ticks=WASM_COMPONENTS; else ticks=WASM_CONVERTED; sources+=("$core"/plugins/components/host/{ConvertedComponent,ComponentTasks,ComponentConverter}.cs); fi
  if [ -n "${IL2CPP:-}" ]; then
    dll="$(mktemp -d "$BENCH/build/dll.XXXX")"; library "$dll" $ticks; { echo "-define:$ticks"; printf '%s\n' "${sources[@]}"; } > "$dll/main.rsp"; app=("$(il2cpp published-$way "$dll" "@$dll/main.rsp" Experimental)/app")
  else
    [ $way = converted ] || sources+=("$core"/src/WasmCore.Components/*.cs); mkdir "$out/$way"
    { echo "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><LangVersion>9.0</LangVersion><InvariantGlobalization>true</InvariantGlobalization><TieredCompilation>false</TieredCompilation><EnableDefaultCompileItems>false</EnableDefaultCompileItems><DefineConstants>\$(DefineConstants);$ticks</DefineConstants></PropertyGroup><ItemGroup>"
      for one in "$core/src/WasmCore/*.cs" "${sources[@]}"; do echo "<Compile Include=\"$one\" />"; done; echo "</ItemGroup></Project>"; } > "$out/$way/$way.csproj"
    dotnet build "$out/$way" -c Release -v q -nologo -clp:NoSummary -o "$out/$way/bin" > "$out/$way.txt" || { grep -m 10 error "$out/$way.txt" | sort -u; exit 1; }; app=(dotnet "$out/$way/bin/$way.dll")
  fi
  echo "== $way"; "${app[@]}" "$list" "$files" "$out/wasi2http.wasm" "$out/wasi3.wasm" "$out/http3.wasm" "$@" || code=1
done
# What publish.mjs puts in and says: pages.py publishes one that needs nothing.
says() { # NAME WHAT [-known]: the lines behind the size
  local got; [ -f "$files/$1.wasm" ] || return 0
  got="$(node "$core/plugins/components/publish.mjs" ${3:-} test 1 "$files/$1.wasm" "$out/published.wasm" | sed -n 2,3p | tr '\n' ';')"; [ "$got" = "plugins in it: $2;" ] || { echo "WRONG publish.mjs says of $1 ${3:-}: $got"; code=1; }
}
says fetch-rs "wasi2http;C# beside the core: WasiHttp.cs, ComponentTasks.cs, ConvertedComponent.cs"
says kv-store "wasi2;C# beside the core: WasiKeyValue.cs, ComponentTasks.cs, ConvertedComponent.cs"
says logging-to-stdout "wasi2, wasi3;C# beside the core: ComponentTasks.cs, ConvertedComponent.cs"
says fetch-rs "wasi2http;C# beside the core: WasiHttp.cs" -known
says zed-html "wasi2;C# beside the core: none" -known
# Some of them with a class of the game and nothing of components.
if [ -f "$files/eval-py.wasm" ] && [ -z "${IL2CPP:-}" ] && [ $# = 0 ]; then
  echo "== classes"; mkdir "$out/known" "$out/files"; for one in filesystem-rs eval-py time-server-js time memory-js fetch-rs; do node "$core/plugins/components/publish.mjs" -known test 1 "$files/$one.wasm" "$out/known/$one.wasm" > /dev/null; done
  dotnet build "$here/classes" -c Release -v q -nologo -clp:NoSummary -o "$out/classes" > "$out/classes.txt" || { grep -m 10 error "$out/classes.txt" | sort -u; exit 1; }; dotnet "$out/classes/classes.dll" "$out/known" "$out/files" || code=1
fi
exit $code
