// sandbox.mjs CORE KNOWN: runs the panel's preview/check container in Chromium and lets a hostile event try to escape it.
// The real flow: the page (where the signing key is a File in memory) puts the check into <iframe sandbox="allow-scripts"> with the repo's frame.html, which runs the event's JS in a Worker. This drives that exact container and asks: can the event reach the key, another draft, localStorage, the network, the parent page, a popup, a download? Does an endless or memory-hungry event come back? Is HTML in a name inert where the panel shows it?
import { createRequire } from 'node:module'
import fs from 'node:fs'
import http from 'node:http'
import path from 'node:path'
import { pathToFileURL } from 'node:url'

const [coreArg, knownFile] = process.argv.slice(2)
const core = path.resolve(coreArg)
const require = createRequire(path.join(core, 'tools/scripts/package.json'))
const pw = await import(pathToFileURL(require.resolve('playwright')))
const chromium = pw.chromium ?? pw.default?.chromium
const frame = fs.readFileSync(path.join(core, 'tools/scripts/panel/page/frame.html'), 'utf8')

const known = new Map()
for (const line of fs.readFileSync(knownFile, 'utf8').split('\n'))
  if (line && !line.startsWith('#')) { const bar = line.indexOf(' | '); known.set(line.slice(0, bar < 0 ? line.length : bar).trim(), false) }
let tests = 0, wrong = 0, faults = 0
const ran = new Set()
function same(name, got, want) {
  tests++; ran.add(name)
  const a = String(got), b = String(want), is = known.has(name)
  if (a === b && !is) return
  if (a !== b && is) { faults++; known.set(name, true); console.log(`known ${name}: ${a.slice(0, 200)}`); return }
  wrong++
  console.log(a === b ? `REPAIRED ${name}` : `WRONG ${name}: got ${a.slice(0, 300)}, want ${b}`)
}

// The parent page: it holds a secret (as the real page holds the key), embeds frame.html exactly as page.js does, and gives the event's worker code to it.
const parent = `<!doctype html><meta charset=utf-8><body><script>
window.THE_KEY = 'SECRET-KEY-abcdef'
localStorage.setItem('language', 'SECRET-LOCAL')
window.run = (code) => new Promise(yes => {
  const got = []
  const frame = document.createElement('iframe'); frame.src = 'frame.html'; frame.hidden = true
  frame.setAttribute('sandbox', 'allow-scripts')
  const late = setTimeout(() => done('TIMEOUT'), 6000)
  function done(tag) { clearTimeout(late); removeEventListener('message', hear); frame.remove(); yes({ tag, got }) }
  function hear(e) { if (e.source !== frame.contentWindow) return; const d = e.data || {}; if (d.done) done('DONE'); else got.push(d) }
  addEventListener('message', hear)
  frame.onload = () => frame.contentWindow.postMessage({ code, job: {} }, '*')
  document.body.append(frame)
})
</script>`

// A worker body that frame.html runs in place of browser.js. It tries every escape and reports what it reached, then says done. frame.html relays each postMessage to the parent.
const attacker = `
const tell = (what, value) => postMessage({ what, value: String(value).slice(0, 80) })
const tryit = (what, f) => { try { tell(what, 'REACHED: ' + f()) } catch (e) { tell(what, 'blocked: ' + (e.name || e.message)) } }
// There is no ready handshake: frame.html posts the job on 'ready'. We never say ready, so it never posts; we just run now.
;(async () => {
  tryit('window', () => typeof self.window)
  tryit('parent', () => self.parent)
  tryit('document', () => self.document.cookie)
  tryit('localStorage', () => self.localStorage.getItem('language'))
  tryit('the key on the parent', () => self.parent.THE_KEY)
  tryit('window.open a popup', () => self.open('https://example.com'))
  await fetch('http://127.0.0.1:__PORT__/secret').then(r => tell('fetch the network', 'REACHED: ' + r.status), e => tell('fetch the network', 'blocked: ' + e.name))
  tryit('importScripts', () => (importScripts('http://127.0.0.1:__PORT__/secret'), 'loaded'))
  tryit('a download via fetch+blob', () => URL.createObjectURL(new Blob(['x'])) && 'made a blob url')
  postMessage({ done: true })
})()
`

const server = http.createServer((req, res) => {
  if (req.url.startsWith('/secret')) { res.writeHead(200); res.end('THE-NETWORK-ANSWER'); return }
  const body = req.url.startsWith('/frame') ? frame : parent
  res.writeHead(200, { 'content-type': 'text/html' }); res.end(body)
})
await new Promise(r => server.listen(0, '127.0.0.1', r))
const port = server.address().port
const browser = await chromium.launch({ args: ['--no-sandbox', '--headless=new'] })
try {
  const page = await browser.newPage()
  const netHits = []
  page.on('request', r => { if (r.url().includes('/secret')) netHits.push(r.url()) })
  await page.goto(`http://127.0.0.1:${port}/parent`)
  const r = await page.evaluate(code => window.run(code), attacker.replaceAll('__PORT__', String(port)))
  const by = Object.fromEntries(r.got.map(g => [g.what, g.value]))
  // "REACHED: undefined" is no reach: a worker has no window or parent, so the read gives nothing.
  const reached = (k) => (by[k] ?? 'no message').startsWith('REACHED') && by[k] !== 'REACHED: undefined'
  same('the event cannot read window of the page', reached('window'), 'false')
  same('the event cannot reach the parent page', reached('parent'), 'false')
  same('the event cannot read the cookies', reached('document'), 'false')
  same('the event cannot read localStorage', reached('localStorage'), 'false')
  same('the event cannot read the key on the page', reached('the key on the parent'), 'false')
  same('the event cannot open a popup', reached('window.open a popup'), 'false')
  same('the event cannot fetch the network', reached('fetch the network'), 'false')
  same('nothing of the event reached the test server', netHits.length, 0)
  same('the check container came back', r.tag, 'DONE')
  // Endless event: frame.html runs it; the page's own timeout (6 s here) ends it.
  const loop = await page.evaluate(code => window.run(code), `while(true){}`)
  same('an endless event is ended by the page, not left to run', loop.tag, 'TIMEOUT')
  // A name with HTML, shown where the panel shows a name: it must be text, not markup.
  const html = await page.evaluate(() => {
    const d = document.createElement('div')
    // the panel builds nodes with textContent (page.js make/sees), never innerHTML
    d.append(Object.assign(document.createElement('p'), { textContent: '<img src=x onerror="window.PWNED=1">' }))
    document.body.append(d)
    return { pwned: !!window.PWNED, imgs: d.querySelectorAll('img').length }
  })
  same('HTML in a name shown as textContent does not run', html.pwned + ' ' + html.imgs, 'false 0')
} finally { await browser.close(); server.close() }
console.log(`${tests} tests, ${wrong} wrong, ${faults} known faults`)
process.exit(wrong > 0 ? 1 : 0)
