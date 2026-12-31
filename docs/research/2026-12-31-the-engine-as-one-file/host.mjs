// host.mjs answers|times ENGINE FOLDER [TO]: asks engine.wasm each question of the folder, in Node.
import fs from 'node:fs'
import path from 'node:path'
import { PocketWasm } from './pocketwasm.mjs'

const [what, engine, folder, to] = process.argv.slice(2), now = () => performance.now(), t0 = now()
const module = new WebAssembly.Module(fs.readFileSync(engine)), t1 = now()
const make = () => new PocketWasm(module, name => name === 'coins' ? '120' : '1')
let p = make(); const t2 = now()
const files = fs.readdirSync(folder).filter(f => f.endsWith('.ask')).sort().map(f => [f.slice(0, -4), fs.readFileSync(path.join(folder, f))])
if (what === 'times') console.log(`compile\t${(t1 - t0).toFixed(1)}\ninstance and _initialize\t${(t2 - t1).toFixed(1)}`)
for (const [name, question] of files) {
  if (what === 'answers') { fs.writeFileSync(path.join(to, name + '.txt'), p.ask(question)); continue }
  let first, best = 1e9; const all = now(); p = make()
  for (let i = 0; i < 40 && (i < 2 || now() - all < 3000); i++) { const t = now(); p.ask(question); const ms = now() - t; first ??= ms; best = Math.min(best, ms) }
  console.log(`${name}\t${first.toFixed(1)}\t${best.toFixed(1)}\t${p.memory >> 20} MB`)
}
