// worst.mjs ENGINE [STEPS]: scripts and modules that try to get much time out of few steps, the longest first. In Node, the better of two runs. Needs wasm-tools and `pnpm install --frozen-lockfile` in tools/scripts.
import { execFileSync } from 'node:child_process'
import fs from 'node:fs'
import os from 'node:os'
import path from 'node:path'
import { PocketWasm } from '../../../samples/server/worker/pocketwasm.mjs'
import { events } from '../../../tools/server/test/cases.mjs'
const work = fs.mkdtempSync(path.join(os.tmpdir(), 'worst.')), at = (f) => path.join(work, f)
const m = new WebAssembly.Module(fs.readFileSync(process.argv[2])), steps = +(process.argv[3] ?? 2e7), lim = { steps, megabytes: 32, clock: 1798804800000, seed: 5 }
let p = new PocketWasm(m)
const js = (script) => () => p.run({ language: 'js', script, ...lim }), lua = (script) => () => p.run({ language: 'lua', script, ...lim })
const wat = (text) => { fs.writeFileSync(at('x.wat'), text); execFileSync('wasm-tools', ['parse', at('x.wat'), '-o', at('x.wasm')]); return fs.readFileSync(at('x.wasm')) }
const mod = (event, tests) => () => p.play({ event, tests, steps: steps / 5, allSteps: steps, megabytes: 32 })
const visit = (n) => ({ clock: 0, later: {}, tests: [{ name: 'x', game: {}, steps: Array(n).fill({ call: 'visit', with: [] }) }] })
const many = (n, body = '(i32.const 1)') => `(module (memory 1) ${Array(n).fill(`(func (result i32) ${body})`).join('')} (func (export "visit") (result f64) (f64.const 1)))`
const each = (n) => `(module (memory 1) (func (export "visit") (result f64) ${Array.from({ length: n }, (_, i) => `(drop (call ${i + 1}))`).join('')} (f64.const 1)) ${Array(n).fill('(func (result i32) (i32.const 1))').join('')})`
const big = (n) => `(module (memory 1) (func (export "visit") (result f64) (local i32) ${'(local.set 0 (i32.add (local.get 0) (i32.const 1)))'.repeat(n)} (f64.const 1)))`
const loop = events().find(e => e.name.includes('luck')), lb = Buffer.from(loop.event, 'base64')
const all = {
  'js loop': js('for(;;);'), 'js string concat': js('let s="";for(;;){s+="abc";if(s.length>1e5)s=""}'), 'js regexp': js('for(;;)/^(a+)+$/.test("aaaaaaaaaaaaaaaaaaaab")'), 'js sort': js('const a=[];for(let i=0;i<2e4;i++)a.push(i*7919%10007);for(;;)a.sort((x,y)=>x-y)'),
  'js bigint': js('let x=3n;for(;;)x*=x'), 'js alloc': js('for(;;)new Uint8Array(3e7)'), 'js fill': js('const a=new Uint8Array(2.5e7);for(;;)a.fill(7)'), 'js copy': js('const a=new Uint8Array(1.4e7);for(;;)a.slice()'), 'js copywithin': js('const a=new Uint8Array(2.8e7);for(;;)a.copyWithin(1,0)'),
  'js game error': js('for(;;)try{game.buy("x",500)}catch{}'), 'js game wrong value': js('for(;;)try{game.buy(1,1)}catch{}'), 'js game call': js('let n=0;for(;;)n+=game.level'), 'js game bag': js('for(let i=0;i<120;i++)game.buy("x",1);for(;;)game.bag()'), 'js game long text': js('const s="x".repeat(2e5);for(;;)try{game.buy(s,1)}catch{}'), 'js throw': js('for(;;)try{throw 1}catch{}'), 'js print': js('for(;;)console.log("")'), 'js parse': js('const s=JSON.stringify(Array(1e4).fill({a:1}));for(;;)JSON.parse(s)'), 'js eval': js('for(;;)(0,eval)("function f(){return 1}")'), 'js functions': js('for(;;)new Function("return 1")'),
  'js 290 KB of script': js('x=[' + '1,'.repeat(145000) + ']'), 'js deep brackets': js('('.repeat(145000)), 'js math': js('let x=0.5;for(;;)x=Math.sin(x)+Math.pow(x,1.5)'), 'js gc': js('let a;for(;;){a={};a.a=a}'),
  'lua loop': lua('while true do end'), 'lua rep': lua('while true do local s=("x"):rep(2e7) end'), 'lua print long': lua('local s=("x"):rep(1e7) while true do print(s) end'), 'lua buy long': lua('local s=("x"):rep(9e5) while true do pcall(game.buy,s,1) end'), 'lua find': lua('local s=("a"):rep(30000) while true do s:find(".-.-.-b") end'), 'lua error': lua('while true do pcall(error) end'), 'lua game error': lua('while true do pcall(game.buy,"x",500) end'), 'lua compare': lua('local a=("x"):rep(1e7) local b=("x"):rep(1e7) while true do local c=a==b end'), 'lua concat': lua('local s=("x"):rep(9e6) while true do local t=s.."a" end'), 'lua gc': lua('while true do collectgarbage() end'),
  'event 100 KB': mod(lb, visit(1)), 'event 1000 tests': mod(lb, { ...loop.tests, tests: Array(1000).fill(loop.tests.tests[0]) }), 'event waits': mod(lb, { ...loop.tests, tests: [{ name: 'x', game: { coins: [7] }, steps: [{ wait: 1e12 }] }] }),
  'module 25000 functions': mod(wat(many(25000)), visit(1)), 'module calls 25000': mod(wat(each(25000)), visit(1)), 'module one large function': mod(wat(big(30000)), visit(1)),
  'module fill': mod(wat('(module (memory 480) (func (export "visit") (result f64) (loop $l (memory.fill (i32.const 0) (i32.const 1) (i32.const 31000000)) (br $l)) (f64.const 1)))'), visit(1)),
  'module fill small': mod(wat('(module (memory 480) (func (export "visit") (result f64) (loop $l (memory.fill (i32.const 0) (i32.const 1) (i32.const 1)) (br $l)) (f64.const 1)))'), visit(1)),
  'module copy': mod(wat('(module (memory 480) (func (export "visit") (result f64) (loop $l (memory.copy (i32.const 1) (i32.const 0) (i32.const 31000000)) (br $l)) (f64.const 1)))'), visit(1)),
  'module div': mod(wat('(module (func (export "visit") (result f64) (local i64) (local.set 0 (i64.const -1)) (loop $l (local.set 0 (i64.or (i64.const 0x7fffffffffff) (i64.div_u (local.get 0) (i64.const 3)))) (br $l)) (f64.const 1)))'), visit(1)),
  'module sqrt nearest': mod(wat('(module (func (export "visit") (result f64) (local f64) (loop $l (local.set 0 (f64.nearest (f64.sqrt (f64.add (local.get 0) (f64.const 1.5))))) (br $l)) (f64.const 1)))'), visit(1)),
  'module grow': mod(wat('(module (memory 1) (func (export "visit") (result f64) (loop $l (drop (memory.grow (i32.const 1))) (br $l)) (f64.const 1)))'), visit(1)),
  'module tests with 30 MB': mod(wat('(module (memory 480) (func (export "visit") (result f64) (f64.const 1)))'), { clock: 0, later: {}, tests: Array(5000).fill({ name: '', game: {}, steps: [] }) }),
}
const rows = []
for (const [name, f] of Object.entries(all)) { let best = 1e9, a; for (let i = 0; i < 2; i++) { const t = performance.now(); try { a = f() } catch (e) { a = 'BROKE ' + e }; best = Math.min(best, performance.now() - t) } rows.push([best, name, p.memory >> 20, a.slice(-150).replace(/\n/g, ' ')]) }
for (const r of rows.sort((a, b) => b[0] - a[0])) console.log(r[0].toFixed(0).padStart(6), 'ms', r[1].padEnd(28), r[2] + ' MB', r[3])
fs.rmSync(work, { recursive: true })
