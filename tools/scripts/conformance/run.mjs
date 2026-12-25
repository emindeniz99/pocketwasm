#!/usr/bin/env node
// run.mjs own|262|builtins [--jobs N] [--only NAME,NAME] [--out FOLDER] [--core FOLDER]: JZ's own tests, or the part of test262 that JZ takes, once with its modules on V8 and once on WasmCore, and what differs.
// --core: the sources of another copy of the core, such as one with a repair. Its results stand beside those of this one.
// JZ is the folder of its repository at v1.0.3 with `npm ci --ignore-scripts` done; test262 comes by itself into it. A test that fails on V8 too is JZ's; one that fails only here is WasmCore's or this stand-in's.
import { execFileSync, spawn } from 'node:child_process'
import fs from 'node:fs'
import os from 'node:os'
import path from 'node:path'
import { fileURLToPath } from 'node:url'
import { parseArgs } from 'node:util'

const here = path.dirname(fileURLToPath(import.meta.url)), { values, positionals: [what] } = parseArgs({ allowPositionals: true, options: { jobs: { type: 'string' }, only: { type: 'string' }, out: { type: 'string' }, core: { type: 'string' } } })
const jz = process.env.JZ, jobs = +(values.jobs ?? os.availableParallelism()), out = path.resolve(values.out ?? path.join(process.env.TESTS ?? path.join(os.homedir(), '.cache/csharp-wasm-core-tests'), 'scripts/jz'))
if (!jz || !['own', '262', 'builtins'].includes(what)) { console.error('JZ=FOLDER run.mjs own|262|builtins [--jobs N] [--only NAME,NAME] [--out FOLDER] [--core FOLDER]'); process.exit(2) }
const addon = execFileSync(path.join(here, 'build.sh'), { encoding: 'utf8', env: { ...process.env, ...(values.core ? { CORE: values.core } : {}) } }).trim()
fs.mkdirSync(out, { recursive: true })
const ours = values.core ? 'other' : 'core'

const env = (core) => ({ ...process.env, TST_FORMAT: 'tap', NODE_NO_WARNINGS: '1', ...(core ? { ADDON: addon, NODE_OPTIONS: `--import ${path.join(here, 'webassembly.mjs')}` } : {}) })
// Runs a program with its output in a file; the file is only there when it ended.
const run = (core, name, args, minutes) => new Promise(done => {
  const file = path.join(out, `${core ? ours : 'v8'}-${name}.txt`)
  if (fs.existsSync(file)) return done(fs.readFileSync(file, 'utf8'))
  const part = fs.openSync(file + '.part', 'w'), child = spawn(process.execPath, ['--expose-gc', ...args], { cwd: jz, env: env(core), stdio: ['ignore', part, part] })
  const stop = setTimeout(() => child.kill('SIGKILL'), minutes * 60000)
  child.on('exit', (code, signal) => { clearTimeout(stop); fs.writeSync(part, `\n# ended ${signal ?? code}\n`); fs.closeSync(part); fs.renameSync(file + '.part', file); done(fs.readFileSync(file, 'utf8')) })
})

if (what === 'own') {
  const names = values.only?.split(',') ?? execFileSync(process.execPath, ['test/index.js', '--list'], { cwd: jz, encoding: 'utf8' }).split('\n').map(l => l.trim()).filter(l => fs.existsSync(path.join(jz, 'test', l + '.js')))
  const queue = names.flatMap(n => [[false, n], [true, n]]), texts = {}
  await Promise.all(Array.from({ length: jobs }, async () => { while (queue.length) { const [core, n] = queue.shift(); texts[(core ? 'core ' : 'v8 ') + n] = await run(core, n, ['test/index.js', n], 12) } }))
  const read = (text) => {
    const tests = new Map(), lines = text.split('\n')
    lines.forEach((l, i) => { const m = l.match(/^(not )?ok \d+ - (.*?)( # (skip|todo).*)?$/i); if (m) { let name = m[2]; while (tests.has(name)) name += "'"; tests.set(name, m[1] ? 'fails: ' + lines.slice(i + 1, i + 12).join(' ').replace(/\s+/g, ' ').slice(0, 300) : m[3] ? 'skipped' : 'passes') } })
    return { tests, ended: text.match(/# ended (\S+)\s*$/)?.[1] }
  }
  const count = { files: names.length, passBoth: 0, failBoth: 0, onlyCoreFails: 0, onlyV8Fails: 0, notReached: 0, skipped: 0 }, only = []
  for (const n of names) {
    const a = read(texts['v8 ' + n]), b = read(texts['core ' + n])
    if (b.ended !== a.ended && !['0', '1'].includes(b.ended)) only.push(`${n}: ended with ${b.ended}, on V8 with ${a.ended}`)
    for (const [name, x] of a.tests) {
      const y = b.tests.get(name)
      if (x === 'skipped') count.skipped++
      else if (y === undefined) { count.notReached++; only.push(`${n}: ${name}: not reached`) }
      else if (x === 'passes' && y === 'passes') count.passBoth++
      else if (x === 'passes') { count.onlyCoreFails++; only.push(`${n}: ${name}: ${y}`) }
      else if (y === 'passes') count.onlyV8Fails++
      else count.failBoth++
    }
  }
  fs.writeFileSync(path.join(out, ours + '-only-own.list'), only.join('\n') + '\n')
  console.log(JSON.stringify(count), `\n${only.length} lines in ${path.join(out, ours + '-only-own.list')}`)
} else {
  const program = what === '262' ? 'test/test262.js' : 'test/test262-builtins.js', a = [program, `--jobs=${jobs}`, ...(values.only ? [`--filter=${values.only}`] : [])]
  const texts = [await run(false, what, a, 120), await run(true, what, a, 240)]
  const part = (text) => { const get = (n) => +(text.match(new RegExp(`^  ${n}:\\s+(\\d+)`, 'm'))?.[1] ?? NaN); return { pass: get('Pass'), fail: get('Fail'), skip: get('Skip'), xfail: get('Xfail'), rejected: get('Neg-reject') } }
  // The names of what fails, expected by JZ or not.
  const failing = (text) => new Map([...text.matchAll(/^  [✗x⊘] (\S+?\.js)(.*)$/gm)].map(m => [m[1], m[2]]))
  const [v8, core] = texts.map(failing), only = [...core].filter(([n]) => !v8.has(n)).map(([n, why]) => n + why)
  fs.writeFileSync(path.join(out, `${ours}-only-${what}.list`), only.join('\n') + '\n')
  console.log('V8      ', JSON.stringify(part(texts[0])), '\n' + (values.core ?? 'WasmCore'), JSON.stringify(part(texts[1])), `\n${only.length} fail only on WasmCore: ${path.join(out, `${ours}-only-${what}.list`)}`)
}
