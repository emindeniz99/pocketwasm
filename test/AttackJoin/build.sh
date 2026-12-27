#!/usr/bin/env bash
# build.sh: builds the converter and the program of this folder, and prints the folder with them. CORE: the project that is attacked, such as another checkout.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; core="$(cd "${CORE:-$here/../..}" && pwd)"; out="${TESTS:-$HOME/.cache/csharp-wasm-core-tests}/attack-join/$(echo "$core" | sha256sum | cut -c1-10)"; mkdir -p "$out/convert"; export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
"$core/plugins/components/join/build.sh" "$out/join.wasm"; "$core/plugins/components/build.sh" wasi2 "$out/wasi2.wasm"
cat > "$out/convert/convert.csproj" <<P
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><LangVersion>9.0</LangVersion><InvariantGlobalization>true</InvariantGlobalization><DebugType>none</DebugType>
    <EnableDefaultCompileItems>false</EnableDefaultCompileItems><NoWarn>\$(NoWarn);0649;0067</NoWarn><DefineConstants>\$(DefineConstants);WASM_COMPONENTS;WASM_NO_ASYNC</DefineConstants>
  </PropertyGroup>
  <ItemGroup><Compile Include="$core/src/WasmCore/*.cs;$core/src/WasmCore.Components/*.cs;$core/plugins/components/host/ConvertedComponent.cs;$core/plugins/components/host/ComponentTasks.cs;$core/plugins/components/host/ComponentConverter.cs;$here/*.cs" /></ItemGroup>
</Project>
P
dotnet build "$out/convert" -c Release -v q -nologo -clp:NoSummary -o "$out/convert/bin" > "$out/convert/log.txt" || { grep -m 10 error "$out/convert/log.txt" | sort -u >&2; exit 1; }
echo "$out"
