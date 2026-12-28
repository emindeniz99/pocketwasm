#!/usr/bin/env bash
# build.sh: builds the program and the library of this folder and prints where they are. CORE: another checkout of the project whose C# is tried, this one without it.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; own="$(cd "$here/../.." && pwd)"; core="$(cd "${CORE:-$own}" && pwd)"; around="$own/test/AttackAround"
out="${TESTS:-$HOME/.cache/csharp-wasm-core-tests}/proof/$(echo "$core" | sha256sum | cut -c1-10)"; mkdir -p "$out"; export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1 NODE_NO_WARNINGS=1
clang -shared -fPIC -O1 -Wall -Werror "$here/disk.c" -o "$out/disk.so" -ldl
[ -d "$own/tools/scripts/node_modules/jz" ] || npm ci --prefix "$own/tools/scripts" --ignore-scripts --no-audit --no-fund >&2
cp "$own/samples/scripts/game.d.ts" "$around/modules/host/greedy.ts" "$out/"; node "$own/tools/scripts/build.mjs" "$out/greedy.ts" -o "$out/greedy.wasm" > "$out/log.txt" 2>&1 || { cat "$out/log.txt" >&2; exit 1; }
for one in asks share; do wasm-tools parse "$here/$one.wat" -o "$out/$one.wasm"; done
host="$core/samples/scripts/host"; printf '%s\n' "$core"/src/WasmCore/*.cs "$core"/tools/scripts/csharp/*.cs "$core/unity/Components/WasmFile.cs" "$host"/{EventHost,EventBlocks,EventViews,EventOutside,EventStage,UnityStage,EventOrder,UnityGame,UnityEvents,DemoGame}.cs "$around/HostStub.cs" "$here"/{Play,Walk,Share}.cs > "$out/sources.txt"
cat > "$out/play.csproj" <<P
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><LangVersion>9.0</LangVersion><InvariantGlobalization>true</InvariantGlobalization><DebugType>none</DebugType>
    <EnableDefaultCompileItems>false</EnableDefaultCompileItems><NoWarn>\$(NoWarn);0649;0067</NoWarn><DefineConstants>\$(DefineConstants);UNITY_2022_3_OR_NEWER;UNITY_5_3_OR_NEWER;UNITY_STANDALONE;WASM_SIGNATURES</DefineConstants>
  </PropertyGroup>
  <ItemGroup><Compile Include="$(paste -sd ';' "$out/sources.txt")" /></ItemGroup>
</Project>
P
dotnet build "$out/play.csproj" -c Release -v q -nologo -clp:NoSummary -o "$out/bin" > "$out/log.txt" || { grep -m 10 error "$out/log.txt" | sort -u >&2; exit 1; }
echo "$out"
