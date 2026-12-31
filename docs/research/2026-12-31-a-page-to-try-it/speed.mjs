// node speed.mjs FOLDER...: five runs of two examples in each page that tools/page/build.mjs made, in Chromium by Playwright, from the press of Run to the result.
import fs from 'node:fs'
import http from 'node:http'
import { createRequire } from 'node:module'
import os from 'node:os'
import path from 'node:path'
const { chromium } = createRequire(import.meta.url)('playwright'), types = { '.html': 'text/html', '.js': 'text/javascript', '.wasm': 'application/wasm' }
for (const folder of process.argv.slice(2)) {
  const server = http.createServer((q, r) => { const f = path.join(folder, path.normalize(q.url === '/' ? '/index.html' : q.url)); if (!fs.existsSync(f)) return r.writeHead(404).end(); r.writeHead(200, { 'content-type': types[path.extname(f)] ?? 'application/json' }).end(fs.readFileSync(f)) })
  await new Promise(yes => server.listen(0, '127.0.0.1', yes))
  const browser = await chromium.launch(), page = await browser.newPage(); await page.goto(`http://127.0.0.1:${server.address().port}/`); await page.waitForSelector('html[data-ready]')
  for (const name of ['A price for a player', 'An endless loop']) {
    const all = []
    for (let i = 0; i < 5; i++) {
      await page.click(`#examples >> text="${name}"`)
      all.push(await page.evaluate(() => new Promise(yes => { const said = document.getElementById('said'), begun = performance.now(); new MutationObserver((_, o) => { if (said.dataset.ended) { o.disconnect(); yes(Math.round(performance.now() - begun)) } }).observe(said, { attributes: true }); document.getElementById('run').click() })))
    }
    console.log(`${path.basename(folder)}, ${name}: ${all.join(' ')} ms, load ${os.loadavg()[0].toFixed(1)}`)
  }
  await browser.close(); server.close()
}
