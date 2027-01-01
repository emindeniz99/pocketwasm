#!/usr/bin/env node
// Events that work where no step of the script is: in what JZ calls around a function, in C# that copies what they give, in the start of the module. Each has to end within the steps that all tests share.
// hidden.mjs OUT [STEPS]: plays them in the program of .NET that build.sh made, each with an end of its own, and says how long each took. test.mjs plays them in the Worker.
import { execFileSync } from 'node:child_process'
import fs from 'node:fs'
import { createRequire } from 'node:module'
import os from 'node:os'
import path from 'node:path'
import { fileURLToPath, pathToFileURL } from 'node:url'
const scripts = path.join(path.dirname(fileURLToPath(import.meta.url)), '../../scripts')
const { compile } = await import(pathToFileURL(createRequire(createRequire(path.join(scripts, 'build.mjs')).resolve('jz')).resolve('watr')).href)

// Five steps a round.
const loop = (rounds) => `(local $n i32) (local.set $n (i32.const ${rounds})) (loop $on (br_if $on (local.tee $n (i32.sub (local.get $n) (i32.const 1)))))`
const wasm = (text) => Buffer.from(compile(`(module ${text})`)).toString('base64')
const visit = '(func (export "visit") (result f64) (f64.const 1))'
const call = (...a) => ({ call: 'visit', with: a }), times = (n, one) => Array(n).fill(one)
const test = (steps, game = {}) => ({ name: 'x', game, steps })
const box = (type, details, at) => '0x' + (0x7FF8n << 48n | BigInt(type) << 47n | BigInt(details) << 32n | BigInt(at)).toString(16)
// A text and bytes, of a million each, and the place where a text of six bytes begins.
const long = `(memory (export "memory") 40) (data (i32.const 1020) "\\40\\42\\0f\\00") (data (i32.const 1016) "\\40\\42\\0f\\00")`, text = `(i64.const ${box(4, 0, 1024)})`, bytes = `(i64.const ${box(3, 1, 1024)})`

// C# makes a text of 999 letters for each of 10,000 imports, ten million letters. So one test takes half of all steps of a large server, and no third one begins.
const few = /^\{"lines":"(\[\\u0022test\\u0022,\\u0022x\\u0022\]\\n\[\\u0022gives\\u0022,null\]\\n)?\[\\u0022test\\u0022,\\u0022x\\u0022\]\\n\[\\u0022breaks\\u0022,\\u0022Limit/

/** [name, event in base64, tests, how it has to end]. */
export const hidden = [
  ['a place for an argument', wasm(`(memory (export "memory") 2) (func (export "__jz_alloc") (param i32) (result i32) ${loop(9800)} (i32.const 1024)) (func (export "visit") ${'(param i64) '.repeat(500)}(result f64) (f64.const 1))`), [test(times(20, call(...times(500, 'é'))))]],
  ['the mark before a call', wasm(`(func (export "__jz_base") (param i32) (result i32) ${loop(19000)} (i32.const 0)) ${visit}`), [test(times(2000, call()))]],
  ['the promises after a call', wasm(`(func (export "__jz_mt_drain") ${loop(19000)}) ${visit}`), [test(times(2000, call()))]],
  ['what makes the memory small', wasm(`(global (export "__jz_heap") i32 (i32.const 70000)) (func (export "__jz_compact") (param i32) (result i32) ${loop(19000)} (i32.const 0)) ${visit}`), [test(times(8000, call()))]],
  ['the line of a mistake', wasm(`(func (export "$where") (result i64) ${loop(19000)} (i64.const 0)) (func (export "visit") (unreachable))`), times(300, test([call()]))],
  ['the top of the script', wasm(`(func (export "_initialize") ${loop(19000)}) ${visit}`), times(300, test([]))],
  ['the start of the module', wasm(`(func $start ${loop(19000)}) (start $start) ${visit}`), times(1500, test([]))],
  ['a start without an end', wasm(`(func $start (loop (br 0))) (start $start) ${visit}`), times(1500, test([]))],
  ['timers', wasm(`(import "host" "$after$2" (func $after (param i64 i64) (result i64))) (memory (export "memory") 1) (func $more (drop (call $after (i64.const 0x3ff0000000000000) (i64.const 0x3ff0000000000000)))) (func (export "_initialize") (call $more)) (func (export "$answer") (param i64 i64) (result i64) ${loop(19000)} (call $more) (i64.const 0))`), [test([{ wait: 1e9 }])]],
  ['timers that only go on', wasm(`(import "host" "$after$2" (func $after (param i64 i64) (result i64))) (memory (export "memory") 1) (func $more (drop (call $after (i64.const 0x3ff0000000000000) (i64.const 0x3ff0000000000000)))) (func (export "_initialize") (call $more)) (func (export "$answer") (param i64 i64) (result i64) (call $more) (i64.const 0))`), [test([{ wait: 1e9 }])]],
  ['a timer that gives a long text', wasm(`(import "host" "$after$2" (func $after (param i64 i64) (result i64))) ${long} (func $more (drop (call $after (i64.const 0x3ff0000000000000) (i64.const 0x3ff0000000000000)))) (func (export "_initialize") (call $more)) (func (export "$answer") (param i64 i64) (result i64) (call $more) ${text})`), [test([{ wait: 1e9 }])]],
  ['a long text that a call gives', wasm(`${long} (func (export "visit") (result i64) ${text})`), [test(times(5000, call()))]],
  ['long texts from several tests', wasm(`${long} (func (export "visit") (result i64) ${text})`), times(300, test([call()]))],
  ['a long text for the game', wasm(`(import "host" "coins$1" (func $coins (param i64) (result i64))) ${long} (func (export "visit") (result i64) (loop (drop (call $coins ${text})) (br 0)) (unreachable))`), times(300, test([call()], { coins: [1] }))],
  ['long bytes for the game', wasm(`(import "host" "coins$1" (func $coins (param i64) (result i64))) ${long} (func (export "visit") (result i64) (loop (drop (call $coins ${bytes})) (br 0)) (unreachable))`), times(300, test([call()], { coins: [1] }))],
  ...[['bytes', { bytes: Buffer.alloc(150000).toString('base64') }], ['a long error', { error: 'x'.repeat(200000) }], ['a short error', { error: 'x' }], ['a long text', 'x'.repeat(200000)]].map(([name, answer]) =>
    [`a game that answers with ${name}`, wasm(`(import "host" "coins$1" (func $coins (param i64) (result i64))) (memory (export "memory") 16) (func (export "__jz_alloc") (param i32) (result i32) (i32.const 1024)) (func (export "visit") (result i64) (loop (drop (call $coins (i64.const 0))) (br 0)) (unreachable))`), [test([call()], { coins: [answer] })]]),
  ['C# that has nothing to do', wasm(`(import "host" "$error$0" (func $error (param i64) (result i64))) (func (export "visit") (loop (drop (call $error (i64.const 0))) (br 0)))`), [test(times(5, call()))]],
  ['the time again and again', wasm(`(import "env" "now" (func $now (param i32) (result f64))) (func (export "visit") (loop (drop (call $now (i32.const 0))) (br 0)))`), [test(times(5, call()))]],
  ['a game that is asked again and again', wasm(`(import "host" "coins$9" (func $coins (param i64 i64 i64 i64 i64 i64 i64 i64 i64) (result i64))) (func (export "visit") (loop (drop (call $coins ${'(i64.const 0) '.repeat(9)})) (br 0)))`), times(5, test([call()], { coins: [1] }))],
  ['a question that is none', wasm(`(import "host" "coins$1" (func $coins (param i64) (result i64))) (memory (export "memory") 1) (func (export "visit") (result i64) (loop (drop (call $coins (i64.const 0))) (br 0)) (unreachable))`), times(5, test([call()], { coins: [1] })), null, { coins: 7 }],
  ['many imports', wasm(`${times(10000, `(import "env" "__ext_get" (func (param i64 i64) (result i64)))`).join('')} ${visit}`), times(1500, test([]))],
  ['many imports of 999 numbers', wasm(`(type $t (func (param ${'i64 '.repeat(999)}) (result i64))) ${times(10000, '(import "host" "coins$999" (func (type $t)))').join('')} ${visit}`), times(1500, test([], { coins: [1] })), few],
  ['many functions', wasm(`${'(func)'.repeat(40000)} ${visit}`), times(1500, test([]))],
  ['much memory', wasm(`(memory (export "memory") 500) ${visit}`), times(1500, test([]))],
  ['a long start of the memory', wasm(`(memory (export "memory") 500) ${times(4000, `(data (i32.const 0) "${'x'.repeat(40)}")`).join('')} ${visit}`), times(1500, test([]))],
  ['mistakes in a row', wasm(`(func (export "visit") (unreachable))`), times(1500, test([call()]))],
  ['calls of a script that broke', wasm(`(func (export "visit") (unreachable))`), times(1, test(times(9000, call()))), null],
  ['steps that are none', wasm(visit), times(1, test(times(60000, {}))), null],
].map(([name, event, tests, end = /too many steps|more steps than|write too much/, later = {}]) => ({ name, event, tests: { clock: 0, later, tests }, end }))

if (process.argv[1] && import.meta.url === pathToFileURL(fs.realpathSync(process.argv[1])).href) {
  const [out, all = '5000000'] = process.argv.slice(2), work = fs.mkdtempSync(path.join(os.tmpdir(), 'hidden.'))
  let wrong = 0
  for (const { name, event, tests, end } of hidden) {
    const ask = path.join(work, 'x.ask'), got = path.join(work, 'x.json'); fs.rmSync(got, { force: true })
    fs.writeFileSync(ask, Buffer.concat([Buffer.from(JSON.stringify({ tests, steps: all / 5, allSteps: +all, megabytes: 32 }) + '\n'), Buffer.from(event, 'base64')]))
    // A computer with much else to do can need seconds for anything, so the best of three.
    let ms = Infinity
    for (let i = 0; i < 3 && ms > 3000; i++) {
      const t = performance.now()
      try { execFileSync('dotnet', [path.join(out, 'engine.dll'), work, work], { stdio: 'pipe', timeout: 20000 }) } catch (e) { fs.writeFileSync(got, `{"no":"end: ${e.code}"}`); i = 3 }
      ms = Math.min(ms, performance.now() - t)
    }
    const said = fs.readFileSync(got, 'utf8'), good = ms < 3000 && !said.startsWith('{"wrong"') && !said.startsWith('{"no"') && (!end || end.test(said))
    if (!good) wrong++
    console.log(`${good ? 'right' : 'WRONG'} ${ms.toFixed(0).padStart(6)} ms  ${name}, ${(JSON.stringify(tests).length / 1000 + event.length / 1000).toFixed(0)} KB: ${said.length > 300 ? said.slice(0, 120) + ' ... ' + said.slice(-130) : said}`)
  }
  fs.rmSync(work, { recursive: true })
  console.log(`hidden: ${hidden.length - wrong} right, ${wrong} wrong`)
  process.exit(wrong ? 1 : 0)
}
