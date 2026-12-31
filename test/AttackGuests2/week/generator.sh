#!/usr/bin/env bash
# generator.sh GENERATOR.dll FOLDER: the source generator on a computer in Turkish and in Swedish writes the same C# as in English.
set -uo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; core="$here/../../.."; wrong=0; first=""; what=(en_US tr_TR sv_SE)
one() { # language
  local to="$2/$1"; mkdir "$to"; cp "$here/Names.cs.txt" "$to/Names.cs"
  printf '<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net10.0</TargetFramework><LangVersion>9.0</LangVersion><DefineConstants>GUEST_FILES;WASM_GUESTS</DefineConstants><EmitCompilerGeneratedFiles>true</EmitCompilerGeneratedFiles><CompilerGeneratedFilesOutputPath>made</CompilerGeneratedFilesOutputPath><UseSharedCompilation>false</UseSharedCompilation><EnableDefaultCompileItems>false</EnableDefaultCompileItems></PropertyGroup><ItemGroup><Compile Include="Names.cs;%s/src/PocketWasm/*.cs;%s/src/PocketWasm.Guests/*.cs"/><Analyzer Include="%s"/></ItemGroup></Project>' "$core" "$core" "$3" > "$to/names.csproj"
  LC_ALL="$1.UTF-8" LANG="$1.UTF-8" DOTNET_CLI_UI_LANGUAGE=en dotnet build "$to" -v q -nologo -nodeReuse:false -clp:NoSummary > "$to/said.txt" 2>&1
}
for l in "${what[@]}"; do one "$l" "$2" "$1" 2> /dev/null & done; wait
for l in "${what[@]}"; do
  made="$(find "$2/$l/made" -name '*.cs' 2> /dev/null | sort | xargs cat | sha256sum)"; first="${first:-$made}"
  if grep -q "error" "$2/$l/said.txt" || [ "$made" != "$first" ] || [ ! -d "$2/$l/made" ]; then echo "WRONG the generator in $l: $(grep -m 1 -o 'error.*' "$2/$l/said.txt" | cut -c1-120)"; wrong=$((wrong + 1)); fi
done
echo "${#what[@]} tests, $wrong wrong, 0 known faults"
