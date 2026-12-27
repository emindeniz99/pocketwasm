#!/usr/bin/env bash
# build.sh: builds the programs of this folder for .NET, makes the modules, and prints the folder. ONLY=comp: only the part for components. CORE: the project that is attacked, such as another checkout; this one without it.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; core="$(cd "${CORE:-$here/../..}" && pwd)"; cache="${TESTS:-$HOME/.cache/csharp-wasm-core-tests}/around"
out="$cache/$(echo "$core" | sha256sum | cut -c1-10)"; mkdir -p "$out/around" "$out/unity" "$out/modules"; export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1 NODE_NO_WARNINGS=1
ticks="WASM_SIGNATURES;WASM_SAMPLE_UI"
[ ! -f "$core/src/WasmCore/SavedStart.cs" ] || ticks="$ticks;SAVED_START"
if [ -f "$core/plugins/wasi/build.sh" ]; then ticks="$ticks;FILES"; "$core/plugins/wasi/build.sh" "$out/modules/files.wasm" >&2; fi
for f in "$here"/modules/*.wat; do wasm-tools parse "$f" -o "$out/modules/$(basename "$f" .wat).wasm"; done
[ -d "$core/tools/scripts/node_modules/jz" ] || npm ci --prefix "$core/tools/scripts" --ignore-scripts --no-audit --no-fund >&2
for f in values exports noisy; do node "$core/tools/scripts/build.mjs" "$here/modules/$f.ts" -o "$out/modules/$f.wasm" > "$out/$f.txt" 2>&1 || { : > "$out/modules/$f.wasm"; cat "$out/$f.txt" >&2; }; done
ln -sfn "$("$core/bench/modules.sh")" "$out/engines"
project() { # NAME, the sources
  cat > "$out/$1/$1.csproj" <<P
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><LangVersion>9.0</LangVersion><InvariantGlobalization>true</InvariantGlobalization><DebugType>none</DebugType>
    <TieredCompilation>false</TieredCompilation><EnableDefaultCompileItems>false</EnableDefaultCompileItems><NoWarn>\$(NoWarn);0649;0067</NoWarn><DefineConstants>\$(DefineConstants);UNITY_2022_3_OR_NEWER;$ticks</DefineConstants>
  </PropertyGroup>
  <ItemGroup><Compile Include="$2" Exclude="$out/package/Components/Checks.cs;$out/package/Samples~/**/Checks.cs" /></ItemGroup>
</Project>
P
  dotnet build "$out/$1" -c Release -v q -nologo -clp:NoSummary -o "$out/$1/bin" > "$out/$1/log.txt" || { grep -m 10 error "$out/$1/log.txt" | sort -u >&2; return 1; }
}
[ "${ONLY:-}" = comp ] || project around "$core/src/WasmCore/*.cs;$core/tools/scripts/csharp/*.cs;$here/Tests.cs;$here/Around.cs;$here/LoaderPart.cs;$here/StatesPart.cs;$here/ScriptsPart.cs;$here/QuickPart.cs;$here/FilesPart.cs;$here/../Wasi/Raw.cs;$here/CutPart.cs;$core/samples/two-engines/QuickJs.cs;$core/samples/two-engines/Game.cs;$core/samples/two-engines/IScripts*.cs" & one=$!
if [ -z "${ONLY:-}" ] && [ -f "$here/UnityPart.cs" ]; then
  "$core/unity/stage.sh" "$out/package" > /dev/null
  # A new folder each time: make.sh writes no key over one that is there.
  new="$(mktemp -d "$out/signed.XXXX")"; "$core/unity/Check/make.sh" "$new" >&2; ln -sfn "$new" "$out/unity-modules"
  project unity "$core/unity/Check/UnityStub.cs;$out/package/Runtime/**/*.cs;$out/package/Components/**/*.cs;$out/package/Editor/**/*.cs;$out/package/Samples~/**/*.cs;$here/Tests.cs;$here/UnityPart.cs"
fi
if [ -z "${ONLY:-}" ] && [ -f "$core/samples/scripts/host/EventHost.cs" ]; then
  mkdir -p "$out/host"; cp "$core/samples/scripts/game.d.ts" "$core"/samples/scripts/templates/*.schema.json "$here"/modules/host/*.ts "$out/host/"
  for f in "$here"/modules/host/*.ts; do node "$core/tools/scripts/build.mjs" "$out/host/$(basename "$f")" -o "$out/host/$(basename "$f" .ts).wasm" > "$out/host/log.txt" 2>&1 || { cat "$out/host/log.txt" >&2; exit 1; }; done
  ticks="$ticks;UNITY_5_3_OR_NEWER"; project host "$core/src/WasmCore/*.cs;$core/tools/scripts/csharp/*.cs;$core/unity/Components/WasmFile.cs;$core/samples/scripts/host/Event*.cs;$core/samples/scripts/host/UnityGame.cs;$core/samples/scripts/host/UnityStage.cs;$core/samples/scripts/host/DemoGame.cs;$here/HostStub.cs;$here/HostPart.cs;$here/Tests.cs" 2> /dev/null || { echo "NOT TRIED: host, for this core has another samples/scripts/host" >&2; [ ! -f "$out/host/bin/host.dll" ] || mv -f "$out/host/bin/host.dll" "$out/host/bin/old.dll"; }
fi
if [ -d "$core/src/WasmCore.Components" ]; then
  mkdir -p "$out/comp" "$out/components"; for f in "$here"/modules/components/*.wat; do wasm-tools parse "$f" -o "$out/components/$(basename "$f" .wat).wasm"; done; cp "$here"/modules/components/{both,threads}.wat "$out/components/"
  (ticks="$ticks;WASM_COMPONENTS"; project comp "$core/src/WasmCore/*.cs;$core/src/WasmCore.Components/*.cs;$here/Tests.cs;$here/CompPart.cs")
fi
wait $one
echo "$out"
