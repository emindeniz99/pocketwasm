// worker-ask.mjs answers|times WORKERD ENGINE FOLDER [TO]: starts workerd with worker.mjs and asks it each question over HTTP. A Worker has no clock while it computes, so the time is that of the whole request.
import { spawn } from 'node:child_process'
import fs from 'node:fs'
import os from 'node:os'
import path from 'node:path'
import { fileURLToPath } from 'node:url'

const [what, workerd, engine, folder, to] = process.argv.slice(2), here = path.dirname(fileURLToPath(import.meta.url)), url = 'http://127.0.0.1:8798/'
const work = fs.mkdtempSync(path.join(os.tmpdir(), 'worker.'))
for (const f of ['worker.mjs', 'pocketwasm.mjs', 'worker.capnp']) fs.copyFileSync(path.join(here, f), path.join(work, f))
fs.copyFileSync(engine, path.join(work, 'engine.wasm'))
const start = () => spawn(workerd, ['serve', path.join(work, 'worker.capnp')], { stdio: 'inherit' })
const ask = async (question) => { const r = await fetch(url, { method: 'POST', body: question }); return [await r.text(), r.headers.get('memory')] }
const up = async () => { for (let i = 0; i < 200; i++) try { await fetch(url, { method: 'POST', body: '{"do":"plugin","name":"x","function":"x"}' }); return } catch { await new Promise(r => setTimeout(r, 25)) } throw new Error('workerd does not answer') }
const files = fs.readdirSync(folder).filter(f => f.endsWith('.ask')).sort()
let one = start()
try {
  await up()
  for (const f of files) {
    const name = f.slice(0, -4), question = fs.readFileSync(path.join(folder, f))
    if (what === 'answers') { fs.writeFileSync(path.join(to, name + '.txt'), (await ask(question))[0]); continue }
    let first, best = 1e9, memory; const all = performance.now()
    for (let i = 0; i < 40 && (i < 2 || performance.now() - all < 3000); i++) { const t = performance.now(); memory = (await ask(question))[1]; const ms = performance.now() - t; first ??= ms; best = Math.min(best, ms) }
    console.log(`${name}\t${first.toFixed(1)}\t${best.toFixed(1)}\t${memory} MB`)
  }
} finally { one.kill(); fs.rmSync(work, { recursive: true }) }
