#!/usr/bin/env bash
# run.sh: the files of npm that need atomic instructions, on the core and in V8 (Node 24), with the same stand-ins for what they import. FOUR=1: TensorFlow with four threads too, which none of them starts: V8 then hangs.
# fetch.py brings the files, 1.6 GB of packages of which it keeps 0.5 GB. CORE: the project.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; cache="${CACHE:-$HOME/.cache/npm-threads}"; core="${CORE:-$(cd "$here/../../../.." && pwd)}"; node="${NODE:-/opt/node24/bin/node}"
[ -f "$cache/needs.txt" ] || python3 "$here/fetch.py"
dotnet build "$here" -c Release -v q -nologo -clp:NoSummary "-p:Core=$core" "-p:BaseIntermediateOutputPath=$cache/obj/" -o "$cache/bin" > "$cache/build.txt" || { grep -m 5 error "$cache/build.txt"; exit 1; }
# Those with exceptions from before 3.0 too go through Binaryen first. OPT: its wasm-opt, which test/Languages/run.sh downloads.
opt="${OPT:-$(find "${TESTS:-$HOME/.cache/csharp-wasm-core-tests}/languages/tools/binaryen" -path '*/bin/wasm-opt' | tail -1)}"; mkdir -p "$cache/translated"
grep -P '^threads\+old' "$cache/needs.txt" | while IFS=$'\t' read -r _ package file _; do
  name="${package//\//_}_${file//\//_}"; [ -f "$cache/translated/$name" ] || "$opt" -all --disable-compact-imports --translate-to-exnref "$cache/files/$name" -o "$cache/translated/$name"
done
# Each file in a program of its own: some take a gigabyte.
compare() { # FOLDER WHAT
  for f in "$cache/$1"/*; do timeout 300 dotnet "$cache/bin/threads.dll" "$f" || true; done > "$cache/$1-ours.txt" 2> "$cache/$1-ours-errors.txt"
  for f in "$cache/$1"/*; do timeout 100 "$node" --experimental-wasm-type-reflection --experimental-wasm-exnref "$here/v8.js" "$f" || true; done > "$cache/$1-v8.txt" 2> "$cache/$1-v8-errors.txt"
  echo "$2: $(wc -l < "$cache/$1-ours.txt") files, the core takes $(grep -vc REFUSED "$cache/$1-ours.txt"), and $(grep -v REFUSED "$cache/$1-ours.txt" | grep -Fxc -f "$cache/$1-v8.txt") of them do what they do in V8"
  grep -v REFUSED "$cache/$1-ours.txt" | grep -Fxv -f "$cache/$1-v8.txt" | cut -c1-300 || true
}
compare files "as they are"; compare translated "translated"
