;; Components that run and ask for much. Each ends in a trap, on the fuel and in the memory of a store.

;; handles without end
(component definition $Handles
  (type $R (resource (rep i32)))
  (core func $new (canon resource.new $R))
  (core func $set (canon waitable-set.new))
  (type $S (stream u8))
  (core func $stream (canon stream.new $S))
  (core module $M
    (import "" "new" (func $new (param i32) (result i32)))
    (import "" "set" (func $set (result i32)))
    (import "" "stream" (func $stream (result i64)))
    (func (export "resources") (loop $l (drop (call $new (i32.const 1))) (br $l)))
    (func (export "sets") (loop $l (drop (call $set)) (br $l)))
    (func (export "streams") (loop $l (drop (call $stream)) (br $l))))
  (core instance $m (instantiate $M (with "" (instance (export "new" (func $new)) (export "set" (func $set)) (export "stream" (func $stream))))))
  (func (export "resources") (canon lift (core func $m "resources")))
  (func (export "sets") (canon lift (core func $m "sets")))
  (func (export "streams") (canon lift (core func $m "streams"))))
(component instance $i $Handles)
(assert_trap (invoke "resources") "out of fuel")
(component instance $i $Handles)
(assert_trap (invoke "sets") "out of fuel")
(component instance $i $Handles)
(assert_trap (invoke "streams") "too much memory: handles")

;; a callback that never has enough, and a thread that always lets others go first
(component definition $Yields
  (core func $yield (canon thread.yield))
  (core module $M
    (import "" "yield" (func $yield (result i32)))
    (func (export "a") (result i32) (i32.const 1))
    (func (export "cb") (param i32 i32 i32) (result i32) (i32.const 1))
    (func (export "b") (loop $l (drop (call $yield)) (br $l))))
  (core instance $m (instantiate $M (with "" (instance (export "yield" (func $yield))))))
  (func (export "a") async (canon lift (core func $m "a") async (callback (core func $m "cb"))))
  (func (export "b") async (canon lift (core func $m "b"))))
(component instance $i $Yields)
(assert_trap (invoke "a") "out of fuel")
(component instance $i $Yields)
(assert_trap (invoke "b") "out of fuel")

;; two components that call each other without end: nothing of it is on the stack of the thread
(component definition $Each
  (core module $Table (table (export "t") 1 funcref) (type $f (func)) (func (export "f") (call_indirect (type $f) (i32.const 0))))
  (core instance $t (instantiate $Table))
  (func $back (canon lift (core func $t "f")))
  (component $C
    (import "back" (func $back))
    (core func $back' (canon lower (func $back)))
    (core module $M (import "" "back" (func $back)) (func (export "go") (call $back)))
    (core instance $m (instantiate $M (with "" (instance (export "back" (func $back'))))))
    (func (export "go") (canon lift (core func $m "go"))))
  (instance $c (instantiate $C (with "back" (func $back))))
  (core func $go (canon lower (func $c "go")))
  (core module $Fill (import "" "t" (table 1 funcref)) (import "" "go" (func $go)) (elem (i32.const 0) func $go))
  (core instance (instantiate $Fill (with "" (instance (export "t" (table $t "t")) (export "go" (func $go))))))
  (func (export "run") (alias export $c "go")))
(component instance $i $Each)
(assert_trap (invoke "run") "too much memory")

;; 64 KB in which 8,000 lists are the same list of 8,000 lists, which are the same text of 60,000 letters
(component definition $Lists
  (type $L (list (list string)))
  (component $To
    (import "l" (type $L' (eq $L)))
    (core module $M (memory (export "m") 1) (func (export "realloc") (param i32 i32 i32 i32) (result i32) (i32.const 0)) (func (export "f") (param i32 i32)))
    (core instance $m (instantiate $M))
    (func (export "f") (param "l" $L') (canon lift (core func $m "f") (memory (core memory $m "m")) (realloc (core func $m "realloc")))))
  (instance $to (instantiate $To (with "l" (type $L))))
  (core module $Mem (memory (export "m") 1))
  (core instance $mem (instantiate $Mem))
  (core func $f (canon lower (func $to "f") (memory (core memory $mem "m"))))
  (core module $M
    (import "" "m" (memory 1))
    (import "" "f" (func $f (param i32 i32)))
    (func (export "run")
      (local $i i32)
      (loop $l
        (i32.store (i32.mul (local.get $i) (i32.const 8)) (i32.const 0))
        (i32.store offset=4 (i32.mul (local.get $i) (i32.const 8)) (i32.const 8000))
        (br_if $l (i32.lt_u (local.tee $i (i32.add (local.get $i) (i32.const 1))) (i32.const 8000))))
      (call $f (i32.const 0) (i32.const 8000))))
  (core instance $m (instantiate $M (with "" (instance (export "m" (memory $mem "m")) (export "f" (func $f))))))
  (func (export "run") (canon lift (core func $m "run"))))
(component instance $i $Lists)
(assert_trap (invoke "run") "too much memory: values of a component")

;; memory that never comes, and a function behind it that never ends
(component definition $Realloc
  (core module $M (memory (export "m") 1) (func (export "realloc") (param i32 i32 i32 i32) (result i32) (loop $l (br $l)) (i32.const 0)) (func (export "f") (param i32 i32) (result i32) (i32.const 0)) (func (export "post") (param i32) (loop $l (br $l))) (func (export "g") (result i32) (i32.const 7)))
  (core instance $m (instantiate $M))
  (func (export "f") (param "s" string) (result u32) (canon lift (core func $m "f") (memory (core memory $m "m")) (realloc (core func $m "realloc"))))
  (func (export "g") (result u32) (canon lift (core func $m "g") (post-return (core func $m "post")))))
(component instance $i $Realloc)
(assert_trap (invoke "f" (str.const "x")) "out of fuel")
(component instance $i $Realloc)
(assert_trap (invoke "g") "out of fuel")

;; threads without end
(component definition $Threads
  (core module $T (table (export "t") 1 funcref) (func $f (param i32)) (elem (i32.const 0) func $f))
  (core instance $t (instantiate $T))
  (core type $start (func (param i32)))
  (alias core export $t "t" (core table $table))
  (core func $new (canon thread.new-indirect $start (core table $table)))
  (core module $M (import "" "new" (func $new (param i32 i32) (result i32))) (func (export "run") (loop $l (drop (call $new (i32.const 0) (i32.const 0))) (br $l))))
  (core instance $m (instantiate $M (with "" (instance (export "new" (func $new))))))
  (func (export "run") (canon lift (core func $m "run"))))
(component instance $i $Threads)
(assert_trap (invoke "run") "too much memory")

;; an exception that leaves a component is an error of it, and nobody outside can catch it
(component
  (core module $T (tag (export "t")))
  (core instance $t (instantiate $T))
  (component $C
    (core module $M (tag $t) (func (export "f") (throw $t)))
    (core instance $m (instantiate $M))
    (func (export "f") (canon lift (core func $m "f"))))
  (instance $c (instantiate $C))
  (core func $f (canon lower (func $c "f")))
  (core module $M (import "" "f" (func $f)) (func (export "run") (result i32) (block $b (try_table (catch_all $b) (call $f)) (return (i32.const 1))) (i32.const 2)))
  (core instance $m (instantiate $M (with "" (instance (export "f" (func $f))))))
  (func (export "run") (result u32) (canon lift (core func $m "run"))))
(assert_trap (invoke "run") "exception")

;; a text in a future needs no memory where only the future crosses
(component definition
  (import "f" (func $f (param "s" (stream string)) (result (future (result (error string))))))
  (core func (canon lower (func $f))))

;; a loop without end
(component
  (core module $M (func (export "run") (loop $l (br $l))))
  (core instance $m (instantiate $M))
  (func (export "run") (canon lift (core func $m "run"))))
(assert_trap (invoke "run") "out of fuel")

;; an argument twice, in two ways to write it
(assert_invalid
  (component
    (component $C)
    (instance $e)
    (instance (instantiate $C (with "a-b" (instance $e)) (with "a-B" (instance $e)))))
  "conflicts with previous")
