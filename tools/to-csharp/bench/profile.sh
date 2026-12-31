#!/usr/bin/env bash
# profile.sh OUT [GAMES]: writes into OUT which functions of QuickJS the games of the project's bench/programs/games.js use, for to-csharp's -profile. GAMES: some of them, such as entities,path. OUT lua: the programs of Lua.cs.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; mine="$(dirname "$here")"; project="$(cd "$mine/../.." && pwd)"
out="$(realpath "$1")"; modules="$("$project/bench/modules.sh")"; work="$(mktemp -d)"; trap 'rm -rf "$work"' EXIT
cp "$project"/src/PocketWasm/*.cs "$work/"; cp "$here/Profile.cs" "$work/Main.cs"
if [ "${2:-}" = lua ]; then cp "$here/Lua.cs" "$work/Main.cs"; echo "static partial class Engine { static PocketWasm.Module Made(byte[] b) { return new PocketWasm.Module(b); } }" > "$work/Made.cs"; fi
echo '<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><LangVersion>9.0</LangVersion><AssemblyName>profile</AssemblyName><DefineConstants>$(DefineConstants);WASM_PROFILE</DefineConstants></PropertyGroup></Project>' > "$work/profile.csproj"
dotnet build "$work" -c Release -v q -nologo -clp:NoSummary -o "$work/out" > "$work/log" || { grep -m 5 error "$work/log"; exit 1; }
if [ "${2:-}" = lua ]; then dotnet "$work/out/profile.dll" "$modules/lua.wasm" -profile "$out"; exit; fi
dotnet "$work/out/profile.dll" "$modules/quickjs-alone.wasm" "$project/bench/programs/games.js" "$out" "${2:-entities,vectors,particles,path,events,inventory,results,behaviour,parse}"
