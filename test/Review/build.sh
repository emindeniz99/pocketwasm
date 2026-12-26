#!/usr/bin/env bash
# build.sh: builds the program of the review for .NET and prints its folder. TICKS: the parts of the core, WASM_PROPOSALS without it. CORE: another checkout whose core is tested.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; cache="${TESTS:-$HOME/.cache/csharp-wasm-core-tests}"; core="$(cd "${CORE:-$here/../..}" && pwd)"; src="$core/src/WasmCore"
ticks="${TICKS-WASM_PROPOSALS}"
name="review-$(echo "$core $ticks" | sha256sum | cut -c1-10)"
mkdir -p "$cache/bin" "$cache/projects/$name"; export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
cat > "$cache/projects/$name/review.csproj" <<X
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><LangVersion>9.0</LangVersion><AssemblyName>review</AssemblyName><InvariantGlobalization>true</InvariantGlobalization><DebugType>none</DebugType>
    <EnableDefaultCompileItems>false</EnableDefaultCompileItems><DefineConstants>\$(DefineConstants);$ticks</DefineConstants>
  </PropertyGroup>
  <ItemGroup><Compile Include="$src/**/*.cs" Exclude="$src/obj/**;$src/bin/**" /><Compile Include="$here/*.cs" /></ItemGroup>
</Project>
X
dotnet build "$cache/projects/$name" -c Release -v q -nologo -clp:NoSummary -o "$cache/bin/$name" > "$cache/projects/$name/log.txt" || { grep -m 10 error "$cache/projects/$name/log.txt" | sort -u >&2; exit 1; }
echo "$cache/bin/$name"
