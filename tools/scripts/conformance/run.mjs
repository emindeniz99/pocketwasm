#!/usr/bin/env node
// run.mjs own|262|builtins [--jobs N] [--only NAME,NAME] [--out FOLDER] [--core FOLDER]: JZ's own tests, or the part of test262 that JZ takes, with its modules on WasmCore. What fails runs again on V8.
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
const ours = values.core ? 'other' : 'core', shim = path.join(out, 'webassembly.mjs')
// A copy, so that a change of the file does not reach a run that has begun.
fs.copyFileSync(path.join(here, 'webassembly.mjs'), shim)

const env = (core) => ({ ...process.env, TST_FORMAT: 'tap', NODE_NO_WARNINGS: '1', ...(core ? { ADDON: addon, NODE_OPTIONS: `--import ${shim}` } : {}) })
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
  const read = (text) => {
    const tests = new Map(), lines = text.split('\n')
    lines.forEach((l, i) => { const m = l.match(/^(not )?ok \d+ - (.*?)( # (skip|todo).*)?$/i); if (m) { let name = m[2]; while (tests.has(name)) name += "'"; tests.set(name, m[1] ? 'fails: ' + lines.slice(i + 1, i + 12).join(' ').replace(/\s+/g, ' ').slice(0, 300) : m[3] ? 'skipped' : 'passes') } })
    return { tests, ended: text.match(/# ended (\S+)\s*$/)?.[1] }
  }
  const queue = [...names], count = { files: names.length, pass: 0, skipped: 0, failOnV8Too: 0, failHereOnly: 0, notReached: 0 }, only = []
  await Promise.all(Array.from({ length: jobs }, async () => {
    while (queue.length) {
      const n = queue.shift(), b = read(await run(true, n, ['test/index.js', n], 12))
      const bad = [...b.tests].filter(([, y]) => y.startsWith('fails'))
      for (const [, y] of b.tests) if (y === 'passes') count.pass++; else if (y === 'skipped') count.skipped++
      if (!bad.length && b.ended === '0') continue
      const a = read(await run(false, n, ['test/index.js', n], 12))
      for (const [name, y] of bad) if (a.tests.get(name) === 'passes') { count.failHereOnly++; only.push(`${n}: ${name}: ${y}`) } else count.failOnV8Too++
      for (const [name] of a.tests) if (!b.tests.has(name)) { count.notReached++; only.push(`${n}: ${name}: not reached, ended with ${b.ended}`) }
    }
  }))
  fs.writeFileSync(path.join(out, ours + '-only-own.list'), only.sort().join('\n') + '\n')
  console.log(JSON.stringify(count), `\n${only.length} lines in ${path.join(out, ours + '-only-own.list')}`)
} else {
  const program = what === '262' ? 'test/test262.js' : 'test/test262-builtins.js', filter = (f) => f ? [`--filter=${f}`] : []
  const text = await run(true, what + (values.only ? '-' + values.only.replaceAll('/', '_') : ''), [program, `--jobs=${jobs}`, ...filter(values.only)], 240)
  const get = (n) => +(text.match(new RegExp(`^  ${n}:\\s+(\\d+)`, 'm'))?.[1] ?? NaN)
  // The names of what fails, and of what fails as JZ expects on V8.
  const lines = (text, sign) => [...text.matchAll(new RegExp(`^  ${sign} (\\S+?\\.js)(.*)$`, 'gm'))].map(m => [m[1], m[2]])
  const failing = lines(text, '[✗x]'), queue = [...failing], only = [], both = []
  await Promise.all(Array.from({ length: jobs }, async () => {
    while (queue.length) {
      const [name, why] = queue.shift(), v8 = await run(false, what + '-' + name.replaceAll('/', '_'), [program, '--jobs=1', ...filter(name)], 5)
      ;(lines(v8, '[✗x]').length ? both : only).push(name + why)
    }
  }))
  fs.writeFileSync(path.join(out, `${ours}-only-${what}.list`), only.sort().join('\n') + '\n')
  console.log(JSON.stringify({ pass: get('Pass'), fail: get('Fail'), skip: get('Skip'), expectedToFail: get('Xfail'), rejected: get('Neg-reject'), failHereOnly: only.length, failOnV8Too: both.length }), `\n${path.join(out, `${ours}-only-${what}.list`)}`)
}
