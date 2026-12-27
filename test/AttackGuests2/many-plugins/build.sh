#!/usr/bin/env bash
# build.sh PROGRAM.dll OUT WORK: the five plugins for OUT, with the .wit files that the program writes. WORK: a new folder. The engines for scripts have to be in OUT already. Needs Java for Kotlin, whose compiler test/Languages/run.sh kotlin brings.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; core="$here/../../.."; program="$1" out="$2" work="$3"; . "$core/plugins/guests/tools.sh"
dotnet "$program" files "$work"
# A plugin that takes two classes wants a world of its own, which imports both. The page does not say so.
for one in shop race; do mkdir -p "$work/$one/wit/deps"; cp "$work/game.wit" "$work/$one.wit" "$work/$one/wit/deps/"; printf 'package my:%s;\nworld %s {\n    import guest:game/game;\n    import guest:%s/%s;\n}\n' $one $one $one $one > "$work/$one/wit/world.wit"; done
"$WIT_BINDGEN" c "$work/shop/wit" -w shop --out-dir "$work/shop" > "$work/c.txt" 2>&1 || { cat "$work/c.txt"; exit 1; }
"$WASI/bin/clang" --target=wasm32-wasip1 -mexec-model=reactor -Os -s -Wl,--export=__stack_pointer -I "$work/shop" "$here/c/shop.c" "$work/shop/shop.c" "$work/shop/shop_component_type.o" -o "$out/shop.wasm"
cp -r "$here/rust/Cargo.toml" "$here/rust/src" "$work/race/"
RUSTFLAGS="-C link-arg=--export=__stack_pointer" CARGO_TARGET_DIR="$(dirname "$out")/rust/target-race" cargo build --quiet --release --target wasm32-unknown-unknown --manifest-path "$work/race/Cargo.toml"
cp "$(dirname "$out")/rust/target-race/wasm32-unknown-unknown/release/race.wasm" "$out/"
if [ ! -f "$out/garden.wasm" ] || [ "$here/garden.kt" -nt "$out/garden.wasm" ]; then
  kotlin="$tools/tools/kotlin/node_modules/kotlin-compiler/bin/kotlinc-wasm"; [ -x "$kotlin" ] || "$core/test/Languages/run.sh" kotlin > "$work/kotlin.txt" 2>&1 || { tail -5 "$work/kotlin.txt"; exit 1; }
  mkdir "$work/garden"; cp "$here/garden.kt" "$work/garden/"; cp "$tools/tools/kotlin-library/kotlin-library" "$work/garden/stdlib.klib"
  (cd "$work/garden"; compile=("$kotlin" -Xwasm-target=wasm-wasi -libraries stdlib.klib -ir-output-name garden)
    "${compile[@]}" -ir-output-dir library garden.kt; "${compile[@]}" -Xir-produce-js -Xinclude=library/garden.klib -Xir-dce -ir-output-dir module) > "$work/kotlin.txt" 2>&1 || { tail -5 "$work/kotlin.txt"; exit 1; }
  "$core/tools/lower/build.sh" "$work/lower"; node "$work/lower/lower.mjs" "$work/garden/module/garden.wasm" "$out/garden.wasm" > "$work/lower.txt"
fi
