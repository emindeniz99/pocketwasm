#!/usr/bin/env node
// check.mjs SCRIPT [TESTS] [--game game.d.ts] [--module FILE]: whether a script may go to players. TESTS is SCRIPT with .test.json without it.
// FILE is a module that is there already, of build.mjs or scriptc/build.mjs. Without it, JZ makes one.
// It plays the tests on JZ's module on PocketWasm, in Node, on the JavaScript engine in C#, and on JZ's module in V8, and says where they differ. Ends with 1 when they do, or when a test does not give what it says.
import { execFile, execFileSync } from 'node:child_process'
import fs from 'node:fs'
import os from 'node:os'
import path from 'node:path'
import { fileURLToPath, pathToFileURL } from 'node:url'
import { parseArgs, promisify } from 'node:util'
import { compare, expectations, lines, parse, plan } from './compare.mjs'
import { build, bundle, show } from './disk.mjs'
import { hostText } from './glue.mjs'

const here = path.dirname(fileURLToPath(import.meta.url)), cache = path.join(process.env.TESTS ?? path.join(os.homedir(), '.cache/pocketwasm-tests'), 'scripts')
const run = promisify(execFile)

/** The C# program that plays tests, built when a source is newer. engine: whether our JavaScript engine in C# is in it, which is not public yet: JS_ENGINE names the folder of its sources. missing says why it is not when somebody named it. */
export function player() {
  const project = path.join(here, 'check'), out = path.join(cache, 'player'), dll = path.join(out, 'check.dll'), mark = path.join(out, 'engine.json')
  const own = path.resolve(process.env.JS_ENGINE ?? path.join(cache, 'no-engine'))
  const newest = (folder) => Math.max(0, ...fs.readdirSync(folder).filter(f => /\.cs(proj)?$/.test(f)).map(f => fs.statSync(path.join(folder, f)).mtimeMs))
  const was = fs.existsSync(mark) && fs.existsSync(dll) ? JSON.parse(fs.readFileSync(mark, 'utf8')) : {}
  if (was.own === own && was.engine !== undefined && was.there === fs.existsSync(own) && fs.statSync(mark).mtimeMs >= Math.max(...[project, path.join(here, 'csharp'), path.join(here, '../../src/PocketWasm')].map(newest))) return { dll, engine: was.engine, missing: was.missing }
  const build = (engine) => {
    try { execFileSync('dotnet', ['build', project, '-c', 'Release', '-v', 'q', '-nologo', '-clp:NoSummary', `-p:JsEngine=${engine}`, '-o', out], { encoding: 'utf8', stdio: 'pipe' }) }
    catch (e) { return e.code === 'ENOENT' ? 'there is no dotnet in the PATH: the SDK of .NET 10' : [...new Set((e.stdout ?? e.message).split('\n').filter(l => /error/.test(l)))].slice(0, 5).join('\n') || 'dotnet build failed' }
  }
  fs.mkdirSync(out, { recursive: true })
  const there = fs.existsSync(own)
  let engine = there, missing = there || !process.env.JS_ENGINE ? null : `our JavaScript engine: there is no folder ${own}, which JS_ENGINE names`, wrong = build(own)
  // The copy of the engine can be older than this check. The other engines still say much.
  if (wrong && there) { engine = false; missing = `our JavaScript engine: ${own} does not fit this check, a newer copy may: ${wrong.split('\n')[0].replace(/^.*?error/, 'error')}`; wrong = build(path.join(out, 'none')) }
  if (wrong) throw new Error('the C# program does not build:\n' + wrong)
  fs.writeFileSync(mark, JSON.stringify({ own, there, engine, missing }))
  return { dll, engine, missing }
}

/** Plays the tests everywhere. { differences, digits, wrong, times, missing, first }
 * limits: { steps, megabytes } of the game, for JZ on PocketWasm. Without them it has those of JzScript.
 * own: the module as JZ made it, for V8: that for the game has no notes for JZ's bridge.
 * node: whether the text runs in Node too. Node keeps nobody in: false for scripts of somebody whom you would not give this computer. Then the text runs only on our JavaScript engine, which does. */
export async function check(got, wasm, tests, { node = true, limits, own: ofJz = wasm } = {}) {
  const p = { ...plan(tests, got.functions), limits }
  if (p.wrong.length) return { differences: [], digits: [], wrong: p.wrong, times: {}, missing: [] }
  fs.mkdirSync(cache, { recursive: true })
  const folder = fs.mkdtempSync(path.join(cache, 'run.')), file = (n) => path.join(folder, n), { dll, engine, missing } = player(), times = {}
  fs.writeFileSync(file('plan.json'), JSON.stringify(p)); fs.writeFileSync(file('modules.json'), JSON.stringify({ ...got.modules, host: hostText(got.functions) })); fs.writeFileSync(file('script.wasm'), wasm); fs.writeFileSync(file('own.wasm'), ofJz)
  const play = async (name, program, ...a) => {
    const t = performance.now()
    let text
    try { text = (await run(program, a, { maxBuffer: 1 << 28, timeout: 120000, env: { ...process.env, TZ: 'Etc/GMT+5', NODE_NO_WARNINGS: '1' } })).stdout }
    catch (e) { throw new Error(`${name} does not run: ${(e.stderr || e.message).slice(0, 500)}`) }
    times[name] = Math.round(performance.now() - t)
    const trace = parse(text, got.names)
    // Seen once, on a computer with much other work: an answer without all tests, which ended in the middle of comparing.
    if (trace.length !== p.tests.length) throw new Error(`${name} told of ${trace.length} of ${p.tests.length} tests, in ${text.length} letters that end with: ${text.slice(-200)}`)
    return [name, trace]
  }
  const js = path.join(here, 'check/play.mjs'), jz = !WebAssembly.Module.imports(new WebAssembly.Module(wasm)).some(i => i.module === 'scriptc'), core = jz ? 'JZ on PocketWasm' : 'scriptc on PocketWasm'
  // A file that was made before has no notes any more, and V8 cannot take it.
  const forV8 = jz && WebAssembly.Module.customSections(new WebAssembly.Module(ofJz), 'jz:hostabi').length > 0
  // An event that reaches a limit of the game ends here: the others have none, and could run without an end.
  const own = limits && [core, (await play(core, 'dotnet', dll, 'core', file('plan.json'), file('script.wasm')))[1]]
  if (own?.[1].flat(2).some(e => e[0] === 'breaks' && e[1] === 'Limit')) { fs.rmSync(folder, { recursive: true }); return { differences: [], digits: [], first: null, wrong: expectations(tests, own[1]), times, missing: [], all: { [core]: own[1] } } }
  const all = Object.fromEntries(await Promise.all([
    ...(node ? [play('Node', process.execPath, '--experimental-vm-modules', js, 'text', file('plan.json'), file('modules.json'))] : []),
    own ?? play(core, 'dotnet', dll, 'core', file('plan.json'), file('script.wasm')),
    ...(forV8 ? [play('JZ on V8', process.execPath, js, 'jz', file('plan.json'), file('own.wasm'))] : []),
    ...(!engine ? [] : [play('our JavaScript engine', 'dotnet', dll, 'engine', file('plan.json'), file('modules.json'))]),
  ]))
  fs.rmSync(folder, { recursive: true })
  // What the others are compared with: the text, not the module.
  const first = node ? 'Node' : engine ? 'our JavaScript engine' : null
  return { ...(first ? compare(p, all, first) : { differences: [], digits: [] }), first, wrong: expectations(tests, all[core]), times, missing: [...(missing ? [missing] : []), ...(jz && !forV8 ? ['V8: this module is for a game and has no notes for JZ on V8. Without --module it is compared too'] : [])], all }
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
  const tests = JSON.parse(fs.readFileSync(file, 'utf8')), r = await check(got, made.wasm, tests, { own: made.own })
  const bad = r.differences.length + r.wrong.length
  for (const line of lines(r)) console.log(line)
  if (!bad) console.log(`${tests.tests.length} tests give the same on ${Object.keys(r.all).join(', ')}.${r.missing.length ? '' : ' The script can go to players.'}`)
  process.exit(bad ? 1 : 0)
}
