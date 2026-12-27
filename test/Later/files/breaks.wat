;; A mistake in the middle of a plugin, for the game's report.
(module (func $inner (unreachable)) (func $breaks (export "breaks") (call $inner)))
