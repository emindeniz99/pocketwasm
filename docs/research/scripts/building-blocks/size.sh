#!/usr/bin/env bash
# size.sh [COMMIT]: what the building blocks for events add to a game, zipped, as code of Unity's il2cpp. COMMIT has the host of version 1. LEVEL and OPT as in bench/size.sh, which says what it needs. A quarter of an hour the first time.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; old="${1:-39e73100d}"; . "$here/../../../../bench/common.sh"; "$bench/unity.sh" >&2; host="$project/samples/scripts/host"
measure() { # NAME, files of the host, symbols
  local dll; dll="$(mktemp -d "$BENCH/build/dll.XXXX")"
  # shellcheck disable=SC2086 # one argument for each file
  csc "$dll" -target:library "-out:$dll/WasmCore.dll" "$project"/src/WasmCore/*.cs "$project"/tools/scripts/csharp/{Script,JzScript,Utf8}.cs $2
  { echo "-define:NONE$3"; echo "$here/Game.cs"; } > "$dll/main.rsp"
  size_of "$(il2cpp blocks "$dll" "@$dll/main.rsp" "$level")"
}
before="$(mktemp -d "$BENCH/build/old.XXXX")"; git -C "$project" show "$old:./samples/scripts/host/EventHost.cs" > "$before/EventHost.cs"
echo "| Stripping, optimization | version 2, no group used | all six groups |"; echo "|---|---:|---:|"
for LEVEL in Minimal High; do level=$LEVEL; [ $LEVEL = Minimal ] || level=Experimental
  for OPT in -Os -O3; do export OPT
    read -r _ _ p0 m0 <<< "$(measure one "$before/EventHost.cs" "")"
    read -r _ _ p1 m1 <<< "$(measure two "$host/EventHost.cs $host/EventBlocks.cs $host/EventOutside.cs $host/EventStage.cs" "")"
    read -r _ _ p2 m2 <<< "$(measure all "$host/EventHost.cs $host/EventBlocks.cs $host/EventOutside.cs $host/EventStage.cs" ";ALL")"
    echo "| $LEVEL, \`$OPT\` | $(awk "BEGIN { printf \"%.1f\", ($p1 + $m1 - $p0 - $m0) / 1000 }") KB | $(awk "BEGIN { printf \"%.1f\", ($p2 + $m2 - $p0 - $m0) / 1000 }") KB |"
  done
done
