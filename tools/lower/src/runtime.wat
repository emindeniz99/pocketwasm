;; The collector that a module gets which has objects. It marks and sweeps and moves nothing.
;;
;; An object stands at a place A that 8 divides, and a reference to it is A - 1. Null is -1, so that what reads through null reads behind the end of every memory, and that is the trap. A number of 31 bits is itself times two: an even number.
;; An object begins with the number of its type, 0 in a free cell. The type is written last, after the fields, so that nobody follows an object that is not ready.
;; The heap is pages of 16 KB. A page has 256 bytes with a mark for each 8 bytes of it, then cells of one size, or a large object begins there.
;; The game can end everything between two steps, when a call has used up its fuel, and call the module again. So each step leaves the lists whole; at worst a cell is lost until the next collection.
;; The game can also pause a call between two steps and make others meanwhile. So all that is more than a few steps in a row goes through a function of the game that calls it back: "lower.slow". A call inside of a C# function is never paused.
;;
;; From $base on: 28 lists of free cells and one for those of the game's values, which have pages of their own, 128: pages in use from the start, 132: pages taken since the last collection, 136: how many until the next, 140: where to look for free pages, 144: the end of the mark stack, 148: whether it was too small, 152: bytes of the whole memory, 164 and 176: a list of objects each, those that the game holds and those that went out as values of the game: the array or 0, how many of its places are free (at least), where to look for one, 1024: 4 bytes for each page: 0 free, 1 + class, 64 + 256 * pages: a large object begins, 65: it goes on.
;; $types: 8 bytes for each type: bytes of a struct or how far to shift the index of an array, and where its references are: 0 none, 1 all elements, or a place with their number and offsets.
;; The imported globals are numbers that the tool knows.
(module
  (import "lower" "roots" (func $roots (param i32 i32 i32 i32 i32) (result i32)))
  (import "own" "globals" (func $globals))
  (import "lower" "whole" (func $whole (param i32 i32) (result i32)))
  (import "lower" "box" (func $box (param i32) (result externref)))
  (import "lower" "unbox" (func $unbox (param externref) (result i32)))
  (import "own" "base" (global $base i32))
  (import "own" "types" (global $types i32))
  (import "own" "stack" (global $stack i32))
  (import "own" "stack_end" (global $stack_end i32))
  (import "own" "heap" (global $heap i32))
  (import "own" "handles" (table $handles 1 externref))
  (import "own" "memory" (memory 1))

  (func $size (param $class i32) (result i32)
    (if (i32.eq (local.get $class) (i32.const 28)) (then (return (i32.const 16))))
    (if (result i32) (i32.lt_u (local.get $class) (i32.const 8))
      (then (i32.shl (i32.add (local.get $class) (i32.const 1)) (i32.const 3)))
      (else (i32.shl (i32.add (i32.and (local.get $class) (i32.const 3)) (i32.const 5)) (i32.add (i32.shr_u (local.get $class) (i32.const 2)) (i32.const 2))))))

  ;; A cell from the list at this place.
  (func $new (export "new") (param $class i32) (result i32) (local $a i32)
    (loop $again
      (if (local.tee $a (i32.load (local.get $class))) (then
        (i32.store (local.get $class) (i32.load offset=4 (local.get $a)))
        (return (i32.sub (local.get $a) (i32.const 1)))))
      (drop (call $whole (i32.const 0) (local.get $class)))
      (br $again))
    (unreachable))

  ;; An array without its type: its length, and how far to shift that for the bytes.
  (func $array (export "array") (param $length i32) (param $shift i32) (result i32) (local $n i32) (local $e i32) (local $p i32)
    (if (i32.gt_u (local.get $length) (i32.shr_u (i32.const 0x3fffff00) (local.get $shift))) (then (unreachable)))
    (local.set $n (i32.add (i32.shl (local.get $length) (local.get $shift)) (i32.const 7)))
    ;; $n is one less than the bytes with the 8 of the head.
    (local.set $p
      (if (result i32) (i32.lt_u (local.get $n) (i32.const 64))
        (then (call $new (i32.add (global.get $base) (i32.shl (i32.shr_u (local.get $n) (i32.const 3)) (i32.const 2)))))
        (else (if (result i32) (i32.lt_u (local.get $n) (i32.const 2048))
          (then
            (local.set $e (i32.sub (i32.const 29) (i32.clz (local.get $n))))
            (call $new (i32.add (global.get $base) (i32.shl (i32.add (i32.shl (local.get $e) (i32.const 2)) (i32.sub (i32.shr_u (local.get $n) (local.get $e)) (i32.const 12))) (i32.const 2)))))
          (else (call $large (i32.add (local.get $n) (i32.const 1))))))))
    (i32.store offset=5 (local.get $p) (local.get $length))
    (local.get $p))

  ;; Room for $n pages that stand together, as a place. It may collect only before it takes them.
  (func $pages (param $n i32) (result i32) (local $i i32) (local $free i32) (local $top i32) (local $end i32)
    (if (i32.ge_u (i32.add (i32.load offset=132 (global.get $base)) (local.get $n)) (i32.load offset=136 (global.get $base))) (then (call $clean)))
    (i32.store offset=132 (global.get $base) (i32.add (i32.load offset=132 (global.get $base)) (local.get $n)))
    (local.set $top (i32.load offset=128 (global.get $base)))
    (local.set $i (i32.load offset=140 (global.get $base)))
    (block $found
      (loop $next
        (if (i32.lt_u (local.get $i) (local.get $top)) (then
          (local.set $free (select (i32.const 0) (i32.add (local.get $free) (i32.const 1)) (i32.load offset=1024 (i32.add (global.get $base) (i32.shl (local.get $i) (i32.const 2))))))
          (local.set $i (i32.add (local.get $i) (i32.const 1)))
          (br_if $found (i32.eq (local.get $free) (local.get $n)))
          (br $next))))
      ;; None. The heap grows, and uses what is free at its end.
      (local.set $i (i32.add (i32.sub (local.get $top) (local.get $free)) (local.get $n)))
      (if (i32.gt_u (local.get $i) (i32.shr_u (i32.sub (i32.const 0xffff0000) (global.get $heap)) (i32.const 14))) (then (unreachable)))
      (local.set $end (i32.add (global.get $heap) (i32.shl (local.get $i) (i32.const 14))))
      (if (i32.gt_u (local.get $end) (i32.shl (memory.size) (i32.const 16))) (then
        ;; More at once, so that this is rare.
        (if (i32.eq (memory.grow (select (local.tee $free (i32.shr_u (i32.add (i32.sub (local.get $end) (i32.shl (memory.size) (i32.const 16))) (i32.const 0xffff)) (i32.const 16))) (i32.const 16) (i32.gt_u (local.get $free) (i32.const 16)))) (i32.const -1))
          (then (if (i32.eq (memory.grow (local.get $free)) (i32.const -1)) (then (unreachable)))))))
      (i32.store offset=128 (global.get $base) (local.get $i)))
    (local.set $i (i32.sub (local.get $i) (local.get $n)))
    (if (i32.eq (local.get $n) (i32.const 1)) (then (i32.store offset=140 (global.get $base) (i32.add (local.get $i) (i32.const 1)))))
    (local.get $i))

  (func $large (export "large") (param $bytes i32) (result i32) (call $whole (i32.const 1) (local.get $bytes)))

  (func (export "slow") (param $what i32) (param $x i32) (result i32)
    (if (i32.eqz (local.get $what)) (then (call $more (local.get $x)) (return (i32.const 0))))
    (if (i32.eq (local.get $what) (i32.const 1)) (then (return (call $take (local.get $x)))))
    (if (i32.eq (local.get $what) (i32.const 2)) (then (call $place)))
    (if (i32.eq (local.get $what) (i32.const 3)) (then (call $clean)))
    (if (i32.eq (local.get $what) (i32.const 4)) (then (return (call $keep (i32.add (global.get $base) (i32.const 164)) (local.get $x)))))
    (if (i32.eq (local.get $what) (i32.const 5)) (then (call $give (local.get $x))))
    (if (i32.eq (local.get $what) (i32.const 6)) (then (return (call $once (local.get $x)))))
    (i32.const 0))

  (func $take (param $bytes i32) (result i32) (local $n i32) (local $i i32) (local $at i32) (local $a i32)
    (local.set $i (call $pages (local.tee $n (i32.shr_u (i32.add (local.get $bytes) (i32.const 0x40ff)) (i32.const 14)))))
    (local.set $at (i32.add (global.get $base) (i32.shl (local.get $i) (i32.const 2))))
    (local.set $a (i32.add (global.get $heap) (i32.shl (local.get $i) (i32.const 14))))
    (i32.store offset=256 (local.get $a) (i32.const 0))
    (local.set $bytes (local.get $n))
    (block $done (loop $next
      (br_if $done (i32.eqz (local.tee $n (i32.sub (local.get $n) (i32.const 1)))))
      (i32.store offset=1024 (i32.add (local.get $at) (i32.shl (local.get $n) (i32.const 2))) (i32.const 65))
      (br $next)))
    (i32.store offset=1024 (local.get $at) (i32.or (i32.shl (local.get $bytes) (i32.const 8)) (i32.const 64)))
    (i32.add (local.get $a) (i32.const 255)))

  ;; Another page of cells for a class whose list is empty, or a collection that found some.
  (func $more (param $list i32) (local $i i32) (local $a i32) (local $end i32) (local $size i32) (local $next i32)
    (local.set $i (call $pages (i32.const 1)))
    (if (i32.load (local.get $list)) (then
      ;; It is given back.
      (i32.store offset=140 (global.get $base) (select (local.get $i) (i32.load offset=140 (global.get $base)) (i32.lt_u (local.get $i) (i32.load offset=140 (global.get $base)))))
      (return)))
    (local.set $size (call $size (i32.shr_u (i32.sub (local.get $list) (global.get $base)) (i32.const 2))))
    (local.set $a (i32.add (i32.add (global.get $heap) (i32.shl (local.get $i) (i32.const 14))) (i32.const 256)))
    (local.set $end (i32.sub (i32.add (local.get $a) (i32.const 0x3f00)) (local.get $size)))
    (loop $cell
      (local.set $next (i32.add (local.get $a) (local.get $size)))
      (if (i32.gt_u (local.get $next) (local.get $end)) (then (local.set $next (i32.const 0))))
      (i32.store (local.get $a) (i32.const 0))
      (i32.store offset=4 (local.get $a) (local.get $next))
      (br_if $cell (local.tee $a (local.get $next))))
    (i32.store offset=1024 (i32.add (global.get $base) (i32.shl (local.get $i) (i32.const 2))) (i32.add (i32.shr_u (i32.sub (local.get $list) (global.get $base)) (i32.const 2)) (i32.const 1)))
    (i32.store (local.get $list) (i32.add (i32.add (global.get $heap) (i32.shl (local.get $i) (i32.const 14))) (i32.const 256))))

  ;; Where the mark of an object at a place is, and which bit of that byte.
  (func $where (param $a i32) (result i32) (i32.add (i32.and (local.get $a) (i32.const 0xffffc000)) (i32.shr_u (i32.and (local.get $a) (i32.const 0x3fff)) (i32.const 6))))
  (func $bit (param $a i32) (result i32) (i32.shl (i32.const 1) (i32.and (i32.shr_u (local.get $a) (i32.const 3)) (i32.const 7))))

  ;; A reference that may be null or a number.
  (func $mark (export "mark") (param $p i32) (local $byte i32) (local $bit i32) (local $to i32)
    (if (i32.eqz (i32.and (local.get $p) (i32.const 1))) (then (return)))
    (if (i32.eq (local.get $p) (i32.const -1)) (then (return)))
    (local.set $byte (call $where (i32.add (local.get $p) (i32.const 1))))
    (if (i32.and (local.tee $to (i32.load8_u (local.get $byte))) (local.tee $bit (call $bit (i32.add (local.get $p) (i32.const 1))))) (then (return)))
    (i32.store8 (local.get $byte) (i32.or (local.get $to) (local.get $bit)))
    (if (i32.eqz (i32.load offset=4 (i32.add (global.get $types) (i32.shl (i32.load offset=1 (local.get $p)) (i32.const 3))))) (then (return)))
    (if (i32.eq (local.tee $to (i32.load offset=144 (global.get $base))) (global.get $stack_end))
      (then (i32.store offset=148 (global.get $base) (i32.const 1)) (return)))
    (i32.store (local.get $to) (local.get $p))
    (i32.store offset=144 (global.get $base) (i32.add (local.get $to) (i32.const 4))))

  ;; Something that may be a reference, or any other number.
  (func $maybe (export "maybe") (param $p i32) (local $a i32) (local $i i32) (local $size i32)
    (if (i32.ne (i32.and (local.get $p) (i32.const 7)) (i32.const 7)) (then (return)))
    (if (i32.lt_u (local.tee $a (i32.add (local.get $p) (i32.const 1))) (global.get $heap)) (then (return)))
    (if (i32.ge_u (local.tee $i (i32.shr_u (i32.sub (local.get $a) (global.get $heap)) (i32.const 14))) (i32.load offset=128 (global.get $base))) (then (return)))
    (local.set $i (i32.load offset=1024 (i32.add (global.get $base) (i32.shl (local.get $i) (i32.const 2)))))
    (local.set $a (i32.sub (i32.and (local.get $a) (i32.const 0x3fff)) (i32.const 256)))
    (if (i32.or (i32.eqz (local.get $i)) (i32.lt_s (local.get $a) (i32.const 0))) (then (return)))
    (if (i32.lt_u (local.get $i) (i32.const 64))
      (then
        (local.set $size (call $size (i32.sub (local.get $i) (i32.const 1))))
        (if (i32.rem_u (local.get $a) (local.get $size)) (then (return)))
        (if (i32.gt_u (i32.add (local.get $a) (local.get $size)) (i32.const 0x3f00)) (then (return))))
      (else (if (i32.or (local.get $a) (i32.eq (local.get $i) (i32.const 65))) (then (return)))))
    ;; One without a type stays too: a paused call may be filling an array. A free cell that some number means by chance is only not free until the next collection.
    (call $mark (local.get $p)))

  (func $follow (local $p i32) (local $list i32) (local $end i32) (local $to i32)
    (loop $next
      (if (i32.gt_u (local.tee $to (i32.load offset=144 (global.get $base))) (global.get $stack)) (then
        (i32.store offset=144 (global.get $base) (local.tee $to (i32.sub (local.get $to) (i32.const 4))))
        (call $scan (i32.load (local.get $to)))
        (br $next)))))

  ;; Marks what an object refers to.
  (func $scan (param $p i32) (local $list i32) (local $end i32)
    (local.set $list (i32.load offset=4 (i32.add (global.get $types) (i32.shl (i32.load offset=1 (local.get $p)) (i32.const 3)))))
    (if (i32.eqz (local.get $list)) (then (return)))
    (if (i32.eq (local.get $list) (i32.const 1))
      (then
        (local.set $end (i32.add (local.get $p) (i32.shl (i32.load offset=5 (local.get $p)) (i32.const 2))))
        (block $done (loop $element
          (br_if $done (i32.eq (local.get $p) (local.get $end)))
          (call $mark (i32.load offset=9 (local.get $p)))
          (local.set $p (i32.add (local.get $p) (i32.const 4)))
          (br $element)))
        (return)))
    (local.set $end (i32.add (local.get $list) (i32.shl (i32.load (local.get $list)) (i32.const 2))))
    (loop $field
      (local.set $list (i32.add (local.get $list) (i32.const 4)))
      (call $mark (i32.load offset=1 (i32.add (local.get $p) (i32.load (local.get $list)))))
      (br_if $field (i32.lt_u (local.get $list) (local.get $end)))))

  ;; Goes through all pages. $what: 0 takes the marks away, 1 marks once more from those with a mark, when the mark stack was too small, 2 frees the cells without.
  (func $cells (param $what i32) (local $i i32) (local $at i32) (local $kind i32) (local $a i32) (local $end i32) (local $size i32) (local $list i32) (local $had i32) (local $live i32) (local $used i32) (local $values i32) (local $marks i32)
    (block $done (loop $page
      (br_if $done (i32.ge_u (local.get $i) (i32.load offset=128 (global.get $base))))
      (local.set $at (i32.add (global.get $base) (i32.shl (local.get $i) (i32.const 2))))
      (local.set $a (i32.add (global.get $heap) (i32.shl (local.get $i) (i32.const 14))))
      (local.set $i (i32.add (local.get $i) (i32.const 1)))
      (br_if $page (i32.eqz (local.tee $kind (i32.load offset=1024 (local.get $at)))))
      ;; This goes over the pages of a large object. One that is seen is left of a large object that was not ready.
      (if (i32.eq (local.get $kind) (i32.const 65)) (then (i32.store offset=1024 (local.get $at) (i32.const 0)) (br $page)))
      (if (i32.eqz (local.get $what)) (then (memory.fill (local.get $a) (i32.const 0) (i32.const 256))))
      (local.set $live (i32.const 0))
      (local.set $values (i32.eq (local.get $kind) (i32.const 29)))
      (if (i32.lt_u (local.get $kind) (i32.const 64))
        (then
          (local.set $size (call $size (i32.sub (local.get $kind) (i32.const 1))))
          (local.set $list (i32.add (global.get $base) (i32.shl (i32.sub (local.get $kind) (i32.const 1)) (i32.const 2))))
          (local.set $had (i32.load (local.get $list)))
          (local.set $kind (i32.const 1)))
        (else
          (local.set $size (i32.const 0x3f00))
          (local.set $list (i32.const 0))
          (local.set $kind (i32.shr_u (local.get $kind) (i32.const 8)))
          (local.set $i (i32.add (local.get $i) (i32.sub (local.get $kind) (i32.const 1))))))
      (br_if $page (i32.eqz (local.get $what)))
      (block $some
        (br_if $some (local.get $values))
        ;; Most pages of a program that makes many small objects have no mark, and nobody has to look at their cells.
        (local.set $marks (local.get $a))
        (loop $eight
          (br_if $some (i64.ne (i64.load (local.get $marks)) (i64.const 0)))
          (br_if $eight (i32.and (local.tee $marks (i32.add (local.get $marks) (i32.const 8))) (i32.const 255))))
        (if (i32.eq (local.get $what) (i32.const 2)) (then (memory.fill (i32.add (local.get $at) (i32.const 1024)) (i32.const 0) (i32.shl (local.get $kind) (i32.const 2)))))
        (br $page))
      (local.set $end (i32.sub (i32.add (local.get $a) (i32.const 0x4000)) (local.get $size)))
      (local.set $a (i32.add (local.get $a) (i32.const 256)))
      (loop $cell
        (block $next
          ;; $where and $bit, without two calls for each cell.
          (if (i32.and (i32.shr_u (i32.load8_u (i32.add (i32.and (local.get $a) (i32.const 0xffffc000)) (i32.shr_u (i32.and (local.get $a) (i32.const 0x3fff)) (i32.const 6)))) (i32.and (i32.shr_u (local.get $a) (i32.const 3)) (i32.const 7))) (i32.const 1)) (then
            (local.set $live (i32.const 1))
            (if (i32.eq (local.get $what) (i32.const 1)) (then (call $scan (i32.sub (local.get $a) (i32.const 1))) (call $follow)))
            (br $next)))
          (br_if $next (i32.eq (local.get $what) (i32.const 1)))
          ;; One that a call cut off before it had its place has no type yet, and is an ordinary free cell.
          (if (i32.and (local.get $values) (i32.ne (i32.load (local.get $a)) (i32.const 0))) (then (local.set $live (i32.const 1)) (call $drop (local.get $a)) (br $next)))
          (i32.store (local.get $a) (i32.const 0))
          (br_if $next (i32.eqz (local.get $list)))
          (i32.store offset=4 (local.get $a) (i32.load (local.get $list)))
          (i32.store (local.get $list) (local.get $a)))
        (br_if $cell (i32.le_u (local.tee $a (i32.add (local.get $a) (local.get $size))) (local.get $end))))
      (br_if $page (i32.eq (local.get $what) (i32.const 1)))
      (if (local.get $live)
        (then (local.set $used (i32.add (local.get $used) (local.get $kind))))
        (else
          (if (local.get $list) (then (i32.store (local.get $list) (local.get $had))))
          (memory.fill (i32.add (local.get $at) (i32.const 1024)) (i32.const 0) (i32.shl (local.get $kind) (i32.const 2)))))
      (br $page)))
    (if (i32.eq (local.get $what) (i32.const 2)) (then
      (i32.store offset=140 (global.get $base) (i32.const 0))
      ;; Only now, so that one that was cut off comes again soon.
      (i32.store offset=132 (global.get $base) (i32.const 0))
      (i32.store offset=136 (global.get $base) (select (local.get $used) (i32.const 64) (i32.gt_u (local.get $used) (i32.const 64)))))))

  ;; An array that the game wants for a function that takes one: the number of its type, 2 for references and 3 for others, its length and the shift. It is empty: null or 0.
  (func (export "game_array") (param $type i32) (param $length i32) (param $shift i32) (result i32) (local $p i32)
    (local.set $p (call $array (local.get $length) (local.get $shift)))
    (memory.fill (i32.add (local.get $p) (i32.const 9)) (select (i32.const -1) (i32.const 0) (i32.eq (local.get $type) (i32.const 2))) (i32.shl (local.get $length) (local.get $shift)))
    (i32.store offset=1 (local.get $p) (select (i32.const 2) (i32.const 3) (i32.eq (local.get $type) (i32.const 2))))
    (local.get $p))

  (func (export "collect") (drop (call $whole (i32.const 3) (i32.const 0))))

  (func $clean (local $from i32) (local $list i32)
    (i32.store offset=148 (global.get $base) (i32.const 0))
    (call $cells (i32.const 0))
    (i32.store offset=144 (global.get $base) (global.get $stack))
    ;; What the running functions hold: the game's side reads it from the registers of the engine.
    (loop $part
      (local.set $from (call $roots (global.get $heap) (i32.add (global.get $heap) (i32.shl (i32.load offset=128 (global.get $base)) (i32.const 14))) (i32.add (global.get $base) (i32.const 0x101000)) (i32.const 1024) (local.get $from)))
      ;; It cannot. Then nothing is ever freed.
      (if (i32.lt_s (local.get $from) (i32.const 0)) (then (i32.store offset=136 (global.get $base) (i32.const 0x7fffffff)) (return)))
      (local.set $list (i32.add (global.get $base) (i32.const 0x101000)))
      (block $done (loop $next
        (br_if $done (i32.eqz (i32.load (local.get $list))))
        (call $maybe (i32.load (local.get $list)))
        (local.set $list (i32.add (local.get $list) (i32.const 4)))
        (br $next)))
      (br_if $part (local.get $from)))
    ;; Without a list this is 0, and no reference.
    (call $mark (i32.load offset=164 (global.get $base)))
    (call $mark (i32.load offset=176 (global.get $base)))
    (call $globals)
    (call $follow)
    (loop $again
      (if (i32.load offset=148 (global.get $base)) (then
        (i32.store offset=148 (global.get $base) (i32.const 0))
        (call $cells (i32.const 1))
        (br $again))))
    ;; The lists come anew: all that is free is in them after this.
    (memory.fill (global.get $base) (i32.const 0) (i32.const 116))
    (i32.store offset=156 (global.get $base) (i32.const 0))
    (call $cells (i32.const 2)))

  ;; Values of the game stand in a table, and an object of type 1 has the place, with 16 bytes. When nothing refers to it any more it becomes one of type 4 with the same place, in the list that begins at 156. 160: how many places were ever used.
  (func $drop (param $a i32)
    (if (i32.ne (i32.load (local.get $a)) (i32.const 4)) (then (table.set $handles (i32.load offset=4 (local.get $a)) (ref.null extern))))
    (i32.store (local.get $a) (i32.const 4))
    (i32.store offset=8 (local.get $a) (i32.load offset=156 (global.get $base)))
    (i32.store offset=156 (global.get $base) (local.get $a)))

  (func $in (export "in") (param $x externref) (result i32) (local $a i32)
    (if (ref.is_null (local.get $x)) (then (return (i32.const -1))))
    ;; An object of the module that comes back. A module that never gives one out does not ask.
    (if (i32.lt_u (local.tee $a (i32.xor (i32.rotr (call $unbox (local.get $x)) (i32.const 1)) (i32.const 0xc0000000))) (call $places (i32.load offset=176 (global.get $base)))) (then
      (if (i32.ne (local.tee $a (i32.load offset=9 (i32.add (i32.load offset=176 (global.get $base)) (i32.shl (local.get $a) (i32.const 2))))) (i32.const -1)) (then (return (local.get $a))))))
    (if (i32.eqz (i32.load offset=156 (global.get $base))) (then (drop (call $whole (i32.const 2) (i32.const 0)))))
    (local.set $a (i32.load offset=156 (global.get $base)))
    (i32.store offset=156 (global.get $base) (i32.load offset=8 (local.get $a)))
    (i32.store (local.get $a) (i32.const 1))
    (table.set $handles (i32.load offset=4 (local.get $a)) (local.get $x))
    (i32.sub (local.get $a) (i32.const 1)))

  ;; Some more free places, or a collection that found some.
  (func $place (local $a i32) (local $i i32) (local $n i32)
    (loop $next
      (local.set $a (call $new (i32.add (global.get $base) (i32.const 112))))
      (local.set $i (i32.load offset=160 (global.get $base)))
      (if (i32.eq (local.get $i) (table.size $handles)) (then (if (i32.eq (table.grow $handles (ref.null extern) (i32.add (local.get $i) (i32.const 16))) (i32.const -1)) (then (unreachable)))))
      (i32.store offset=160 (global.get $base) (i32.add (local.get $i) (i32.const 1)))
      (i32.store offset=5 (local.get $a) (local.get $i))
      (i32.store offset=1 (local.get $a) (i32.const 4))
      (call $drop (i32.add (local.get $a) (i32.const 1)))
      (br_if $next (i32.lt_u (local.tee $n (i32.add (local.get $n) (i32.const 1))) (i32.const 32)))))

  ;; A value of the game, or an object of the module that it can only give back as a number below 0. It is odd, for the core has even ones for objects of C#.
  (func $out (export "out") (param $p i32) (result externref)
    (if (i32.eq (local.get $p) (i32.const -1)) (then (return (ref.null extern))))
    (if (if (result i32) (i32.and (local.get $p) (i32.const 1)) (then (i32.ne (i32.load offset=1 (local.get $p)) (i32.const 1))) (else (i32.const 1)))
      (then (return (call $box (i32.or (i32.shl (call $whole (i32.const 6) (local.get $p)) (i32.const 1)) (i32.const 0x80000001))))))
    (table.get $handles (i32.load offset=5 (local.get $p))))

  ;; What the game remembers between two calls it gives to "lower.hold", and later the number that it got to "lower.release".
  (func (export "hold") (param $p i32) (result i32) (call $whole (i32.const 4) (local.get $p)))
  (func (export "release") (param $i i32) (drop (call $whole (i32.const 5) (local.get $i))))

  (func $places (param $list i32) (result i32) (if (result i32) (local.get $list) (then (i32.load offset=5 (local.get $list))) (else (i32.const 0))))

  ;; Into a free place of a list. When a call was cut off there may be more free ones than the count says, and never fewer.
  (func $keep (param $at i32) (param $p i32) (result i32) (local $list i32) (local $i i32) (local $n i32) (local $to i32)
    (local.set $n (call $places (local.tee $list (i32.load (local.get $at)))))
    (if (i32.eqz (i32.load offset=4 (local.get $at))) (then
      (local.set $to (call $array (i32.add (i32.shl (local.get $n) (i32.const 1)) (i32.const 16)) (i32.const 2)))
      (if (local.get $n) (then (memory.copy (i32.add (local.get $to) (i32.const 9)) (i32.add (local.get $list) (i32.const 9)) (i32.shl (local.get $n) (i32.const 2)))))
      (memory.fill (i32.add (i32.add (local.get $to) (i32.const 9)) (i32.shl (local.get $n) (i32.const 2))) (i32.const -1) (i32.shl (i32.add (local.get $n) (i32.const 16)) (i32.const 2)))
      (i32.store offset=1 (local.get $to) (i32.const 2))
      (i32.store (local.get $at) (local.tee $list (local.get $to)))
      (i32.store offset=8 (local.get $at) (local.get $n))
      (i32.store offset=4 (local.get $at) (local.tee $n (i32.add (local.get $n) (i32.const 16))))
      (local.set $n (call $places (local.get $list)))))
    (local.set $i (i32.load offset=8 (local.get $at)))
    (loop $next
      (if (i32.ge_u (local.get $i) (local.get $n)) (then (local.set $i (i32.const 0))))
      (if (i32.ne (i32.load offset=9 (i32.add (local.get $list) (i32.shl (local.get $i) (i32.const 2)))) (i32.const -1)) (then (local.set $i (i32.add (local.get $i) (i32.const 1))) (br $next))))
    (i32.store offset=4 (local.get $at) (i32.sub (i32.load offset=4 (local.get $at)) (i32.const 1)))
    (i32.store offset=8 (local.get $at) (i32.add (local.get $i) (i32.const 1)))
    (i32.store offset=9 (i32.add (local.get $list) (i32.shl (local.get $i) (i32.const 2))) (local.get $p))
    (local.get $i))

  (func $give (param $i i32) (local $list i32)
    (if (i32.ge_u (local.get $i) (call $places (local.tee $list (i32.load offset=164 (global.get $base))))) (then (return)))
    (local.set $list (i32.add (local.get $list) (i32.shl (local.get $i) (i32.const 2))))
    (if (i32.eq (i32.load offset=9 (local.get $list)) (i32.const -1)) (then (return)))
    (i32.store offset=9 (local.get $list) (i32.const -1))
    (i32.store offset=168 (global.get $base) (i32.add (i32.load offset=168 (global.get $base)) (i32.const 1))))

  ;; Where an object is in the list of those that went out. Nobody says when the game forgets one, so it stays there, and once is enough.
  (func $once (param $p i32) (result i32) (local $list i32) (local $i i32) (local $n i32)
    (local.set $n (call $places (local.tee $list (i32.load offset=176 (global.get $base)))))
    (block $none (loop $next
      (br_if $none (i32.eq (local.get $i) (local.get $n)))
      (if (i32.eq (i32.load offset=9 (i32.add (local.get $list) (i32.shl (local.get $i) (i32.const 2)))) (local.get $p)) (then (return (local.get $i))))
      (local.set $i (i32.add (local.get $i) (i32.const 1)))
      (br $next)))
    (call $keep (i32.add (global.get $base) (i32.const 176)) (local.get $p)))

  ;; Where the elements from $i on stand, when the array has $n of them there.
  (func $range (export "range") (param $p i32) (param $i i32) (param $n i32) (param $shift i32) (result i32) (local $length i32)
    (local.set $length (i32.load offset=5 (local.get $p)))
    (if (i32.gt_u (local.get $n) (local.get $length)) (then (unreachable)))
    (if (i32.gt_u (local.get $i) (i32.sub (local.get $length) (local.get $n))) (then (unreachable)))
    (i32.add (i32.add (local.get $p) (i32.const 9)) (i32.shl (local.get $i) (local.get $shift))))

  (func (export "fill0") (param $to i32) (param $x i32) (param $n i32) (memory.fill (local.get $to) (local.get $x) (local.get $n)))
  (func (export "fill1") (param $to i32) (param $x i32) (param $n i32)
    (block $done (loop $next (br_if $done (i32.eqz (local.get $n))) (i32.store16 (local.get $to) (local.get $x)) (local.set $to (i32.add (local.get $to) (i32.const 2))) (local.set $n (i32.sub (local.get $n) (i32.const 1))) (br $next))))
  (func $fill2 (export "fill2") (param $to i32) (param $x i32) (param $n i32)
    (block $done (loop $next (br_if $done (i32.eqz (local.get $n))) (i32.store (local.get $to) (local.get $x)) (local.set $to (i32.add (local.get $to) (i32.const 4))) (local.set $n (i32.sub (local.get $n) (i32.const 1))) (br $next))))
  (func (export "fill3") (param $to i32) (param $x i64) (param $n i32)
    (block $done (loop $next (br_if $done (i32.eqz (local.get $n))) (i64.store (local.get $to) (local.get $x)) (local.set $to (i32.add (local.get $to) (i32.const 8))) (local.set $n (i32.sub (local.get $n) (i32.const 1))) (br $next))))

  (func (export "fill4") (param $to i32) (param $x i64) (param $y i64) (param $n i32)
    (block $done (loop $next (br_if $done (i32.eqz (local.get $n))) (i64.store (local.get $to) (local.get $x)) (i64.store offset=8 (local.get $to) (local.get $y)) (local.set $to (i32.add (local.get $to) (i32.const 16))) (local.set $n (i32.sub (local.get $n) (i32.const 1))) (br $next))))

  ;; A table of references is an array, and a longer one takes its place. Null when $most is not enough.
  (func (export "longer") (param $p i32) (param $x i32) (param $n i32) (param $most i32) (result i32) (local $had i32) (local $to i32)
    (local.set $had (i32.load offset=5 (local.get $p)))
    (if (i32.gt_u (local.get $n) (i32.sub (local.get $most) (local.get $had))) (then (return (i32.const -1))))
    (local.set $to (call $array (i32.add (local.get $had) (local.get $n)) (i32.const 2)))
    (memory.copy (i32.add (local.get $to) (i32.const 9)) (i32.add (local.get $p) (i32.const 9)) (i32.shl (local.get $had) (i32.const 2)))
    (call $fill2 (i32.add (i32.add (local.get $to) (i32.const 9)) (i32.shl (local.get $had) (i32.const 2))) (local.get $x) (local.get $n))
    (i32.store offset=1 (local.get $to) (i32.load offset=1 (local.get $p)))
    (local.get $to))
)
