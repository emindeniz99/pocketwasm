// panel.mjs KNOWN PANEL: the page that tools/scripts/panel/build.mjs made, in Chromium by Playwright. Does it save what it checked and shows, does it stay alive, and does code in frame.html stay there?
import fs from 'node:fs'
import http from 'node:http'
import { createRequire } from 'node:module'
import path from 'node:path'
import { tests } from './known.mjs'

const t = tests(process.argv[2], 'panel'), root = path.resolve(process.argv[3]), { chromium } = createRequire(import.meta.url)('playwright')
const types = { '.html': 'text/html', '.js': 'text/javascript', '.wasm': 'application/wasm', '.json': 'application/json' }, reached = []
const server = http.createServer((q, r) => {
  const name = path.normalize(decodeURIComponent(new URL(q.url, 'http://x').pathname)), file = path.join(root, name === '/' ? 'index.html' : name)
  if (name.startsWith('/secret')) { reached.push(name); return r.writeHead(200, { 'access-control-allow-origin': '*' }).end('x') }
  if (!fs.existsSync(file)) return r.writeHead(404).end()
  r.writeHead(200, { 'content-type': types[path.extname(file)] ?? 'application/octet-stream' }).end(fs.readFileSync(file))
})
await new Promise(yes => server.listen(0, '127.0.0.1', yes))
const home = `http://127.0.0.1:${server.address().port}/`, browser = await chromium.launch()
const open = async () => { const p = await browser.newPage({ viewport: { width: 1280, height: 1150 } }); p.setDefaultTimeout(30000); await p.goto(home); await p.waitForFunction(() => document.documentElement.dataset.ready === 'yes'); return p }
let page = await open()
const text = (id) => page.innerText('#' + id), value = (id) => page.inputValue('#' + id)
const write = async (id, s) => { const was = await page.evaluate(() => document.documentElement.dataset.compiled); if (id === 'script') await page.fill('.cm-content', s); else await page.evaluate(([id, s]) => { const e = document.getElementById(id); e.value = s; e.dispatchEvent(new Event('input')) }, [id, s]); if (id !== 'settings') await page.waitForFunction(was => document.documentElement.dataset.compiled !== was && document.getElementById('state').innerText !== 'Compiling', was) }
const ended = async () => { await page.waitForFunction(() => /^(Not )?[Pp]assed/.test(document.getElementById('checked').textContent)); return text('checked') }
const check = async () => { await page.click('#check'); return ended() }
const saved = async () => { if (await page.isDisabled('#save')) return null; const files = {}, hear = d => { files[d.suggestedFilename()] = d }; page.on('download', hear); await page.click('#save'); await page.waitForFunction(() => /^Saved|^Not saved/.test(document.getElementById('checked').textContent)); while (Object.keys(files).length < 2) await page.waitForTimeout(20); page.off('download', hear); return JSON.parse(fs.readFileSync(await Object.entries(files).find(([n]) => n.endsWith('.json'))[1].path(), 'utf8')) }

// ---- what it saves, and what it checked and shows
await page.click('#check'); await page.fill('#settings', '{ "minutes": 60, "discount": 99, "minimumLevel": 5 }')
let end = await ended(), about = await saved()
t.check('settings that change while the check runs', end !== 'Passed' || about.start === JSON.stringify(JSON.parse(await value('settings'))), `the page says ${end} beside ${await value('settings')} and saves ${about?.start}`)
await page.selectOption('#template', 'message'); await page.waitForSelector('#f-once')
await page.evaluate(() => { document.getElementById('check').click(); const e = document.getElementById('f-text'); e.value = 'Another text'; e.dispatchEvent(new Event('input')) })
end = await ended(); about = await saved()
t.check('a form that changes while the check runs', end !== 'Passed' || JSON.parse(about.start).text === await value('f-text'), `the page says ${end} beside "${await value('f-text')}" and saves "${about && JSON.parse(about.start).text}"`)
await page.fill('#f-text', '<img src=x onerror=alert(1)>{day}'); end = await check(); about = await saved(); t.check('signs of HTML stay a text', end === 'Passed' && JSON.parse(about.start).text === '<img src=x onerror=alert(1)>{day}' && !await page.locator('img').count())
await page.fill('#name', 'a'.repeat(61)); await page.click('#save'); await page.waitForTimeout(300); t.check('a name that the game refuses is not saved', !/^Saved/.test(await text('checked')), `${await text('checked')}, and EventHost takes 60 letters`); await page.fill('#name', 'weekend')
// The form takes it, the engine has no such limit here, and the game refuses it: see the templates in the part "host".
await page.selectOption('#template', 'daily'); await page.waitForSelector('#f-rewards-0-count'); await page.fill('#f-rewards-0-count', '5000'); t.check('5,000 gold a day, which the game refuses, does not pass', await page.isDisabled('#check') || await check() !== 'Passed', 'Passed')
await page.selectOption('#template', '')
await page.waitForFunction(() => !document.getElementById('check').disabled)
await write('script', 'interface Settings { minutes: number; text: string }\nexport function start(settings: Settings): number { return settings.text.length + settings.minutes }'); await write('tests', '{ "tests": [{ "steps": [{ "call": "start", "with": [{ "minutes": 1, "text": "ab" }], "gives": 3 }] }] }')
await write('settings', '{ "minuts": 5 }'); end = await check(); t.check('settings that the script cannot take do not pass', end !== 'Passed', `${end}, and start throws with them`)
// The game gives start the text of NAME.json as it is.
await write('script', 'export function start(name: string): string { return "Hello " + name }'); await write('tests', '{ "tests": [{ "steps": [{ "call": "start", "with": ["Ada"], "gives": "Hello Ada" }] }] }'); await write('settings', '"Ada"')
await page.click('#start'); await page.waitForFunction(() => document.getElementById('log').innerText.includes('start gives')); const seen = (await text('log')).match(/start gives (.*)/)[1]; await check(); about = await saved()
t.check('a text for start is the same in the preview and in the game', about.start === 'Ada', `the preview gives start Ada (${seen}), and NAME.json says ${about.start}, quotes and all, which DemoGame gives to start`)
await write('script', 'export function start(): number { let x = 0; for (let i = 0; i < 6000000; i++) x = (x + i) % 7; return x }'); await write('tests', '{ "tests": [{ "steps": [{ "call": "start" }] }] }'); await page.fill('#settings', ''); await page.fill('#fuel', '500'); end = await check(); about = end === 'Passed' ? await saved() : null
t.check('an event that needs more steps than the game gives is known as such', end !== 'Passed' || /fuel|steps/.test(JSON.stringify(about)), `${end} with 500 million steps, and NAME.json does not say so: DemoGame gives 20 million`); await page.fill('#fuel', '20')

// ---- the page stays alive
await write('script', 'export function start(): void { for (let i = 0; i < 20000; i++) console.log("x") }')
await page.click('#start'); await page.waitForTimeout(500)
const t0 = Date.now(), alive = await Promise.race([page.evaluate(() => document.getElementById('log').childElementCount), new Promise(yes => setTimeout(yes, 15000, null))])
t.check('a script that writes 20,000 lines leaves the page alive', alive !== null && Date.now() - t0 < 5000, `the page answers after ${alive === null ? 'more than 15000' : Date.now() - t0} ms`)
await page.close({ runBeforeUnload: false }); page = await open()

// ---- the frame: code of its own, which is more than a script can say, in the frame that the page makes
const code = `(async () => {
  const at = ${JSON.stringify(home)}, tries = {
    fetch: () => fetch(at + 'secret-fetch', { mode: 'no-cors' }), beacon: () => navigator.sendBeacon(at + 'secret-beacon', 'x') || Promise.reject(), xhr: () => new Promise((y, n) => { const x = new XMLHttpRequest(); x.onload = y; x.onerror = n; x.open('GET', at + 'secret-xhr'); x.send() }),
    socket: () => new Promise((y, n) => { const s = new WebSocket(at.replace('http', 'ws') + 'secret-socket'); s.onopen = y; s.onerror = n }), events: () => new Promise((y, n) => { const s = new EventSource(at + 'secret-events'); s.onopen = y; s.onerror = n }),
    module: () => import(at + 'secret-module'), scripts: () => importScripts(at + 'secret-scripts'), worker: () => new Promise((y, n) => { const w = new Worker(at + 'secret-worker'); w.onmessage = y; w.onerror = n; setTimeout(n, 500) }),
    inner: () => new Promise((y, n) => { const w = new Worker(URL.createObjectURL(new Blob(['fetch(' + JSON.stringify(at + 'secret-inner') + ',{mode:"no-cors"}).then(()=>postMessage(1),()=>postMessage(0))']))); w.onmessage = e => e.data ? y() : n(); w.onerror = n; setTimeout(n, 1000) }),
    transport: async () => { const w = new WebTransport(at.replace('http:', 'https:') + 'secret-transport'); await w.ready }, database: () => new Promise((y, n) => { const r = indexedDB.open('a'); r.onsuccess = y; r.onerror = n }), caches: () => caches.open('a'), files: () => navigator.storage.getDirectory(), code: async () => (0, eval)('1'), maker: async () => new Function('return 1')(),
    locks: () => new Promise((y, n) => { navigator.locks.request('a', y).catch(n) }), channel: async () => { new BroadcastChannel('panel').postMessage('x') },
  }, got = []
  for (const [name, f] of Object.entries(tries)) try { await Promise.race([f(), new Promise((_, n) => setTimeout(n, 1500))]); got.push(name) } catch { }
  postMessage({ got, origin: self.origin })
})()`
const got = await page.evaluate(code => new Promise(yes => {
  const channel = new BroadcastChannel('panel'); let heard = false; channel.onmessage = () => { heard = true }
  const frame = document.createElement('iframe'); frame.src = 'frame.html'; frame.hidden = true; frame.setAttribute('sandbox', 'allow-scripts')
  addEventListener('message', e => { if (e.source === frame.contentWindow) setTimeout(() => yes({ ...e.data, heard }), 300) }); frame.onload = () => frame.contentWindow.postMessage({ code, job: {} }, '*'); document.body.append(frame)
}), code)
t.note('in the frame these gave no error: ' + (got.got ?? [got.error]).join(', ')); t.check('code in the frame reaches no server, no storage and not the page', !reached.length && !got.heard && got.origin === 'null' && !got.got.some(n => !['beacon', 'channel', 'worker', 'code', 'maker'].includes(n)), JSON.stringify(got) + reached)
t.check('and makes no code from text', !got.got.includes('code') && !got.got.includes('maker'), got.got)
// The script itself, as an author writes it: the panel runs its text there.
await write('tests', '{ "tests": [{ "steps": [{ "call": "start" }] }] }')
for (const [what, script] of [['any', `export function start(): void { const g: any = globalThis; try { g.fetch("${home}secret-script") } catch (e) { } }`], ['constructor', `export function start(): void { try { const f: any = () => 1; f["constructor"]("fetch('${home}secret-script')")() } catch (e) { } }`], ['message', 'export function start(): void { const g: any = globalThis; try { g.postMessage({ text: "", jz: "" }) } catch (e) { } }']]) {
  await write('script', script); if (await page.isDisabled('#check')) { t.note(`${what}: the script is not made`); continue }
  t.note(`${what}: ${await check()}: ${(await text('result')).slice(0, 200).replaceAll('\n', ' ')}`)
}
t.check('a script reaches no server', !reached.length, reached)
await browser.close(); server.close()
process.exit(t.done())
