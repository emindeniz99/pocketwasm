#!/usr/bin/env bash
# profile.sh ENGINE.wasm OUT: which functions of an engine are worth compiling, for -profile of tools/to-csharp: a line for each with its number and its part of the steps. Half of the steps ran in nine small games, and half in calls between scripts and a class with [Guest]: games alone call nothing of C#, and then what carries a call stays interpreted.
# engines/quickjs.profile and engines/lua.profile come from here, once for each new engine: a number means another function there.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; project="$(cd "$here/../.." && pwd)"; games="$project/docs/research/scripts/engines"; work="$(mktemp -d "${TMPDIR:-/tmp}/profile.XXXX")"
trap 'rm -r "$work"' EXIT
case "$(basename "$1")" in lua*) cp "$games/games.lua" "$work/games" ;; *) { echo -n "const GAMES = "; cat "$project/bench/programs/games.js" "$games/driver.js"; } > "$work/games" ;; esac
cat > "$work/calls.csproj" <<P
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><LangVersion>9.0</LangVersion><DefineConstants>WASM_PROFILE;WASM_GUESTS;WASM_NO_GUEST_PLUGINS</DefineConstants></PropertyGroup>
  <ItemGroup>
    <Compile Include="$project/src/WasmCore/*.cs;$project/src/WasmCore.Guests/*.cs;$project/bench/programs/Calls.cs" />
    <ProjectReference Include="$project/src/WasmCore.Guests/Generator/WasmCore.Guests.Generator.csproj" OutputItemType="Analyzer" ReferenceOutputAssembly="false" />
  </ItemGroup>
</Project>
P
dotnet build "$work" -c Release -v q -nologo -clp:NoSummary -o "$work/out" > "$work/log" || { grep -m 5 error "$work/log" >&2; exit 1; }
dotnet "$work/out/calls.dll" "$1" "$work/games" "$2"
