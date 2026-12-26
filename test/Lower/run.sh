#!/usr/bin/env bash
# run.sh [official|random|objects|damaged|where|programs]...: modules that tools/lower has translated, on a core that has none of the parts of 3.0. Without arguments all.
#   official: the tests of 3.0 and of three proposals. known.txt says which may fail, and why. random: modules of test/Random, against V8. objects: what a game can do to the collector (Program.cs). damaged: the tool says no and does not crash.
#   where: a trap leads back to the module before. programs: those of test/Languages that need objects, when they were built.
# COUNT: how many random modules of each kind, SEED. Planted faults: faults.py.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; "$here/../needs.sh" cargo; cache="${TESTS:-$HOME/.cache/csharp-wasm-core-tests}"; mkdir -p "$cache/lower"; count="${COUNT:-500}"; seed="${SEED:-1}"
command -v wasm-tools > /dev/null || export PATH="$PATH:$HOME/.cache/tools/cargo/bin"
cargo build -q --release --locked --target-dir "$cache/lower/tool" --manifest-path "$here/../../tools/lower/Cargo.toml"; lower="$cache/lower/tool/release/lower"
out="$(mktemp -d "$cache/lower/run.XXXX")"; ticks="WASM_LOWERED;WASM_NO_SIMD;WASM_NO_RELAXED_SIMD;WASM_NO_EXCEPTIONS;WASM_NO_TAIL_CALLS;WASM_NO_FUNCTION_REFERENCES;WASM_NO_GC;WASM_NO_MEMORIES"
program() { dotnet build "$here/../$1" -c Release -v q -nologo -clp:NoSummary "-p:Ticks=\"$ticks\"" -o "$out/$1" > "$out/build.txt" || { grep -m 10 error "$out/build.txt" | sort -u; exit 1; }; }
code=0
official() {
  program Spec
  for version in 3.0 wide-arithmetic custom-page-sizes compact-import-section; do
    python3 "$here/../Spec/prepare.py" "$version"
    python3 "$here/prepare.py" "$lower" "$cache/tests-$version" "$out/lowered-$version" > "$out/$version.txt" || { cat "$out/$version.txt"; code=1; }
    dotnet "$out/Spec/spec.dll" "$out/lowered-$version" -lowered -known "$here/known.txt" || code=1
  done
}
random() {
  program Random
  local k=0
  for one in "objects.js||1" "objects.js|simd exceptions|1" "make.js||1" "make.js|simd tail exceptions memories|1" "make.js|exceptions|1" "make.js|tail|1" "make.js|simd operations|0"; do
    IFS="|" read -r script parts many <<< "$one"; k=$((k + 1))
    node --experimental-wasm-exnref "$here/../Random/$script" $((seed * 1000 + 700 + k)) $((many ? count : 60)) "$parts" > "$out/$k.txt"
    python3 "$here/modules.py" "$lower" "$out/$k.txt" > "$out/$k-lowered.txt"; dotnet "$out/Random/random.dll" "$out/$k-lowered.txt" "" -lowered || code=1
  done
}
objects() {
  program Lower
  wasm-tools parse "$here/objects.wat" -o "$out/objects.wasm"; "$lower" "$out/objects.wasm" "$out/objects-lowered.wasm"
  dotnet "$out/Lower/lower.dll" "$out/objects-lowered.wasm" || code=1
  # The same on a core that has objects of its own.
  ticks=WASM_LOWERED program Lower; dotnet "$out/Lower/lower.dll" "$out/objects-lowered.wasm" || code=1
}
damaged() {
  node --experimental-wasm-exnref "$here/../Random/objects.js" $((seed * 1000 + 800)) $((count * 4)) "simd exceptions damage" > "$out/damaged.txt"
  node --experimental-wasm-exnref "$here/../Random/make.js" $((seed * 1000 + 801)) $((count * 4)) "simd tail exceptions damage" > "$out/damaged2.txt"
  python3 "$here/damaged.py" "$lower" "$out/damaged.txt" "$out/damaged2.txt" || code=1
}
where() { node "$here/where.mjs" "$lower" || code=1; }
programs() {
  local from="$cache/languages/out"
  program Languages
  for one in kotlin ocaml; do
    [ -f "$from/$one.wasm" ] || { echo "NOT TRIED: $one: test/Languages/run.sh $one builds it"; continue; }
    "$lower" "$from/$one.wasm" "$out/$one.wasm"; dotnet "$out/Languages/languages.dll" run wasi "$out/$one.wasm" "$here/../Languages/programs/words.txt" || code=1
  done
}
[ $# -gt 0 ] || set -- official random objects damaged where programs
for part in "$@"; do "$part"; done
exit $code
