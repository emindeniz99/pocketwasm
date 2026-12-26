#!/usr/bin/env node
// check.mjs SCRIPT [TESTS] [--game game.d.ts] [--module FILE]: whether a script may go to players. TESTS is SCRIPT with .test.json without it.
// FILE is a module that is there already, of build.mjs or scriptc/build.mjs. Without it, JZ makes one.
// It plays the tests on JZ's module on WasmCore, in Node, on the JavaScript engine in C#, and on JZ's module in V8, and says where they differ. Ends with 1 when they do, or when a test does not give what it says.
import { execFile, execFileSync } from 'node:child_process'
import fs from 'node:fs'
import os from 'node:os'
import path from 'node:path'
import { fileURLToPath, pathToFileURL } from 'node:url'
import { parseArgs, promisify } from 'node:util'
import { build } from './build.mjs'
import { bundle, show } from './bundle.mjs'
import { hostText } from './glue.mjs'

const here = path.dirname(fileURLToPath(import.meta.url)), cache = path.join(process.env.TESTS ?? path.join(os.homedir(), '.cache/csharp-wasm-core-tests'), 'scripts')
const run = promisify(execFile)

// Date without arguments and Date.now follow the clock of the test. Everything else is the engine's own.
const prelude = `{ const Real = Date, now = $now; globalThis.Date = class Date extends Real { constructor(...a) { if (a.length) super(...a); else super(now()) } static now() { return now() } } }`

/** The C# program that plays tests, built when a source is newer. */
export function player() {
  const project = path.join(here, 'check'), out = path.join(cache, 'player'), dll = path.join(out, 'check.dll')
  const own = path.resolve(process.env.JS_ENGINE ?? path.join(here, '../../../csharp-js-engine/src/JsEngine')), engine = fs.existsSync(own)
  const newest = (folder) => Math.max(0, ...fs.readdirSync(folder).filter(f => /\.cs(proj)?$/.test(f)).map(f => fs.statSync(path.join(folder, f)).mtimeMs))
  const mark = path.join(out, 'engine.txt'), was = fs.existsSync(mark) ? fs.readFileSync(mark, 'utf8') : ''
  if (!fs.existsSync(dll) || was !== own + engine || fs.statSync(dll).mtimeMs < Math.max(...[project, path.join(here, 'csharp'), path.join(here, '../../src/WasmCore')].map(newest))) {
    fs.mkdirSync(out, { recursive: true })
    try { execFileSync('dotnet', ['build', project, '-c', 'Release', '-v', 'q', '-nologo', '-clp:NoSummary', `-p:JsEngine=${own}`, '-o', out], { encoding: 'utf8', stdio: 'pipe' }) }
    catch (e) { throw new Error('the C# program does not build:\n' + [...new Set((e.stdout ?? e.message).split('\n').filter(l => /error/.test(l)))].slice(0, 5).join('\n')) }
    fs.writeFileSync(mark, own + engine); fs.utimesSync(dll, new Date(), new Date())
  }
  return { dll, engine }
}

const wire = (v) => Object.is(v, -0) ? { number: '-0' } : v
// A value of the test file as C# gives it: lists and objects as JSON, where the type says so.
const cross = (k, v) => v === undefined || v === null ? null : k.is === 'json' || k.is === 'any' && typeof v === 'object' && v.bytes === undefined ? JSON.stringify(v) : wire(v)

/** What the players need: the tests with each value in the form in which it crosses. */
export function plan(tests, { theirs, ours, unused }) {
  const wrong = [], later = {}, known = new Map([...theirs, ...ours].map(f => [f.name, f])), waits = {}
  for (const f of theirs) {
    const at = f.result.is === 'promise' ? f.parameters.length : f.parameters.findIndex(p => p.is === 'callback')
    if (at >= 0) { later[f.name] = at; waits[f.name] = f.result.is === 'promise' ? f.result.of : f.parameters[at].of }
  }
  const answers = (name, v, where) => {
    const f = theirs.find(f => f.name === name)
    if (!f) { wrong.push(`${where}: game.d.ts has no function ${name}`); return [] }
    const one = (v) => v?.error !== undefined ? { error: String(v.error) } : cross(f.result.is === 'promise' ? { is: 'void' } : f.result, v)
    return v?.each ? v.each.map(one) : [one(v)]
  }
  const list = tests.tests.map((t, i) => {
    const name = t.name ?? 'test ' + (i + 1), game = Object.fromEntries(theirs.map(f => [f.name, []]))
    for (const [k, v] of Object.entries({ ...tests.game, ...t.game })) if (!unused.includes(k)) game[k] = answers(k, v, name)
    for (const f of theirs) if (!game[f.name].length && !later[f.name] && !['void', 'any'].includes(f.result.is) && !f.result.maybe) wrong.push(`${name}: say in "game" what ${f.name} gives`)
    const steps = t.steps.map((s, j) => {
      if (s.wait !== undefined) return { wait: s.wait * 1000 }
      if (s.answer !== undefined) return { answer: s.answer !== null && typeof s.answer === 'object' && s.answer.bytes === undefined ? JSON.stringify(s.answer) : wire(s.answer) }
      const f = ours.find(f => f.name === s.call)
      if (!f) { wrong.push(`${name}, step ${j + 1}: the script exports no function ${s.call}`); return { wait: 0 } }
      return { call: s.call, with: f.parameters.map((p, k) => cross(p, s.with?.[k])) }
    })
    return { name, game, steps }
  })
  return { clock: Date.parse(tests.clock ?? '2027-01-01T12:00:00Z'), prelude, later, tests: list, wrong }
}

// ---- comparing

const near = (a, b) => a === b || typeof a === 'number' && typeof b === 'number' && Math.abs(a - b) <= 1e-13 * Math.max(Math.abs(a), Math.abs(b))
const open = (v) => { if (typeof v === 'string' && /^[[{]/.test(v)) try { return JSON.parse(v) } catch { } return v }
// 0: the same, 1: only the last digits of a number differ, 2: different.
function apart(a, b) {
  if (a === b) return 0
  a = open(a); b = open(b)
  if (typeof a !== 'object' || typeof b !== 'object' || !a || !b) return near(a, b) ? 1 : 2
  const names = Object.keys(a), other = Object.keys(b)
  return names.join() !== other.join() ? 2 : Math.max(0, ...names.map(k => apart(a[k], b[k])))
}
const say = (e) => {
  if (!e) return 'nothing'
  const [what, ...rest] = e, text = (v) => { v = open(v); return JSON.stringify(v) }
  if (what === 'game') return `${rest[0]}(${rest.slice(1).map(text).join(', ')})`
  if (what === 'gives') return `gives ${text(rest[0])}`
  if (what === 'log') return `writes ${text(rest[1])}`
  if (what === 'throws') return `throws ${rest.join(': ')}`
  if (what === 'unhandled') return `throws ${rest.join(': ')}, which nobody catches`
  return `stops: ${rest.join(': ')}`
}

// test -> steps -> events; the first step is the start of the script.
function parse(text) {
  const tests = []
  for (const line of text.split('\n')) {
    if (!line) continue
    const e = JSON.parse(line), last = tests.at(-1)
    if (e[0] === 'test') tests.push([[]])
    else if (e[0] === 'step') last.push([])
    else if (e[0] === 'at') last.at(-1).at(-1).place = `${e[1].replace(/^\.\//, '')}:${e[2]}`
    else last.at(-1).push(e)
  }
  return tests
}

function expectations(tests, trace) {
  const wrong = []
  tests.tests.forEach((t, i) => t.steps.forEach((s, j) => {
    const events = trace[i]?.[j + 1] ?? [], where = `${t.name ?? 'test ' + (i + 1)}, step ${j + 1}`
    // An error after an await has no caller. It counts as one of this step.
    const end = events.find(e => e[0] === 'unhandled') ?? events.at(-1)
    if (s.throws !== undefined ? !['throws', 'unhandled'].includes(end?.[0]) || !end.slice(1).join(': ').includes(s.throws) : s.gives !== undefined ? end?.[0] !== 'gives' || apart(cross({ is: 'any' }, s.gives), end[1]) === 2 : end?.[0] !== 'gives')
      wrong.push(`${where}: should ${s.throws !== undefined ? 'throw ' + s.throws : s.gives !== undefined ? 'give ' + JSON.stringify(s.gives) : 'end well'} and ${say(end)}`)
    let at = 0
    for (const [name, ...a] of s.game ?? []) {
      while (at < events.length && !(events[at][0] === 'game' && events[at][1] === name && a.every((v, k) => apart(cross({ is: 'any' }, v), events[at][k + 2] ?? null) < 2))) at++
      if (at++ >= events.length) wrong.push(`${where}: should call ${name}(${a.map(v => JSON.stringify(v)).join(', ')})${events.some(e => e[1] === name) ? ' and calls ' + events.filter(e => e[1] === name).map(say).join(', ') : ''}`)
    }
  }))
  return wrong
}

/** Plays the tests everywhere. { differences, digits, wrong, times, missing } */
export async function check(got, wasm, tests) {
  const p = plan(tests, got.functions)
  if (p.wrong.length) return { differences: [], digits: [], wrong: p.wrong, times: {}, missing: [] }
  fs.mkdirSync(cache, { recursive: true })
  const folder = fs.mkdtempSync(path.join(cache, 'run.')), file = (n) => path.join(folder, n), { dll, engine } = player(), times = {}
  fs.writeFileSync(file('plan.json'), JSON.stringify(p)); fs.writeFileSync(file('modules.json'), JSON.stringify({ ...got.modules, host: hostText(got.functions) })); fs.writeFileSync(file('script.wasm'), wasm)
  const play = async (name, program, ...a) => {
    const t = performance.now()
    let text
    try { text = (await run(program, a, { maxBuffer: 1 << 28, timeout: 120000, env: { ...process.env, TZ: 'Etc/GMT+5', NODE_NO_WARNINGS: '1' } })).stdout }
    catch (e) { throw new Error(`${name} does not run: ${(e.stderr || e.message).slice(0, 500)}`) }
    times[name] = Math.round(performance.now() - t)
    return [name, parse(text)]
  }
  const js = path.join(here, 'check/play.mjs'), jz = !WebAssembly.Module.imports(new WebAssembly.Module(wasm)).some(i => i.module === 'scriptc'), core = jz ? 'JZ on WasmCore' : 'scriptc on WasmCore'
  const all = Object.fromEntries(await Promise.all([
    play('Node', process.execPath, '--experimental-vm-modules', js, 'text', file('plan.json'), file('modules.json')),
    play(core, 'dotnet', dll, 'core', file('plan.json'), file('script.wasm')),
    ...(jz ? [play('JZ on V8', process.execPath, js, 'jz', file('plan.json'), file('script.wasm'))] : []),
    ...(engine ? [play('our JavaScript engine', 'dotnet', dll, 'engine', file('plan.json'), file('modules.json'))] : []),
  ]))
  fs.rmSync(folder, { recursive: true })
  const differences = [], digits = [], node = all.Node
  p.tests.forEach((t, i) => {
    for (const [name, trace] of Object.entries(all)) {
      if (name === 'Node') continue
      // After the first difference of a test the rest says nothing new.
      search: for (let j = 0; j < Math.max(node[i].length, trace[i]?.length ?? 0); j++) {
        const a = node[i][j] ?? [], b = trace[i]?.[j] ?? []
        for (let k = 0; k < Math.max(a.length, b.length); k++) {
          const x = a[k], y = b[k], far = !x || !y || x.length !== y.length ? 2 : x[0] === 'breaks' && y[0] === 'breaks' ? 0 : Math.max(...x.map((v, n) => apart(v, y[n])))
          if (far === 0) continue
          const one = { engine: name, test: t.name, step: j, at: x?.place ?? a.slice(0, k).findLast(e => e.place)?.place, node: say(x), other: say(y) }
          if (far === 1) digits.push(one)
          else { differences.push(one); break search }
        }
      }
    }
  })
  return { differences, digits, wrong: expectations(tests, all[core]), times, missing: engine ? [] : ['our JavaScript engine: projects/csharp-js-engine is not beside this project; JS_ENGINE names the folder of its sources'], all }
}

/** What a difference means for the author. */
export function verdict(differences) {
  const by = (name) => differences.filter(d => d.engine === name).map(d => d.test + d.step + d.other).join('|')
  const core = by('JZ on WasmCore'), v8 = by('JZ on V8'), own = by('our JavaScript engine')
  const out = []
  if (core && core === v8) out.push('JZ compiles this otherwise than JavaScript is. Write the line in another way.')
  else if (core || v8) out.push('JZ\'s module does one thing on WasmCore and another on V8: a fault of WasmCore, of csharp/JzScript.cs or of JZ\'s own bridge. Please report it with this script.')
  if (by('scriptc on WasmCore')) out.push('scriptc compiles this otherwise than JavaScript is, or WasmCore or csharp/ScriptcScript.cs has a fault.')
  if (own) out.push('Our JavaScript engine differs from Node: a fault of csharp-js-engine, or something that the standard leaves open.')
  return out
}

if (process.argv[1] && import.meta.url === pathToFileURL(fs.realpathSync(process.argv[1])).href) {
  const { values, positionals } = parseArgs({ allowPositionals: true, options: { game: { type: 'string' }, module: { type: 'string' } } })
  if (positionals.length < 1 || positionals.length > 2) { console.error('check.mjs SCRIPT [TESTS] [--game game.d.ts] [--module FILE]'); process.exit(2) }
  const [script, file = script.replace(/\.[cm]?[jt]s$/, '') + '.test.json'] = positionals
  const got = bundle(script, values.game, !values.module || !fs.readFileSync(values.module).includes('scriptc_alloc'))
  show(got.messages)
  if (!got.modules) process.exit(1)
  const made = values.module ? { wasm: fs.readFileSync(values.module), messages: [] } : build(got)
  show(made.messages)
  if (!made.wasm || made.messages.some(m => m.level === 'error')) process.exit(1)
  const tests = JSON.parse(fs.readFileSync(file, 'utf8')), r = await check(got, made.wasm, tests)
  for (const d of r.differences) console.log(`DIFFERENT ${d.test}, ${d.step ? 'step ' + d.step : 'start'}${d.at ? `, ${d.at}` : ''}\n  Node: ${d.node}\n  ${d.engine}: ${d.other}`)
  for (const d of r.digits) console.log(`last digits ${d.test}, step ${d.step}${d.at ? `, ${d.at}` : ''}: Node ${d.node}, ${d.engine} ${d.other}`)
  for (const w of r.wrong) console.log(`WRONG ${w}`)
  for (const m of r.missing) console.log(`NOT TRIED ${m}`)
  for (const v of verdict(r.differences)) console.log(v)
  const bad = r.differences.length + r.wrong.length
  if (!bad) console.log(`${tests.tests.length} tests give the same on ${Object.keys(r.all).join(', ')}.${r.missing.length ? '' : ' The script can go to players.'}`)
  process.exit(bad ? 1 : 0)
}
