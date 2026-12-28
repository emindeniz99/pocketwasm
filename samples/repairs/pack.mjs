#!/usr/bin/env node
// pack.mjs SCRIPT.js|.lua|.py TO.wasm: puts a script into a module, so that it goes the way of plugins: a signature, versions, some players first, and a way back. Repairs.Use takes it out again. docs/repairs.md
import fs from 'node:fs'
import path from 'node:path'

const [script, to] = process.argv.slice(2), kind = path.extname(script ?? '')
if (!to || !['.js', '.lua', '.py'].includes(kind)) { console.error('pack.mjs SCRIPT.js|.lua|.py TO.wasm'); process.exit(1) }
const text = fs.readFileSync(script), number = (n) => { const r = []; do { r.push(n & 127 | (n > 127 ? 128 : 0)); n >>>= 7 } while (n); return r }
const signed = (n) => { const r = []; for (;;) { const b = n & 127; n >>= 7; if (n === 0 && !(b & 64)) return [...r, b]; r.push(b | 128) } }
const name = (s) => [...number(s.length), ...Buffer.from(s)], part = (id, ...bytes) => { const all = Buffer.concat(bytes.map(b => Buffer.from(b))); return Buffer.concat([Buffer.from([id, ...number(all.length)]), all]) }
const pages = Math.ceil(text.length / 65536), body = [0, 0x41, ...signed(text.length), 0x0b]
fs.writeFileSync(to, Buffer.concat([
  Buffer.from([0, 0x61, 0x73, 0x6d, 1, 0, 0, 0]),
  part(1, [1, 0x60, 0, 1, 0x7f]), // a function that gives a number: how long the text is
  part(3, [1, 0]),
  part(5, [1, 0, ...number(pages)]),
  part(7, [2, ...name('memory'), 2, 0, ...name('repairs' + kind), 0, 0]),
  part(10, [1, ...number(body.length), ...body]),
  part(11, [1, 0, 0x41, 0, 0x0b, ...number(text.length)], text),
]))
