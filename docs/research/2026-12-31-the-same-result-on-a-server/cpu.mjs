// cpu.mjs WORKERD ENGINE: how much processor time the Worker of samples/server/worker takes for a request, as Linux counts it for the thread that runs it, and until a new process answers. WORKERD is the program of the package @cloudflare/workerd-linux-64 below samples/server/worker/node_modules. Needs `pnpm install --frozen-lockfile` in tools/scripts.
// Each case has a new process of its own, three times, with 60 requests: the first one, the middle of the next nine, the middle of the last 30. In brackets the best of all.
import { spawn } from 'node:child_process'
import fs from 'node:fs'
import os from 'node:os'
import path from 'node:path'
import { fileURLToPath } from 'node:url'
import { events } from '../../../tools/server/test/cases.mjs'

const [workerd, engine] = process.argv.slice(2), root = path.join(path.dirname(fileURLToPath(import.meta.url)), '../../..'), files = ['worker.mjs', 'claim.mjs', 'pocketwasm.mjs', 'rules.lua'], work = fs.mkdtempSync(path.join(os.tmpdir(), 'cpu.')), address = 'http://127.0.0.1:8797'
for (const f of files) fs.copyFileSync(path.join(root, 'samples/server/worker', f), path.join(work, f))
fs.copyFileSync(engine, path.join(work, 'engine.wasm'))
// Nobody counts how often somebody asks here.
fs.writeFileSync(path.join(work, 'main.mjs'), "import worker from './worker.mjs'\nexport default { fetch: (r, env) => worker.fetch(r, { ...env, VISITORS: undefined }) }")
fs.writeFileSync(path.join(work, 'nothing.mjs'), "export default { fetch: () => new Response('{}') }")
const config = (modules) => `using Workerd = import "/workerd/workerd.capnp";
const config :Workerd.Config = ( services = [ (name = "main", worker = .w) ], sockets = [ (name = "http", address = "127.0.0.1:8797", http = (), service = "main") ] );
const w :Workerd.Worker = ( modules = [ ${modules.map(f => `(name = "${f}", ${f.endsWith('.lua') ? 'text' : f.endsWith('.wasm') ? 'wasm' : 'esModule'} = embed "${f}")`).join(', ')} ], compatibilityDate = "2026-12-01", bindings = [ (name = "PAGE", text = "x"), (name = "STEPS", json = "20000000"), (name = "MEGABYTES", json = "32") ] );`
fs.writeFileSync(path.join(work, 'worker.capnp'), config(['main.mjs', ...files, 'engine.wasm'])); fs.writeFileSync(path.join(work, 'nothing.capnp'), config(['nothing.mjs']))

const wait = (ms) => new Promise(r => setTimeout(r, ms)), middle = (all) => all.toSorted((a, b) => a - b)[all.length >> 1]
// Milliseconds on a processor so far, of the first thread: it runs the Worker.
const spent = (p) => +fs.readFileSync(`/proc/${p.pid}/task/${p.pid}/schedstat`, 'utf8').split(' ')[0] / 1e6
const ask = async (question, to = '/') => (await fetch(address + to, { method: 'POST', body: JSON.stringify(question) })).text()
async function start(name = 'worker') { const p = spawn(workerd, ['serve', path.join(work, name + '.capnp')], { stdio: 'ignore' }); for (;;) try { await fetch(address + '/x'); return p } catch { await wait(5) } }
const end = async (p) => { p.kill(); await new Promise(r => p.on('exit', r)) }

const example = (f) => fs.readFileSync(path.join(root, 'tools/page/examples', f), 'utf8'), js = (script, steps) => [{ language: 'js', script, steps }], made = Object.fromEntries(events().map(({ name, ...e }) => [name, [e]])), forever = example('4-loop.js'), slow = 'for (;;) (0, eval)("function f() { return 1 }")'
const cases = {
  'a price, JavaScript': js(example('1-price.js')), 'three players': js(example('2-players.js')), 'a class of the game': js(example('3-class.js')), 'a mistake': js(example('6-mistake.js')), 'too much memory': js(example('5-memory.js')), 'Lua': [{ language: 'lua', script: example('7-lua.lua') }], 'a claim': [{ level: 12, kills: 30, seconds: 80, gold: 540 }, '/claim'],
  'an endless loop, 0.5 million steps': js(forever, 5e5), 'the same, 1 million': js(forever, 1e6), 'the same, 20 million': js(forever, 2e7), 'the most expensive steps, 0.5 million': js(slow, 5e5), 'the same steps, 20 million': js(slow, 2e7),
  'event gift, 2 tests': made['event gift'], 'event offer, 3 tests': made['event offer'],
}
const starts = { nothing: [], worker: [] }
for (let i = 0; i < 9; i++) for (const name of Object.keys(starts)) { const p = await start(name); starts[name].push(spent(p)); await end(p) }
console.log(`until the first answer: ${middle(starts.worker).toFixed(0)} ms, and ${middle(starts.nothing).toFixed(0)} with a Worker that does nothing`)
for (const [name, question] of Object.entries(cases)) {
  const first = [], next = [], later = []; let best = Infinity
  for (let round = 0; round < 3; round++) {
    const p = await start(), all = []; await wait(200)
    for (let i = 0; i < 60; i++) { const before = spent(p), said = await ask(...question); if (said.startsWith('{"wrong"')) throw new Error(said); await wait(2); all.push(spent(p) - before) }
    await end(p); first.push(all[0]); next.push(middle(all.slice(1, 10))); later.push(middle(all.slice(30))); best = Math.min(best, ...all)
  }
  console.log(`${name.padEnd(40)} ${[first, next, later].map(a => middle(a).toFixed(1).padStart(6)).join(' ')}   (${best.toFixed(1)})`)
}
console.log(`with a load of ${os.loadavg()[0].toFixed(1)} on ${os.cpus().length} cores`)
fs.rmSync(work, { recursive: true })
