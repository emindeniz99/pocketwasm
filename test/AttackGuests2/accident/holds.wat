;; A plugin that keeps a hero, as one in C or Rust does: the number of it stands in its memory, and so in its saved state.
(module
  (import "guest:game/game" "find" (func $find (result i32)))
  (import "guest:game/game" "[method]hero.hp" (func $hp (param i32) (result i32)))
  (memory (export "memory") 1)
  (func (export "keep") (i32.store (i32.const 8) (call $find)))
  (func (export "uses") (result i32) (call $hp (i32.load (i32.const 8))))
  (func (export "meets") (result i32) (call $find)))
