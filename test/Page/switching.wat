;; With TICKS=WASM_SWITCHING.
(module
  (type $f (func)) (type $c (cont $f))
  (func $nothing) (elem declare func $nothing)
  (func (export "endless continuations") (loop (drop (cont.new $c (ref.func $nothing))) (br 0))))
