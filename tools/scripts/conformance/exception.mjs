// The smallest example of the fault that costs most of JZ's tests on WasmCore: an exception that crosses a function of the host is not caught by the module behind it.
//   node exception.mjs                                       V8: caught 1, caught 1
//   ADDON=$(./build.sh) node --import ./webassembly.mjs exception.mjs   WasmCore, until it is repaired: not caught
import { createRequire } from 'node:module'
import { pathToFileURL } from 'node:url'
const { compile } = await import(pathToFileURL(createRequire(createRequire(import.meta.url).resolve('jz')).resolve('watr')).href)
const module = new WebAssembly.Module(compile(`(module
  (import "h" "f" (func $f))
  (tag $t (export "t"))
  (func (export "throw") (throw $t))
  (func (export "tag") (result i32) (block $l (try_table (catch $t $l) (call $f)) (return (i32.const 0))) (i32.const 1))
  (func (export "all") (result i32) (block $l (try_table (catch_all $l) (call $f)) (return (i32.const 0))) (i32.const 1)))`))
let x
// The host calls the module again, which throws.
x = new WebAssembly.Instance(module, { h: { f: () => x.exports.throw() } })
for (const name of ['tag', 'all']) try { console.log(name, 'caught', x.exports[name]()) } catch (e) { console.log(name, 'not caught:', e?.constructor?.name) }
// The host throws something of its own. Only catch_all takes it.
x = new WebAssembly.Instance(module, { h: { f: () => { throw new Error('of the host') } } })
for (const name of ['tag', 'all']) try { console.log(name, 'caught', x.exports[name]()) } catch (e) { console.log(name, 'not caught:', e?.message) }
