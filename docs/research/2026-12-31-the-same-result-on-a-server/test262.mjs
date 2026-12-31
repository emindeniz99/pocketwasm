// test262.mjs OUT TEST262 COUNT: so many files of the official JavaScript tests as scripts, in .NET and in engine.wasm in Node, and each byte of the answers compared. OUT is that of tools/server/build.sh, TEST262 a copy of github.com/tc39/test262.
import { execFileSync } from 'node:child_process'
import fs from 'node:fs'
import os from 'node:os'
import path from 'node:path'
import { PocketWasm } from '../../../samples/server/worker/pocketwasm.mjs'
const [out, root, count] = process.argv.slice(2), text = (...p) => fs.readFileSync(path.join(...p), 'utf8')
const all = fs.readdirSync(path.join(root, 'test'), { recursive: true }).filter(f => f.endsWith('.js') && !f.includes('_FIXTURE') && !/^(intl402|staging)/.test(f)).sort(), step = Math.max(1, Math.floor(all.length / count))
const base = text(root, 'harness/assert.js') + text(root, 'harness/sta.js') + 'globalThis.print = console.log; globalThis.$262 = { global: globalThis, evalScript: s => (0, eval)(s) };\n'
const w = fs.mkdtempSync(path.join(os.tmpdir(), 'test262.')); fs.mkdirSync(w + '/ask'); fs.mkdirSync(w + '/net')
const picked = all.filter((_, i) => i % step === 0), jobs = picked.map((f, i) => {
  const s = text(root, 'test', f), includes = /includes:\s*\[([^\]]*)\]/.exec(s)?.[1].split(',').map(x => x.trim()) ?? []
  const script = (/flags:.*raw/.test(s) ? '' : (/flags:.*onlyStrict/.test(s) ? '"use strict";\n' : '') + base + includes.map(h => { try { return text(root, 'harness', h) } catch { return '' } }).join('\n')) + s
  const q = { language: 'js', name: 'script.js', arguments: [], clock: 1798719063250, seed: 5, steps: 2e7, megabytes: 32 }
  fs.writeFileSync(`${w}/ask/${i}.ask`, Buffer.concat([Buffer.from(JSON.stringify(q) + '\n'), Buffer.from(script)])); return { f, q: { ...q, script } }
})
execFileSync('dotnet', [path.join(out, 'net/engine.dll'), w + '/ask', w + '/net'])
const p = new PocketWasm(new WebAssembly.Module(fs.readFileSync(path.join(out, 'engine.wasm')))); let same = 0, other = 0, good = 0
jobs.forEach(({ f, q }, i) => { let got; try { got = p.run(q) } catch (e) { got = 'BROKE ' + e } const net = fs.readFileSync(`${w}/net/${i}.json`, 'utf8'); good += !net.includes('"error"'); if (got === net) same++; else if (other++ < 15) console.log('DIFFERENT', f, '\n ', net.slice(0, 300), '\n ', got.slice(0, 300)) })
console.log(`${jobs.length} files: ${same} the same, ${other} different; ${good} ended without an error; memory ${p.memory >> 20} MB`)
fs.rmSync(w, { recursive: true })
