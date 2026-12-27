#!/usr/bin/env bash
# run.sh: the files of npm that need atomic instructions, on the core and in V8 (Node 24), with the same stand-ins for what they import. FOUR=1: TensorFlow with four threads too, which none of them starts: V8 then hangs.
# SMALL=1: all of them once more behind tools/lower, on a core with neither atomic instructions nor the other parts that it replaces.
# fetch.py brings the files, 1.6 GB of packages of which it keeps 0.5 GB. CORE: the project.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; cache="${CACHE:-$HOME/.cache/npm-threads}"; core="${CORE:-$(cd "$here/../../../.." && pwd)}"; node="${NODE:-/opt/node24/bin/node}"
[ -f "$cache/needs.txt" ] || python3 "$here/fetch.py"
build() { dotnet build "$here" -c Release -v q -nologo -clp:NoSummary "-p:Ticks=\"$1\"" "-p:Core=$core" "-p:BaseIntermediateOutputPath=$cache/obj-$2/" -o "$cache/$2" > "$cache/build.txt" || { grep -m 5 error "$cache/build.txt"; exit 1; }; }
# Those with exceptions from before 3.0 too go through Binaryen first. OPT: its wasm-opt, which test/Languages/run.sh downloads.
opt="${OPT:-$(find "${TESTS:-$HOME/.cache/csharp-wasm-core-tests}/languages/tools/binaryen" -path '*/bin/wasm-opt' | tail -1)}"; mkdir -p "$cache/translated"
grep -P '^threads\+old' "$cache/needs.txt" | while IFS=$'\t' read -r _ package file _; do
  name="${package//\//_}_${file//\//_}"; [ -f "$cache/translated/$name" ] || "$opt" -all --disable-compact-imports --translate-to-exnref "$cache/files/$name" -o "$cache/translated/$name"
done
# Each file in a program of its own: some take a gigabyte.
compare() { # FOLDER WHAT [FOLDER OF OUR FILES, PROGRAM]
  for f in "$cache/${3:-$1}"/*; do timeout 300 dotnet "$cache/${4:-bin}/threads.dll" "$f" || true; done > "$cache/$1-ours.txt" 2> "$cache/$1-ours-errors.txt"
  [ -n "${3:-}" ] || for f in "$cache/$1"/*; do timeout 100 "$node" --experimental-wasm-type-reflection --experimental-wasm-exnref "$here/v8.js" "$f" || true; done > "$cache/$1-v8.txt" 2> "$cache/$1-v8-errors.txt"
  echo "$2: $(wc -l < "$cache/$1-ours.txt") files, the core takes $(grep -vc REFUSED "$cache/$1-ours.txt"), and $(grep -v REFUSED "$cache/$1-ours.txt" | grep -Fxc -f "$cache/$1-v8.txt") of them do what they do in V8"
  grep -v REFUSED "$cache/$1-ours.txt" | grep -Fxv -f "$cache/$1-v8.txt" | cut -c1-300 || true
}
if [ -z "${SMALL:-}" ]; then build WASM_ATOMICS bin; compare files "as they are"; compare translated "translated"; exit; fi
build "WASM_LOWERED;WASM_NO_SIMD;WASM_NO_RELAXED_SIMD;WASM_NO_EXCEPTIONS;WASM_NO_TAIL_CALLS;WASM_NO_FUNCTION_REFERENCES;WASM_NO_GC;WASM_NO_MEMORIES" small
cargo build -q --release --locked --target-dir "$cache/lower" --manifest-path "$core/tools/lower/Cargo.toml"
for one in files translated; do
  mkdir -p "$cache/small-$one"; for f in "$cache/$one"/*; do "$cache/lower/release/lower" "$f" "$cache/small-$one/${f##*/}" || echo "not translated: ${f##*/}"; done
  compare "$one" "$one, for a small app" "small-$one" small
done
