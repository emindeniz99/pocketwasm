// film.mjs PANEL FOLDER: plays an offer from the template to the files in the panel that build.mjs made, and keeps it as FOLDER/panel-en.gif and panel-tr.gif, a picture for each step. Then what the player sees of five events: event-NAME-en.png and event-NAME-tr.png. Needs Playwright with Chromium, and ImageMagick.
import { execFileSync } from 'node:child_process'
import fs from 'node:fs'
import http from 'node:http'
import { createRequire } from 'node:module'
import os from 'node:os'
import path from 'node:path'
const { chromium } = createRequire(import.meta.url)('playwright'), [root, out] = process.argv.slice(2).map(p => path.resolve(p))
const types = { '.html': 'text/html', '.js': 'text/javascript', '.wasm': 'application/wasm', '.json': 'application/json' }
const server = http.createServer((q, r) => { const file = path.join(root, path.normalize(new URL(q.url, 'http://x').pathname).replace(/\/$/, '/index.html')); if (!fs.existsSync(file)) return r.writeHead(404).end(); r.writeHead(200, { 'content-type': types[path.extname(file)] ?? 'application/octet-stream' }).end(fs.readFileSync(file)) })
await new Promise(yes => server.listen(0, '127.0.0.1', yes))

// What a picture says, in each language, and what the script writes into the form.
const words = {
  en: { name: 'Winter chest', steps: ['Choose a template', 'Fill in the form', 'Start: the offer is in the shop', 'The player touches it', 'Half an hour later: it costs less', 'Check: it runs on the engine of the game', 'Save two files for the game'] },
  tr: { name: 'Kış sandığı', steps: ['Bir şablon seç', 'Formu doldur', 'Başlat: teklif mağazada', 'Oyuncu teklife dokunuyor', 'Yarım saat sonra: fiyat düştü', 'Denetle: oyunun motorunda çalışıyor', 'Oyun için iki dosyayı kaydet'] },
}
// The events: what a picture waits for, and how a player gets there.
const events = { balloon: null, race: async (p) => { await p.waitForSelector('#view:visible'); await p.click('#tell'); await p.click('#tell') }, offer: async (p) => { await p.waitForSelector('#shop:visible'); await p.waitForTimeout(300); await p.click('#shop') }, daily: null, wheel: null, questions: null, hunt: null }
const browser = await chromium.launch(), work = fs.mkdtempSync(path.join(os.tmpdir(), 'film-'))
fs.mkdirSync(out, { recursive: true })
for (const [language, { name, steps }] of Object.entries(words)) {
  const context = await browser.newContext({ viewport: { width: 1040, height: 700 }, deviceScaleFactor: 2, colorScheme: 'light', locale: language, timezoneId: 'Etc/UTC' }), page = await context.newPage(), files = []
  await page.goto(`http://127.0.0.1:${server.address().port}/`); await page.waitForFunction(() => document.documentElement.dataset.ready === 'yes')
  // The bar hides nothing.
  await page.addStyleTag({ content: 'body { padding-bottom: 90px !important }' })
  // A ring around what the step is about, and its text below.
  const keep = async (target) => {
    const n = files.length, one = page.locator(target)
    await one.evaluate(e => e.scrollIntoView({ block: 'center' }))
    const box = await one.boundingBox()
    await page.evaluate(([box, text, n, all]) => {
      document.getElementById('film')?.remove()
      const film = Object.assign(document.createElement('div'), { id: 'film' }), ring = document.createElement('div'), bar = document.createElement('div')
      ring.style = `position:fixed;left:${box.x - 6}px;top:${box.y - 6}px;width:${box.width + 12}px;height:${box.height + 12}px;border:4px solid #d9480f;border-radius:12px;z-index:9`
      bar.style = 'position:fixed;inset:auto 0 0 0;background:#1b2733;color:#fff;font:600 24px/1.4 system-ui,sans-serif;padding:12px 24px;display:flex;justify-content:space-between;z-index:10'
      bar.append(text, Object.assign(document.createElement('span'), { textContent: `${n} / ${all}` })); film.append(ring, bar); document.body.append(film)
    }, [box, steps[n], n + 1, steps.length])
    files.push(path.join(work, `${language}-${n}.png`)); await page.screenshot({ path: files[n] })
    await page.evaluate(() => document.getElementById('film').remove())
  }
  await page.selectOption('#template', 'offer'); await page.waitForSelector('#f-title'); await keep('header label >> nth=0')
  await page.fill('#f-title', name); await page.fill('#f-items-0-count', '80'); await keep('.field:has(#f-items)')
  await page.click('#start'); await page.waitForSelector('#shop:visible'); await keep('#shop')
  await page.click('#shop'); await page.waitForSelector('#dialog:visible'); await keep('#phone'); await page.click('#dialog button >> nth=1')
  for (let i = 0; i < 30; i++) await page.click('[data-time="60000"]')
  await page.waitForFunction(() => /300/.test(document.getElementById('shop').textContent) && /00:30:00/.test(document.querySelector('#shop .clock').textContent)); await keep('#shop')
  await page.fill('#begins', '2027-01-02T00:00'); await page.fill('#ends', '2027-01-04T00:00')
  await page.click('#check'); await page.waitForFunction(() => document.getElementById('checked').dataset.passed === 'true'); await keep('#check')
  await page.click('#save'); await page.waitForFunction(() => document.getElementById('checked').textContent.includes('.json')); await keep('#save')
  // Three seconds for each picture; the last one stays longer.
  const gif = path.join(out, `panel-${language}.gif`)
  execFileSync('convert', ['-loop', '0', '-delay', '300', ...files.slice(0, -1), '-delay', '500', files.at(-1), '-resize', '1560x', '-dither', 'None', '-colors', '128', '-layers', 'Optimize', gif])
  console.log(`${gif}: ${files.length} pictures, ${fs.statSync(gif).size} bytes`)
  for (const [event, act] of Object.entries(events)) {
    await page.selectOption('#template', event); await page.waitForFunction((title) => document.getElementById('about').textContent && !document.getElementById('start').disabled, event)
    await page.click('#again'); await act?.(page); await page.waitForFunction(() => document.querySelector('#dialog:not([hidden]) img, #view:not([hidden]) img, #things:not([hidden]) img')?.naturalWidth)
    const file = path.join(out, `event-${event}-${language}.png`)
    await page.locator('#phone').screenshot({ path: file })
    execFileSync('convert', [file, '-dither', 'None', '-colors', '200', '-define', 'png:compression-level=9', '-strip', `PNG8:${file}`])
  }
  await context.close()
}
await browser.close(); server.close(); fs.rmSync(work, { recursive: true })
