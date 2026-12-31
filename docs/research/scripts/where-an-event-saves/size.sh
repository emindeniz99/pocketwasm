#!/usr/bin/env bash
# size.sh NAME CORE HOST TICKS: what a game with the host of events weighs, in one line: program and metadata, each zipped (zlib 9), for ARM64 with -Os, at the stripping levels Minimal and High. CORE: a checkout whose src is measured. HOST: one whose samples/scripts/host is.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; export OPT=-Os ARCH=arm64; . "$here/../../../../bench/common.sh"; "$bench/unity.sh" >&2; "$bench/arm64.sh" >&2
root="$here/../../../.."; dll="$(mktemp -d "$BENCH/build/dll.XXXX")"; core="$(cd "$2" && pwd)"; host="$(cd "$3" && pwd)/samples/scripts/host"
csc "$dll" -target:library "-define:${4:-NONE}" "-out:$dll/PocketWasm.dll" $(find "$core/src/PocketWasm" -maxdepth 1 -name '*.cs')
{ echo "-define:${4:-NONE};TRIAL"; echo "-main:Small"; printf '%s\n' "$here/Game.cs" "$root/unity/Components/WasmFile.cs" "$root/unity/Trial/StandIn.cs" "$root/unity/Check/UnityStub.cs" "$root"/tools/scripts/csharp/{Script,JzScript,Utf8}.cs "$host"/{EventHost,EventViews,EventBlocks,EventOutside,EventStage,EventOrder,UnityGame,UnityEvents}.cs; } > "$dll/main.rsp"
for level in Minimal Experimental; do read -r code metadata zipped more <<< "$(size_of "$(il2cpp saves "$dll" "@$dll/main.rsp" $level)")"; echo "$1, $level: $((zipped + more)), metadata $more of it"; done
