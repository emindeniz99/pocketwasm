#!/usr/bin/env bash
# build.sh: builds the program for .NET and prints its folder. CORE: the project whose core is attacked, such as another checkout; this one without it. TICKS: the parts of the core, all of them without it. SRC: a folder with the C# of the core instead of CORE's src.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; cache="${TESTS:-$HOME/.cache/csharp-wasm-core-tests}"; core="$(cd "${CORE:-$here/../..}" && pwd)"; src="${SRC:-$core/src/WasmCore}"
# A core from before every part was on has other names.
grep -rqs WASM_NO_SIMD "$src" && all="WASM_SIGNATURES" || all="WASM_SIMD;WASM_EXCEPTIONS;WASM_TAIL_CALLS;WASM_WASI;WASM_LOADER;WASM_NO_GC;WASM_NO_FUNCTION_REFERENCES;WASM_NO_RELAXED_SIMD"
ticks="${TICKS-$all}"
name=attack; [ -z "${CORE:-}${SRC:-}${TICKS+x}" ] || name="attack-$(echo "$core $src $ticks" | sha256sum | cut -c1-10)"
cache="${ATTACK:-$cache}"; mkdir -p "$cache/bin" "$cache/projects/$name"; export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
cat > "$cache/projects/$name/attack.csproj" <<X
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><LangVersion>9.0</LangVersion><AssemblyName>attack</AssemblyName><InvariantGlobalization>true</InvariantGlobalization><DebugType>none</DebugType>
    <!-- Times count here, and code that .NET has not optimized yet says nothing. -->
    <TieredCompilation>false</TieredCompilation><EnableDefaultCompileItems>false</EnableDefaultCompileItems><DefineConstants>\$(DefineConstants);$ticks</DefineConstants>
  </PropertyGroup>
  <ItemGroup><Compile Include="$src/**/*.cs" Exclude="$src/obj/**;$src/bin/**" /><Compile Include="$here/*.cs;$core/test/Safety/Build.cs" /></ItemGroup>
</Project>
X
dotnet build "$cache/projects/$name" -c Release -v q -nologo -clp:NoSummary -o "$cache/bin/$name" > "$cache/projects/$name/log.txt" || { grep -m 10 error "$cache/projects/$name/log.txt" | sort -u >&2; exit 1; }
echo "$cache/bin/$name"
