#!/usr/bin/env bash
# run.sh [TICKS]: the core with its names and with short ones for all that is not public: what both add to a game, ARM64 -Os. TICKS: the parts, the bare core without it.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; . "$here/../../../../bench/common.sh"; "$bench/unity.sh"; export ARCH=arm64 OPT=-Os; "$bench/arm64.sh"
ticks="${1:-$(sed -n 's/^none="\(.*\)"$/\1/p' "$bench/size.sh")}"; tool="$(mktemp -d "$BENCH/build/names.XXXX")"; cp "$here/Program.cs" "$tool/"
cat > "$tool/names.csproj" <<X
<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework></PropertyGroup><ItemGroup><PackageReference Include="Mono.Cecil" Version="0.11.6" /></ItemGroup></Project>
X
dotnet build "$tool" -c Release -v q -nologo -clp:NoSummary -o "$tool/out"
for level in Experimental Minimal; do
  sizes=(); for kind in empty long short; do
    dll="$(mktemp -d "$BENCH/build/dll.XXXX")"
    if [ $kind = empty ]; then csc "$dll" -target:library "-out:$dll/PocketWasm.dll" "$bench/programs/Empty.cs"; else library "$dll" "$ticks"; fi
    [ $kind != short ] || { dotnet "$tool/out/names.dll" "$dll/PocketWasm.dll" "$tool/short.dll"; cp "$tool/short.dll" "$dll/PocketWasm.dll"; }
    { echo "-define:NONE;$ticks"; echo "$bench/programs/Size.cs"; } > "$dll/main.rsp"
    read -r code metadata zipped zipped_metadata <<< "$(size_of "$(il2cpp size "$dll" "@$dll/main.rsp" $level)")"; sizes+=($((zipped + zipped_metadata)) "$zipped_metadata")
  done
  echo "$level: with its names $((sizes[2] - sizes[0])), of it metadata $((sizes[3] - sizes[1])); with short ones $((sizes[4] - sizes[0])), $((sizes[5] - sizes[1]))"
done
