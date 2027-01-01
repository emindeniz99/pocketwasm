#!/usr/bin/env node
// test.mjs OUT [--page FOLDER] [--worker ADDRESS] [--steps N] [--pictures FOLDER]: each case of cases.mjs in .NET, in the Worker and on the page: the same bytes. Then the limits of the Worker, and the button of the page.
// OUT is that of build.sh. FOLDER is a page that tools/page/build.mjs made with --server http://127.0.0.1:8787, for Chromium by Playwright. It is tried with the ceiling of 20 million. Without it the page is not tried.
// The Worker runs in workerd by wrangler, as Cloudflare runs it, on this computer. ADDRESS: one that is published already, in its place; then only the cases are played, and a minute more when it has enough of them.
// N: the ceiling of the Worker here, 20 million without it.
// Needs `pnpm install --frozen-lockfile` in tools/scripts and in samples/server/worker, and the SDK of .NET 10.
import { execFileSync, spawn } from 'node:child_process'
import fs from 'node:fs'
import http from 'node:http'
import { createRequire } from 'node:module'
import os from 'node:os'
import path from 'node:path'
import { fileURLToPath } from 'node:url'
import { parseArgs } from 'node:util'
import { PocketWasm } from '../../../samples/server/worker/pocketwasm.mjs'
import { visitor } from '../../../samples/server/worker/visitor.mjs'
import { ours, theirs } from '../../page/page/server.js'
import { cases, clock } from './cases.mjs'
import others, { until } from './worker.mjs'

const { values, positionals: [out] } = parseArgs({ allowPositionals: true, options: { page: { type: 'string' }, worker: { type: 'string' }, pictures: { type: 'string' }, steps: { type: 'string', default: '20000000' } } })
const here = path.dirname(fileURLToPath(import.meta.url)), sample = path.join(here, '../../../samples/server/worker'), work = fs.mkdtempSync(path.join(os.tmpdir(), 'server-test.'))
let right = 0, wrong = 0
const is = (what, good, got) => { if (good) right++; else { wrong++; console.log(`WRONG ${what}: ${String(got).slice(0, 900)}`) } }
const wait = (ms) => new Promise(r => setTimeout(r, ms)), all = cases()

// Where two texts begin to differ.
const apart = (a, b) => { let i = 0; while (i < a.length && a[i] === b[i]) i++; return `\n  ${JSON.stringify(a.slice(Math.max(0, i - 60), i + 120))}\n  ${JSON.stringify(b.slice(Math.max(0, i - 60), i + 120))}` }

// ---- what needs no Worker

for (const [one, other, same] of [
  ['192.0.2.7', '192.0.2.8', false], ['192.0.2.7', '::ffff:192.0.2.7', true], ['::ffff:192.0.2.7', '::ffff:192.0.2.8', false],
  ['2001:db8:1:2:3:4:5:6', '2001:db8:1:2:ffff::', true], ['2001:db8:1:2::', '2001:DB8:0001:2::9', true], ['2001:db8:1:2::1', '2001:db8:1:3::1', false], ['2001:db8::1', '2001:db8:0:0:7::', true], ['2001:db8::1', '2001:db8:0:1::1', false], ['::1', '::2', true], ['::1', '1::', false],
]) is(`${one} and ${other} are ${same ? 'one visitor' : 'two'}`, (visitor(one) === visitor(other)) === same, `${visitor(one)} ${visitor(other)}`)

if (!values.worker) {
  // The order of the tables of names depends on the secret, and no answer does.
  const module = new WebAssembly.Module(fs.readFileSync(path.join(out, 'engine.wasm'))), question = { language: 'js', script: '[Math.random(), Object.keys({ b: 1, a: 2 }), game.bag()]', clock, seed: 5, steps: 5e6, megabytes: 16 }
  const begun = (...secret) => { const e = new WebAssembly.Instance(module).exports; e.secret(...secret); e._initialize(); e.room(1); return Buffer.from(e.memory.buffer) }
  is('the same secret makes the same engine', begun(1, 2).equals(begun(1, 2))); is('and another one another', !begun(1, 2).equals(begun(1, 3)) && !begun(1, 2).equals(begun(4, 2)))
  const answers = [undefined, [1, 2], [0xffffffff, 0x80000000]].map(secret => new PocketWasm(module, secret).run(question)); is('no answer depends on the secret', new Set(answers).size === 1 && answers[0].includes('"result"'), answers.join())
}

// ---- the Worker

const port = 8787, address = values.worker ?? `http://127.0.0.1:${port}`
// The page stands on its own address, as on GitHub.
const site = http.createServer((q, r) => {
  const file = path.join(values.page ?? work, path.normalize(new URL(q.url, 'http://x').pathname.replace(/\/$/, '/index.html')))
  if (!fs.existsSync(file)) return r.writeHead(404).end()
  r.writeHead(200, { 'content-type': { '.html': 'text/html', '.js': 'text/javascript', '.css': 'text/css', '.wasm': 'application/wasm', '.json': 'application/json' }[path.extname(file)] ?? 'application/octet-stream' }).end(fs.readFileSync(file))
})
await new Promise(yes => site.listen(0, '127.0.0.1', yes))
const home = `http://127.0.0.1:${site.address().port}`
let worker
// together: how many requests all visitors together have in a minute. The cases here are more than the Worker allows. Each start counts for itself, for wrangler remembers.
async function start(together) {
  const settings = path.join(work, 'wrangler.jsonc'), text = fs.readFileSync(path.join(sample, 'wrangler.jsonc'), 'utf8').replace('"main": "', `"main": "${sample}/`)
  fs.writeFileSync(settings, text.replace(/("EVERYBODY", "namespace_id": )"\d+"(.*"limit": )\d+/, `$1"${1e5 + Math.floor(Math.random() * 1e9)}"$2${together}`))
  worker = spawn(process.execPath, [path.join(sample, 'node_modules/wrangler/bin/wrangler.js'), 'dev', '--config', settings, '--ip', '127.0.0.1', '--port', port, '--var', `PAGE:${home}`, 'STEPS:' + values.steps, 'SECRET:0123456789abcdef', '--show-interactive-dev-session=false'], { cwd: sample, detached: true, stdio: ['ignore', fs.openSync(path.join(work, 'worker.txt'), 'w'), 'ignore'], env: { ...process.env, CI: '1', WRANGLER_SEND_METRICS: 'false', WRANGLER_HIDE_BANNER: 'true' } })
  for (let i = 0; ; i++) { try { await fetch(address); break } catch { if (i > 240) throw new Error('the Worker does not start:\n' + fs.readFileSync(path.join(work, 'worker.txt'), 'utf8')); await wait(250) } }
}
async function stop() {
  process.kill(-worker.pid); await new Promise(yes => worker.exitCode === null && worker.signalCode === null ? worker.on('exit', yes) : yes()); worker = null
}
if (!values.worker) {
  // One of before would answer for this one.
  if (await fetch(address).catch(() => null)) throw new Error(`somebody answers at ${address} already`)
  fs.copyFileSync(path.join(out, 'engine.wasm'), path.join(sample, 'engine.wasm'))
  await start(1e6)
}
// Cloudflare writes the address of who asks into this header. Here each request comes from somebody else, so that nobody asks too often.
let people = 0
const post = (body, { to = '/', headers, ...more } = {}) => fetch(address + to, { method: 'POST', signal: AbortSignal.timeout(30000), body: typeof body === 'string' || body instanceof ReadableStream ? body : JSON.stringify(body), headers: { ...values.worker ? {} : { 'cf-connecting-ip': `10.0.${people >> 8}.${people++ & 255}` }, ...headers }, ...more })
async function ask({ name, net, page, at, ...question }) {
  for (;;) {
    const r = await post(question.event === undefined ? { name: 'script.' + question.language, ...question } : question).catch(e => e)
    if (r instanceof Error) return `no answer: ${r}`
    if (r.status !== 429 || !values.worker) return r.text()
    await wait(15000)
  }
}

let browser, most
try {
  // ---- .NET, the measure for the others, with the limits that this Worker has
  const { limit, megabytes: room } = JSON.parse(await ask({ language: 'js', script: '1' })); most = { steps: limit, megabytes: room }
  fs.mkdirSync(path.join(work, 'ask')); fs.mkdirSync(path.join(work, 'net'))
  all.forEach((c, i) => {
    const { event, tests, script, language, name, function: called, arguments: a, clock, seed, steps = most.steps, megabytes = most.megabytes } = c, at = { steps: Math.min(steps, event === undefined ? most.steps : most.steps / 5), megabytes: Math.min(megabytes, most.megabytes) }
    c.at = at
    const question = event === undefined ? { language, name: 'script.' + language, function: called, arguments: a ?? [], clock, seed, ...at } : { tests, steps: at.steps, allSteps: most.steps, megabytes: at.megabytes }
    fs.writeFileSync(path.join(work, 'ask', i + '.ask'), Buffer.concat([Buffer.from(JSON.stringify(question) + '\n'), event === undefined ? Buffer.from(script) : Buffer.from(event, 'base64')]))
  })
  execFileSync('dotnet', [path.join(out, 'net/engine.dll'), path.join(work, 'ask'), path.join(work, 'net')], { stdio: 'inherit' })
  all.forEach((c, i) => { c.net = fs.readFileSync(path.join(work, 'net', i + '.json'), 'utf8') })
  for (const c of all) is(`${c.name}: .NET understands it`, !c.net.startsWith('{"wrong"'), c.net)

  // ---- and the others

  for (const c of all) { const got = await ask(c); is(`${c.name}: the Worker gives the bytes of .NET`, got === c.net, apart(c.net, got)) }
  console.log(`${all.length} cases in .NET and in ${values.worker ?? 'workerd'}: ${right} right, ${wrong} wrong`)
  if (!values.worker) await others({ is, post, ask, all, home, most })
  if (values.page) browser = await import('./page.mjs').then(m => m.default({ is, all, address, home, apart, ours, theirs, most, pictures: values.pictures, playwright: createRequire(import.meta.url)('playwright') }))
  if (worker) { // Many visitors at once, each with an address of its own.
    await stop(); await start(5)
    const got = await until(5, () => post({ language: 'js', script: '1' })); is('all visitors together have an end too', !got, got)
  }
} finally {
  await browser?.close(); site.close()
  if (worker) await stop()
  fs.rmSync(work, { recursive: true })
}
console.log(`server: ${right} right, ${wrong} wrong`)
process.exit(wrong ? 1 : 0)
