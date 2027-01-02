#!/usr/bin/env bash
# run.sh: the functions of src/PocketWasm/Sockets.cs, one by one and with any numbers, and a Rust program that uses the connections of its standard library, with plugins/components/sockets3.wasm: by the loader for components, and as the one module that the converter makes. The server is in the test itself. Then one that does everything in any order, over a network in the test whose clock it moves. FILL=1: only makes the files, and prints their folder.
# Needs clang with lld, wasm-tools, and for the Rust program rustc with the target wasm32-wasip3. What cannot be built is NOT TRIED. The official tests of wasi:sockets are in test/ComponentPrograms.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; cache="${TESTS:-$HOME/.cache/pocketwasm-tests}"; mkdir -p "$cache"; out="$(mktemp -d "$cache/sockets.XXXX")"
for one in wasi2 wasi3 sockets3; do "$here/../../plugins/components/build.sh" $one "$out/$one.wasm"; done
wasm-tools parse "$here/door.wat" -o "$out/door.wasm"
for one in talks any; do rustc --edition 2021 -O --target wasm32-wasip3 "$here/programs/$one.rs" -o "$out/$one.wasm" 2> "$out/rust.txt" || { rm -f "$out/$one.wasm"; echo "NOT TRIED rust:"; tail -5 "$out/rust.txt" | cut -c1-300; }; done
[ -z "${FILL:-}" ] || { echo "$out"; exit 0; }
code=0
for way in WASM_COMPONENTS WASM_CONVERTED; do
  WASM_OBJ="$out/obj-$way" dotnet build "$here" -c Release -v q -nologo -clp:NoSummary -p:Way=$way -o "$out/$way" > "$out/build.txt" || { grep -m 10 error "$out/build.txt" | sort -u; exit 1; }
  APP="dotnet $out/$way/sockets.dll" ONLY="$([ $way = WASM_COMPONENTS ] || echo programs)" "$here/each.sh" "$out" || code=1
done
exit $code
