// node wait.mjs FOLDER: how long somebody waits for the editor beside the games of tools/page, in Chromium by Playwright and three times: from the first letters to the words, for the next words, and from the switch to Monaco. FOLDER: made by tools/page/build.mjs with --game.
import fs from 'node:fs'
import http from 'node:http'
import { createRequire } from 'node:module'
import os from 'node:os'
import path from 'node:path'

const { chromium } = createRequire(import.meta.url)('playwright'), root = path.resolve(process.argv[2]), types = { '.html': 'text/html', '.js': 'text/javascript', '.css': 'text/css', '.wasm': 'application/wasm' }
const server = http.createServer((q, r) => { const f = path.join(root, path.normalize(q.url)); if (!fs.existsSync(f)) return r.writeHead(404).end(); r.writeHead(200, { 'content-type': types[path.extname(f)] ?? 'application/octet-stream' }).end(fs.readFileSync(f)) })
await new Promise(yes => server.listen(0, '127.0.0.1', yes))
const browser = await chromium.launch({ args: ['--use-gl=angle', '--use-angle=swiftshader', '--enable-unsafe-swiftshader'] }), all = { words: [], next: [], monaco: [] }
for (let i = 0; i < 3; i++) {
  const page = await (await browser.newContext({ viewport: { width: 1280, height: 800 } })).newPage(), time = async (what, run, selector) => { const t = performance.now(); await run(); await page.waitForSelector(selector); all[what].push(Math.round(performance.now() - t)) }
  await page.goto(`http://127.0.0.1:${server.address().port}/game/index.html`); await page.waitForSelector('[role=tab]', { timeout: 120000 }); await page.waitForTimeout(1500)
  await page.click('.cm-line >> nth=2'); await page.keyboard.press('End'); await page.keyboard.press('Enter')
  await time('words', () => page.keyboard.type('stage.'), '.cm-tooltip-autocomplete li')
  await page.keyboard.press('Escape'); await page.keyboard.press('Backspace'); await page.waitForTimeout(500)
  await time('next', () => page.keyboard.type('.'), '.cm-tooltip-autocomplete li')
  await time('monaco', () => page.click('.choice input'), '.view-line'); await page.context().close()
}
console.log(JSON.stringify(all), `milliseconds, with a load of ${os.loadavg()[0].toFixed(1)} on ${os.cpus().length} cores`); await browser.close(); server.close()
