#!/usr/bin/env bash
# versions.sh FOLDER MODULES LIBRARY GENERATOR: builds the next versions of a game, saves an engine with the first one, and lets each go on from it. FOLDER/said has a file for each version and engine.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; out="$1"; modules="$2"; export out modules; mkdir -p "$out/said"
python3 "$here/versions.py" "$out/apps" "$3" "$4" > "$out/names.txt"
one() { dotnet build "$out/apps/$1" -c Release -v q -nologo -clp:NoSummary -m:1 -nodeReuse:false -o "$out/bin/$1" > "$out/$1.txt" || { grep -m 3 "error" "$out/$1.txt"; exit 1; }; }; export -f one
xargs -a "$out/names.txt" -P 4 -I{} bash -c 'one {}'
go() { mkdir -p "$out/work/$1-$2"; cp "$out/$2/"* "$out/work/$1-$2/"; dotnet "$out/bin/$1/app.dll" go "$modules/$2.wasm" "$out/work/$1-$2/state" "$out/work/$1-$2/start" > "$out/said/$1-$2" 2>&1; }; export -f go
for e in quickjs lua; do mkdir -p "$out/$e"; dotnet "$out/bin/same/app.dll" save "$modules/$e.wasm" "$out/$e/state" "$out/$e/start"; done
for e in quickjs lua; do sed "s/$/ $e/" "$out/names.txt"; done | xargs -P 4 -L1 bash -c 'go $0 $1'
