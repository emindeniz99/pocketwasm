#!/usr/bin/env bash
# run.sh: the files of npm that need atomic instructions, on the core and in V8 (Node 24), with the same stand-ins for what they import. FOUR=1: TensorFlow with four threads too, which none of them starts: V8 then hangs.
# fetch.py brings the files, 1.6 GB of packages of which it keeps 0.5 GB. CORE: the project.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; cache="${CACHE:-$HOME/.cache/npm-threads}"; core="${CORE:-$(cd "$here/../../../.." && pwd)}"; node="${NODE:-/opt/node24/bin/node}"
[ -f "$cache/needs.txt" ] || python3 "$here/fetch.py"
dotnet build "$here" -c Release -v q -nologo -clp:NoSummary "-p:Core=$core" "-p:BaseIntermediateOutputPath=$cache/obj/" -o "$cache/bin" > "$cache/build.txt" || { grep -m 5 error "$cache/build.txt"; exit 1; }
# Each file in a program of its own: some take a gigabyte.
for f in "$cache"/files/*; do timeout 300 dotnet "$cache/bin/threads.dll" "$f" || true; done > "$cache/ours.txt" 2> "$cache/ours-errors.txt"
for f in "$cache"/files/*; do timeout 300 "$node" --experimental-wasm-type-reflection "$here/v8.js" "$f" || true; done > "$cache/v8.txt" 2> "$cache/v8-errors.txt"
echo "$(wc -l < "$cache/ours.txt") files, the core takes $(grep -vc REFUSED "$cache/ours.txt"), and $(grep -v REFUSED "$cache/ours.txt" | grep -Fxc -f "$cache/v8.txt") of them do what they do in V8"
grep -v REFUSED "$cache/ours.txt" | grep -Fxv -f "$cache/v8.txt" || true
