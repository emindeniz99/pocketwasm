#!/usr/bin/env bash
# run.sh mono|net [KB]: twenty-two endless recursions in JavaScript and Lua as C#, on a thread with so many KB of stack, 8192 without it. mono: also with the guard of the core taken away, which is what the report is about.
# run.sh steps: how many steps nine small games take, interpreted and as C#.
# Needs what test/mono.sh needs.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; . "$here/../../../../bench/common.sh"; work="$(mktemp -d)"; trap 'rm -r "$work"' EXIT; engines="$project/plugins/guests/engines"
ticks="WASM_GUESTS;WASM_NO_GUEST_PLUGINS;WASM_COMPILED;WASM_FAST_JAVASCRIPT;WASM_FAST_LUA"
main="$here/Deep.cs"; [ "$1" != steps ] || main="$here/Steps.cs"
if [ "$1" = mono ]; then
  library=/usr/lib/mono/4.5; sdk="$(dirname "$(realpath "$(command -v dotnet)")")"; csc="$(find "$sdk"/sdk -path '*/Roslyn/bincore/csc.dll' | sort -V | tail -1)"
  # Without ENABLE_MONO, which Unity sets, the core does not know that it is on Mono.
  dotnet "$csc" -nologo -noconfig -nostdlib -optimize+ -langversion:9.0 -warn:0 "-define:$ticks" -r:$library/mscorlib.dll -r:$library/System.dll -r:$library/System.Core.dll "$(generator)" "-out:$work/app.exe" "$project"/src/PocketWasm/*.cs "$project"/src/PocketWasm.Guests/*.cs "$main"
  run=(mono "$work/app.exe")
else
  cat > "$work/app.csproj" <<P
<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><LangVersion>9.0</LangVersion><EnableDefaultCompileItems>false</EnableDefaultCompileItems><DefineConstants>$ticks</DefineConstants></PropertyGroup>
<ItemGroup><Compile Include="$project/src/PocketWasm/*.cs;$project/src/PocketWasm.Guests/*.cs;$main" /><ProjectReference Include="$project/src/PocketWasm.Guests/Generator/PocketWasm.Guests.Generator.csproj" OutputItemType="Analyzer" ReferenceOutputAssembly="false" /></ItemGroup></Project>
P
  dotnet build "$work" -c Release -v q -nologo -clp:NoSummary -o "$work/out" > "$work/log" || { grep -m 5 error "$work/log"; exit 1; }; run=(dotnet "$work/out/app.dll")
fi
if [ "$1" = steps ]; then
  games="$project/docs/research/scripts/engines"; { echo -n "const GAMES = "; cat "$bench/programs/games.js" "$games/driver.js"; } > "$work/games.js"
  "${run[@]}" "$engines/quickjs.wasm" "$work/games.js"; "${run[@]}" "$engines/lua.wasm" "$games/games.lua"
else for engine in quickjs lua; do "${run[@]}" "$engines/$engine.wasm" "${2:-8192}" || echo "$engine: the process ended"; done; fi
