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
import { compare, expectations, lines, parse, plan } from './compare.mjs'
import { build } from './compile.mjs'
import { bundle, show } from './disk.mjs'
import { hostText } from './glue.mjs'

const here = path.dirname(fileURLToPath(import.meta.url)), cache = path.join(process.env.TESTS ?? path.join(os.homedir(), '.cache/csharp-wasm-core-tests'), 'scripts')
const run = promisify(execFile)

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
  return { ...compare(p, all), wrong: expectations(tests, all[core]), times, missing: engine ? [] : ['our JavaScript engine: projects/csharp-js-engine is not beside this project; JS_ENGINE names the folder of its sources'], all }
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
  const bad = r.differences.length + r.wrong.length
  for (const line of lines(r)) console.log(line)
  if (!bad) console.log(`${tests.tests.length} tests give the same on ${Object.keys(r.all).join(', ')}.${r.missing.length ? '' : ' The script can go to players.'}`)
  process.exit(bad ? 1 : 0)
}
