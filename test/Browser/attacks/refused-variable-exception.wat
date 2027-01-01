;; a variable that keeps an exception: a module of 1 MB has room for 200,000 of them
(module
  (global $g (mut exnref) (ref.null exn))
  (func (export "refused")))
