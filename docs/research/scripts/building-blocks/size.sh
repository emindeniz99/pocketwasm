#!/usr/bin/env bash
# size.sh [COMMIT]: what each file of the building blocks for events adds to a game, zipped, as code of Unity's il2cpp, one after the other. COMMIT has the host of version 1. bench/size.sh says what it needs. Twenty minutes the first time.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; old="${1:-39e73100d}"; . "$here/../../../../bench/common.sh"; "$bench/unity.sh" >&2; host="$project/samples/scripts/host"
measure() { # NAME, files of the host, symbols
  local dll; dll="$(mktemp -d "$BENCH/build/dll.XXXX")"
  # shellcheck disable=SC2086 # one argument for each file
  csc "$dll" -target:library "-out:$dll/PocketWasm.dll" "$project"/src/PocketWasm/*.cs "$project"/tools/scripts/csharp/{Script,JzScript,Utf8}.cs $2
  { echo "-define:NONE$3"; echo "$here/Game.cs"; } > "$dll/main.rsp"
  size_of "$(il2cpp blocks "$dll" "@$dll/main.rsp" "$level")"
}
before="$(mktemp -d "$BENCH/build/old.XXXX")"; git -C "$project" show "$old:./samples/scripts/host/EventHost.cs" > "$before/EventHost.cs"
sizes=(); for LEVEL in Minimal High; do level=$LEVEL; [ $LEVEL = Minimal ] || level=Experimental
  for OPT in -Os -O3; do export OPT; row="$LEVEL, \`$OPT\`"
    read -r _ _ p m <<< "$(measure one "$before/EventHost.cs" "")"; last=$((p + m)); first=$last; files="$host/EventHost.cs"
    for more in "" Views Blocks Outside Stage; do
      [ -z "$more" ] || files="$files $host/Event$more.cs"
      read -r _ _ p m <<< "$(measure "with$more" "$files" "")"; row="$row | $(awk "BEGIN { printf \"%.1f\", ($p + $m - $last) / 1000 }")"; last=$((p + m))
    done
    sizes+=("| $row | $(awk "BEGIN { printf \"%.1f\", ($last - $first) / 1000 }") |")
  done
done
echo "| KB more than version 1 | EventHost | EventViews | EventBlocks | EventOutside | EventStage | all |"; echo "|---|---:|---:|---:|---:|---:|---:|"; printf '%s\n' "${sizes[@]}"
