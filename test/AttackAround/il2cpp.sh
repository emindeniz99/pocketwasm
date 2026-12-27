#!/usr/bin/env bash
# il2cpp.sh [loader|states|scripts|quick|files|host|comp|comp:PART...]: the parts as programs that Unity's il2cpp makes, for Linux. What it needs and where it writes: bench/README.md. Nothing of it may be published.
# OPT: -O3 (without it), -Os as Android has it, or -O0, a debug build. ARCH=arm64: with qemu, some 20 times slower. COUNT: damaged states. CORE: another checkout; it needs one with components for comp.
# STACK: KB for each thread, 8192 without it. IL2CPP looks at the size that new Thread gets only on iOS and Windows, so the system has to say it.
set -uo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; core="$(cd "${CORE:-$here/../..}" && pwd)"; bin="$("$here/build.sh")" || exit 1; . "$core/bench/common.sh"; "$bench/unity.sh" >&2; [ "${ARCH:-x64}" = x64 ] || "$bench/arm64.sh" >&2
export OPT="${OPT:--O3}" KEEP=1; [ "${ARCH:-x64}" = x64 ] || export SLOWER=20; [ $# -gt 0 ] || set -- loader states scripts quick files host comp
ulimit -s "${STACK:-8192}"; code=0; dll="$(mktemp -d "$BENCH/build/dll.XXXX")"; out="$(mktemp -d "$bin/il2cpp.XXXX")"
ticks="$(sed -n 's/.*UNITY_2022_3_OR_NEWER;\(.*\)<.DefineConstants>.*/\1/p' "$bin/around/around.csproj")"
program() { # NAME, sources of the library, then --, and sources of the program: prints its folder
  local name=$1 library=(); shift; while [ "$1" != -- ]; do library+=("$1"); shift; done; shift; mkdir -p "$dll/$name"; echo '[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("app")]' > "$dll/friend.cs"
  csc "$dll/$name" -target:library "-define:$ticks;WASM_COMPONENTS" "-out:$dll/$name/WasmCore.dll" "$dll/friend.cs" "${library[@]}" >&2 || return 1
  printf '%s\n' "-define:IL2CPP;UNITY_2022_3_OR_NEWER;WASM_COMPONENTS;$ticks" "$@" > "$dll/$name.rsp"; il2cpp "around-$name" "$dll/$name" "@$dll/$name.rsp" Minimal
}
shopt -s nullglob
for part in "$@"; do
  case $part in
    host) app="$(program host "$core"/src/WasmCore/*.cs "$core"/tools/scripts/csharp/*.cs -- "$core/unity/Components/WasmFile.cs" "$core"/samples/scripts/host/{EventHost,EventBlocks,EventViews,EventOutside,EventStage,UnityStage,EventOrder,UnityGame,UnityEvents,DemoGame}.cs "$here"/{Tests,HostStub,HostPart}.cs)" || { code=1; continue; }; mkdir "$out/host"; arguments=("$here/known.txt" "$bin/host" "$out/host") ;;
    comp*) [ -d "$core/src/WasmCore.Components" ] || { echo "NOT TRIED: comp, for this core has no components"; continue; }
      app="$(program comp "$core"/src/WasmCore/*.cs "$core"/src/WasmCore.Components/*.cs -- "$here"/{Tests,CompPart}.cs)" || { code=1; continue; }; arguments=("$here/known.txt" "$bin/components"); [ "$part" = comp ] || arguments+=("${part#comp:}") ;;
    *) app="$(program around "$core"/src/WasmCore/*.cs "$core"/tools/scripts/csharp/*.cs -- "$here"/{Tests,Around,LoaderPart,StatesPart,ScriptsPart,QuickPart,FilesPart,CutPart}.cs "$here/../Wasi/Raw.cs" "$core"/samples/two-engines/{QuickJs,Game}.cs "$core"/samples/two-engines/IScripts*.cs)" || { code=1; continue; }
      arguments=("$part" "$here/known.txt" "$bin/modules"); [ "$part" != quick ] || arguments[2]="$bin/engines/quickjs.wasm"; [ "$part" != loader ] || arguments=(loader "$here/known.txt"); [ "$part" != states ] || arguments+=(1 "${COUNT:-3000}") ;;
  esac
  run "$app" "${arguments[@]}" > "$out/$part.txt" 2>&1 || { code=1; echo "FAILED $part: $?"; }; echo "== $part"; cut -c1-400 "$out/$part.txt"
done
exit $code
