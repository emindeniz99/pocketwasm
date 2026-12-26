;; What the official tests of the old exceptions leave open: which exception comes when one of two is thrown again, and with what.
(module
  (tag $a (param i32)) (tag $b (param i32))
  ;; Catches $a, in it $b, and throws the one of them again that the depth says.
  (func $again (param $newest i32)
    try
      i32.const 10  throw $a
    catch $a
      drop
      try
        i32.const 20  throw $b
      catch $b
        drop
        local.get $newest
        if
          rethrow 1
        else
          rethrow 2
        end
      end
    end)
  (func (export "which") (param $newest i32) (result i32)
    try (result i32)
      local.get $newest  call $again  i32.const 0
    catch $a
      i32.const 1  i32.add
    catch $b
      i32.const 2  i32.add
    end)
  ;; The inner one hands it to the outer one, past the one between.
  (func (export "past") (result i32)
    try $out (result i32)
      try (result i32)
        try (result i32)
          i32.const 30  throw $a
        delegate $out
      catch $a
        i32.const 100  i32.add
      end
    catch $a
      i32.const 1  i32.add
    end))
(assert_return (invoke "which" (i32.const 0)) (i32.const 11))
(assert_return (invoke "which" (i32.const 1)) (i32.const 22))
(assert_return (invoke "past") (i32.const 31))
