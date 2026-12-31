// What it costs that a script notes the line it runs: node script-lines.mjs. It prints size, size with Brotli and steps, without and with the notes.
import fs from 'node:fs'
import os from 'node:os'
import path from 'node:path'
import zlib from 'node:zlib'
import { fileURLToPath } from 'node:url'
import { check } from '../../../tools/scripts/check.mjs'
import { build } from '../../../tools/scripts/compile.mjs'
import { bundle } from '../../../tools/scripts/disk.mjs'

const samples = fileURLToPath(new URL('../../../samples/scripts/', import.meta.url)), folder = fs.mkdtempSync(path.join(os.tmpdir(), 'script-lines-'))
const own = {
  'a loop that counts': 'export function start(): number { let n = 0; for (let i = 0; i < 300000; i++) { n = (n + i * 7) % 1000003 } return n }',
  'objects and texts': 'interface T { id: string; n: number }\nexport function start(): string { const all: T[] = []; for (let i = 0; i < 2000; i++) all.push({ id: "t" + i, n: i % 17 }); const f = all.filter(t => t.n > 3).map(t => t.id + t.n); f.sort(); let s = 0; for (const x of f) s += x.length; return f[0]! + s }',
}
const all = ['offer', ...fs.readdirSync(samples + 'templates').filter(f => /^\w+\.ts$/.test(f)).map(f => 'templates/' + f.slice(0, -3))].filter(n => fs.existsSync(samples + n + '.test.json')).map(n => [n, samples + n + '.ts', JSON.parse(fs.readFileSync(samples + n + '.test.json'))])
Object.entries(own).forEach(([n, text], i) => { const f = path.join(folder, i + '.ts'); fs.writeFileSync(f, text); all.push([n, f, { tests: [{ steps: [{ call: 'start' }] }] }]) })
for (const [name, file, tests] of all) {
  const r = []
  for (const lines of [false, true]) {
    const got = bundle(file, samples + 'game.d.ts', true, lines), { wasm } = build(got), c = await check(got, wasm, tests, { limits: { steps: 2e9, megabytes: 16 } })
    r.push([wasm.length, zlib.brotliCompressSync(wasm).length, c.all['JZ on PocketWasm'].flat().reduce((n, x) => n + (x.steps ?? 0), 0)])
  }
  console.log(name.padEnd(24), ['bytes', 'brotli', 'steps'].map((what, i) => `${what} ${r[0][i]} ${r[1][i]} ${((r[1][i] / r[0][i] - 1) * 100).toFixed(1)} %`).join('   '))
}
fs.rmSync(folder, { recursive: true })
