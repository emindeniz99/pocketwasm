import fs from 'node:fs'
const load = (f, i = {}) => new WebAssembly.Instance(new WebAssembly.Module(fs.readFileSync(f)), i).exports
const p = load(process.argv[2], { game: { say: (at, n) => (console.log('  the plugin says: ' + Buffer.from(p.memory.buffer, at, n)), 0) } })
console.log('  add(2, 3) = ' + p.add(2, 3)); try { p.div(1, 0) } catch (e) { console.log('  div(1, 0): ' + e.message) }
for (const n of ['fib', 'objects', 'loop']) { const x = load(process.argv[3] + `/jz-${n}.wasm`); let b = 1e9, r; for (let i = 0; i < 20; i++) { const t = performance.now(); r = x.run(); b = Math.min(b, performance.now() - t) } console.log(`  ${n.padEnd(8)} ${b.toFixed(1)} ms, result ${r}`) }
