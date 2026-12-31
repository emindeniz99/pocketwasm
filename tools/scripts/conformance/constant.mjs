// The smallest example of a wrong result that PocketWasm had (Compiler.Condition): a comparison whose second operand is the result of an if, and whose else arm ends in a constant, goes wrong when the other arm ran: its jump leads behind the comparison.
//   node constant.mjs                                        V8: 20
//   ADDON=$(./build.sh) node --import ./webassembly.mjs constant.mjs    PocketWasm: 20 too, since the repair
import { createRequire } from 'node:module'
import { pathToFileURL } from 'node:url'
const { compile } = await import(pathToFileURL(createRequire(createRequire(import.meta.url).resolve('jz')).resolve('watr')).href)
const { f } = new WebAssembly.Instance(new WebAssembly.Module(compile(`(module (func (export "f") (param i32) (result i32)
  (if (result i32) (i32.eq (local.get 0) (if (result i32) (local.get 0) (then (i32.const 1)) (else (i32.const 2))))
    (then (i32.const 10)) (else (i32.const 20)))))`))).exports
console.log(f(5))
