#!/usr/bin/env bash
# shapes.sh FOLDER WASM-TOOLS: plugins that take or give one function, each made with an interface that is that of the test or has one change in it. The name says what the game has to say: good, or bad and the type that it has to name. Shapes.cs starts them.
set -euo pipefail
out="$1"; tools="$2"; wit="$(cd "$(dirname "$0")" && pwd)/expected"; mkdir -p "$out"
make() { # NAME INTERFACE FUNCTION PARAMETERS:RESULT [SED]: a module that imports the function, or exports it when the interface is echo. A call that never runs keeps the import, for a component leaves out what nobody uses
  local at="guest:$2/$2" takes="(param ${4%:*}) (result ${4#*:})"; takes="${takes%(result )}"
  if [ "$2" = echo ]; then echo "(module (memory (export \"memory\") 1) (func (export \"cabi_realloc\") (param i32 i32 i32 i32) (result i32) i32.const 1024) (func (export \"$at#$3\") $takes unreachable))"; else echo "(module (import \"$at\" \"$3\" (func \$it $takes)) (memory (export \"memory\") 1) (func (export \"cabi_realloc\") (param i32 i32 i32 i32) (result i32) i32.const 1024) (func \$start return call \$it unreachable) (start \$start))"; fi > "$out/one.wat"
  "$tools" parse "$out/one.wat" -o "$out/$1.wasm"; [ "${5:-}" != none ] || return 0
  sed -E "${5:-}" "$wit/$2.wit" > "$out/one.wit"; [ -z "${5:-}" ] || ! cmp -s "$out/one.wit" "$wit/$2.wit" || { echo "shapes.sh: $1 changes nothing" >&2; exit 1; }
  "$tools" component embed "$out/one.wit" "$out/$1.wasm" -o "$out/$1.wasm"
}
last="i32:"; other='s/^        who: foe,$/        count: s32,/; s/^        points: s32,$/        who: foe,/; s/^        count: s32,$/        points: s32,/'
make good-same scene last "$last"
make bad-blow-order scene last "$last" "$other"
make good-order-unused scene take i32: "$other"
make good-order-unsaid scene last "$last" none
make bad-blow-more scene last "$last" 's/^        points: s32,$/&\n        count: s32,/'
make bad-thing-value-less kinds things "i32 i32 i32:" '/^        large: s64,$/d'
make bad-blow-type scene last "$last" 's/^        points: s32,$/        points: u32,/'
make bad-blow-name scene last "$last" 's/^        points: s32,$/        hits: s32,/'
make bad-blow-lent scene last "$last" 's/^        who: foe,$/        who: option<string>,/'
make good-enum kinds rarity i32:i32
make bad-rarity-value-order kinds rarity i32:i32 's/^        common,$/        one,/; s/^        rare,$/        common,/; s/^        one,$/        rare,/'
make good-enum-fewer kinds rarity i32:i32 '/^        very-rare,$/d'
make bad-rarity-value-more kinds rarity i32:i32 's/^        very-rare,$/&\n        rarest,/'
make bad-point-value-inside kinds things "i32 i32 i32:" 's/^        y: f32,$/        z: f32,/'
make good-other-name kinds rarity i32:i32 's/rarity-value/rarity-kind/g'
make bad-rarity-kind-other-name kinds rarity i32:i32 's/rarity-value/rarity-kind/g; s/^        very-rare,$/        rarest,/'
make good-offers echo point "f32 f32:i32"
make bad-point-value-offers echo point "f32 f32:i32" 's/^        x: f32,$/        w: f32,/'
make good-offers-unused echo price f64:f64 's/^        x: f32,$/        w: f32,/'
# A function of a later app with a struct of its own: this app has neither, and the plugin asks. The struct is no reason not to start.
sed 's/^interface scene {$/&\n    record news { text: string, day: s32 }\n    newest: func() -> news;\n    HAS-newest: func() -> bool;/' "$wit/scene.wit" > "$out/one.wit"
echo '(module (import "guest:scene/scene" "HAS-newest" (func $has (result i32))) (import "guest:scene/scene" "newest" (func $newest (param i32))) (memory (export "memory") 1) (func (export "cabi_realloc") (param i32 i32 i32 i32) (result i32) i32.const 1024) (func $start call $has if unreachable end return i32.const 0 call $newest) (start $start))' > "$out/one.wat"
"$tools" parse "$out/one.wat" -o "$out/good-asked.wasm"; "$tools" component embed "$out/one.wit" "$out/good-asked.wasm" -o "$out/good-asked.wasm"; grep -q news "$out/good-asked.wasm"
rm "$out/one.wat" "$out/one.wit"
