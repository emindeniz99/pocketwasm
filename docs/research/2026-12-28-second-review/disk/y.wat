(module
 (global (export "kept") (mut externref) (ref.null extern))
 (func (export "keep") (param externref) local.get 0 global.set 0))
