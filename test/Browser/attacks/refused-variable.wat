;; a variable that is a reference and changes
(module
  (global (export "g") (mut funcref) (ref.null func)) (func (export "refused")))
