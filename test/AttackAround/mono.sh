#!/usr/bin/env bash
# mono.sh [SEED] [COUNT]: the parts for states, scripts, QuickJS, files and the host of events on Mono, as in Unity's editor. Needs mono-runtime and libmono-cil-dev of Ubuntu.
set -uo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; bin="$("$here/build.sh")" || exit 1; core="$(cd "${CORE:-$here/../..}" && pwd)"; library=/usr/lib/mono/4.5; code=0; pids=(); mkdir -p "$bin/mono"
sdk="$(dirname "$(realpath "$(command -v dotnet)")")"; csc="$(find "$sdk"/sdk -path '*/Roslyn/bincore/csc.dll' | sort -V | tail -1)"
ticks="$(sed -n 's/.*UNITY_2022_3_OR_NEWER;\(.*\)<.DefineConstants>.*/\1/p' "$bin/around/around.csproj")"
shopt -s nullglob
dotnet "$csc" -nologo -noconfig -nostdlib -optimize+ -langversion:9.0 -warn:0 "-define:MONO;$ticks" -r:$library/mscorlib.dll -r:$library/System.dll -r:$library/System.Core.dll "-out:$bin/mono/around.exe" \
  "$core"/src/WasmCore/*.cs "$core"/tools/scripts/csharp/*.cs "$here"/{Tests,Around,StatesPart,ScriptsPart,QuickPart,FilesPart,CutPart}.cs "$here/../Wasi/Raw.cs" "$core"/samples/two-engines/{QuickJs,Game}.cs "$core"/samples/two-engines/IScripts*.cs || exit 1
dotnet "$csc" -nologo -noconfig -nostdlib -optimize+ -langversion:9.0 -warn:0 "-define:MONO;UNITY_2022_3_OR_NEWER;UNITY_5_3_OR_NEWER;$ticks" -r:$library/mscorlib.dll -r:$library/System.dll -r:$library/System.Core.dll -r:$library/System.Web.Extensions.dll "-out:$bin/mono/host.exe" \
  "$core"/src/WasmCore/*.cs "$core"/tools/scripts/csharp/*.cs "$core/unity/Components/WasmFile.cs" "$core"/samples/scripts/host/{EventHost,EventBlocks,EventViews,EventOutside,EventStage,UnityStage,EventOrder,UnityGame,UnityEvents,DemoGame}.cs "$here"/{Tests,HostStub,HostPart}.cs || exit 1
run() { timeout 300 mono "$bin/mono/around.exe" "$@" > "$bin/mono/$1.txt" 2>&1 & pids+=($!); }
run states "$here/known.txt" "$bin/modules" "${1:-1}" "${2:-3000}"; run scripts "$here/known.txt" "$bin/modules"; run quick "$here/known.txt" "$bin/engines/quickjs.wasm"; run files "$here/known.txt" "$bin/modules"
folder="$(mktemp -d "$bin/mono/host.XXXX")"; timeout 300 mono "$bin/mono/host.exe" "$here/known.txt" "$bin/host" "$folder" > "$bin/mono/host.txt" 2>&1 & pids+=($!)
for p in "${pids[@]}"; do wait "$p" || code=1; done
for part in states scripts quick files host; do echo "== $part"; cut -c1-400 "$bin/mono/$part.txt"; done
exit $code
