// A module that gives C# values whose places and lengths are lies. watr, the assembler of JZ, makes it.
import fs from 'node:fs'
import { createRequire } from 'node:module'
import { pathToFileURL } from 'node:url'
const { compile } = await import(pathToFileURL(createRequire(createRequire(import.meta.url).resolve('jz')).resolve('watr')).href)
const box = (type, details, at) => '0x' + (0x7FF8n << 48n | BigInt(type) << 47n | BigInt(details) << 32n | BigInt(at >>> 0)).toString(16)
const values = {
  noLength: box(4, 0, 0), farText: box(4, 0, 0x7ffffff0), endOfMemory: box(4, 0, 65538), hugeText: box(4, 0, 1028), negativeText: box(4, 0, 1036), twiceIsNothing: box(4, 0, 1040), farPart: box(4, 0x2000 | 8191, 65000), negativePlace: box(4, 0x2000 | 10, -4),
  farBytes: box(3, 1, 0xfffffff0), hugeBytes: box(3, 1, 1032), farView: box(3, 9, 65535), hugeView: box(3, 9, 1024), otherArray: box(3, 7, 1024), object: box(6, 0, 1024), closure: box(10, 3, 0), browser: box(11, 0, 5), symbol: box(0, 77, 1), bigint: box(5, 0, 1024),
}
const names = Object.keys(values)
fs.writeFileSync(process.argv[2], compile(`(module
  (import "host" "take$1" (func $take (param i64) (result i64)))
  (memory (export "memory") 1)
  (data (i32.const 1024) "\\ff\\ff\\ff\\7f\\00\\00\\00\\40\\ff\\ff\\ff\\ff\\00\\00\\00\\80")
  ${names.map(n => `(func (export "evil ${n}") (result i64) (i64.const ${values[n]}))\n(func (export "evil ${n} to the game") (result i64) (call $take (i64.const ${values[n]})))`).join('\n')}
  (func (export "evil allocation") (result i64) (unreachable)))`))
