// node speed.mjs FOLDER...: how long panels that build.mjs made take in Chromium: until all is ready, and for scripts in our engine. The best of three.
import fs from 'node:fs'
import http from 'node:http'
import { createRequire } from 'node:module'
import path from 'node:path'
const { chromium } = createRequire(import.meta.url)('playwright'), types = { '.html': 'text/html', '.js': 'text/javascript', '.wasm': 'application/wasm', '.json': 'application/json' }
const scripts = {
  'the sample offer, 3 tests': null,
  'numbers, 10 million rounds': ['export function start(): number { let n = 0; for (let i = 0; i < 1e7; i++) n = (n * 31 + i) % 1000003; return n }'],
  'lists and texts, 20,000 objects': ['export function start(): number { const all: { id: number; name: string }[] = []; for (let i = 0; i < 20000; i++) all.push({ id: i, name: "thing " + i }); return JSON.stringify(all.filter(a => a.id % 3 === 0).map(a => a.name.split(" ")[1])).length }'],
}
const browser = await chromium.launch()
for (const root of process.argv.slice(2)) {
  const server = http.createServer((q, r) => { const f = path.join(root, q.url === '/' ? 'index.html' : q.url); if (!fs.existsSync(f)) return r.writeHead(404).end(); r.writeHead(200, { 'content-type': types[path.extname(f)] ?? 'application/octet-stream' }).end(fs.readFileSync(f)) })
  await new Promise(yes => server.listen(0, '127.0.0.1', yes))
  const size = fs.readdirSync(path.join(root, '_framework')).filter(f => f.endsWith('.br')).reduce((n, f) => n + fs.statSync(path.join(root, '_framework', f)).size, 0)
  let ready = Infinity, page
  for (let i = 0; i < 3; i++) { await page?.close(); page = await browser.newPage(); const t = performance.now(); await page.goto(`http://127.0.0.1:${server.address().port}/`); await page.waitForFunction(() => document.documentElement.dataset.ready === 'yes'); ready = Math.min(ready, performance.now() - t) }
  console.log(`${root}: engine ${size} bytes with Brotli, ready after ${Math.round(ready)} ms`)
  await page.fill('#fuel', '10000')
  for (const [name, script] of Object.entries(scripts)) {
    if (script) for (const [id, text] of [['.cm-content', script[0]], ['#tests', '{ "tests": [{ "steps": [{ "call": "start" }] }] }']]) { const was = await page.evaluate(() => document.documentElement.dataset.compiled); if (id === '#tests') await page.evaluate(t => { const e = document.getElementById('tests'); e.value = t; e.dispatchEvent(new Event('input')) }, text); else await page.fill(id, text); await page.waitForFunction(w => document.documentElement.dataset.compiled !== w, was) }
    let best = Infinity
    for (let i = 0; i < 3; i++) {
      const ms = await page.evaluate(() => new Promise(yes => { const on = performance.now(), p = document.getElementById('checked'); new MutationObserver((_, o) => { if (p.dataset.passed) { o.disconnect(); yes(performance.now() - on) } }).observe(p, { attributes: true }); document.getElementById('check').click() }))
      best = Math.min(best, ms)
    }
    console.log(`  ${name}: ${Math.round(best)} ms (${await page.textContent('#checked')})`)
  }
  await page.close(); server.close()
}
await browser.close()
