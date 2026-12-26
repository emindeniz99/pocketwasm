;; Two types that name each other's equal have the same parts, whichever side has more.
(component definition
  (type $a (instance (export "f" (func)) (export "g" (func))))
  (type $b (instance (export "g" (func)) (export "f" (func))))
  (export "t" (type $a) (type (eq $b))))
(assert_invalid (component
  (type $less (instance (export "f" (func))))
  (type $more (instance (export "f" (func)) (export "g" (func))))
  (export "t" (type $more) (type (eq $less)))) "not compatible")
(assert_invalid (component
  (type $less (instance (export "f" (func))))
  (type $more (instance (export "f" (func)) (export "g" (func))))
  (export "t" (type $less) (type (eq $more)))) "not compatible")

;; the same inside of another instance, and in what a component needs
(assert_invalid (component
  (type $less (instance (type $i (instance (export "f" (func)))) (export "i" (instance (type $i)))))
  (type $more (instance (type $i (instance (export "f" (func)) (export "g" (func)))) (export "i" (instance (type $i)))))
  (export "t" (type $more) (type (eq $less)))) "not compatible")
(assert_invalid (component
  (type $less (component (import "f" (func))))
  (type $more (component (import "f" (func)) (import "g" (func))))
  (export "t" (type $less) (type (eq $more)))) "not compatible")

;; one resource with two names is not two resources
(assert_invalid (component
  (type $one (instance (export "r" (type $r (sub resource))) (export "s" (type (eq $r)))))
  (type $two (instance (export "r" (type (sub resource))) (export "s" (type (sub resource)))))
  (export "t" (type $one) (type (eq $two)))) "not compatible")
(assert_invalid (component
  (type $one (instance (export "r" (type $r (sub resource))) (export "s" (type (eq $r)))))
  (type $two (instance (export "r" (type (sub resource))) (export "s" (type (sub resource)))))
  (export "t" (type $two) (type (eq $one)))) "not compatible")
