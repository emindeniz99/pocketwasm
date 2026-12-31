// node test.mjs FOLDER [PICTURES]: the page that build.mjs made, in Chromium by Playwright, or BROWSER=firefox or webkit where they are installed. PICTURES: a folder for pictures of it, on a desktop and on a phone, light and dark.
import fs from 'node:fs'
import http from 'node:http'
import { createRequire } from 'node:module'
import os from 'node:os'
import path from 'node:path'

const kind = process.env.BROWSER ?? 'chromium', { [kind]: engine } = createRequire(import.meta.url)('playwright'), root = path.resolve(process.argv[2]), pictures = process.argv[3]
const types = { '.html': 'text/html', '.js': 'text/javascript', '.wasm': 'application/wasm', '.json': 'application/json' }
// In the place of the games from Unity.
const game = '<!doctype html><h1>Games</h1>'
const kit = JSON.parse(fs.readFileSync(path.join(root, 'kit.json'), 'utf8')), own = { ...kit, games: true }
// Under a folder, as on a page of a project on GitHub.
const server = http.createServer((q, r) => {
  const [, withGame, rest] = /^\/(game-)?page\/([^?]*)/.exec(decodeURIComponent(q.url)) ?? [], name = rest === '' || rest?.endsWith('/') ? rest + 'index.html' : rest, file = path.join(root, path.normalize('/' + name))
  const made = withGame && { 'kit.json': JSON.stringify(own), 'game/index.html': game }[name]
  if (name === undefined || !made && !fs.existsSync(file)) return r.writeHead(404).end()
  r.writeHead(200, { 'content-type': types[path.extname(file)] ?? 'application/octet-stream' }).end(made || fs.readFileSync(file))
})
await new Promise(yes => server.listen(0, '127.0.0.1', yes))
const site = `http://127.0.0.1:${server.address().port}/`, home = site + 'page/', browser = await engine.launch(), outside = [], errors = []
const visit = async (address, options = {}) => {
  const context = await browser.newContext({ viewport: { width: 1280, height: 900 }, ...options }), page = await context.newPage()
  context.on('request', r => { if (!r.url().startsWith(site) && !/^(blob|data):/.test(r.url())) outside.push(r.url()) })
  page.on('pageerror', e => errors.push(String(e))); page.on('console', m => { if (m.type() === 'error') errors.push(m.text()) })
  page.setDefaultTimeout(30000); await page.goto(address); return page
}
let right = 0, wrong = 0
const is = (what, good, got) => { if (good) right++; else { wrong++; console.log(`WRONG ${what}: ${String(got).slice(0, 600)}`) } }
const ended = async (page, list = '#said') => { await page.waitForSelector(list + '[data-ended]'); return page.innerText(list) }
const run = async (page) => { await page.click('#run'); return ended(page) }
const write = (page, text) => page.fill('#script .cm-content', text), written = (page) => page.evaluate(() => [...document.querySelectorAll('#script .cm-line')].map(l => l.textContent).join('\n'))
const marked = (page) => page.evaluate(() => [...document.querySelectorAll('#script .cm-line')].flatMap((l, i) => l.querySelector('.cm-lintRange-error') ? [i + 1] : []))

const t0 = performance.now(), page = await visit(home), first = await run(page)
console.log(`the first result after ${Math.round(performance.now() - t0)} ms, from an empty cache and a server on this machine, with a load of ${os.loadavg()[0].toFixed(1)} on ${os.cpus().length} cores`)
is('the first example runs before anybody waits for the engine', first.includes('Ada has level 7') && /result\s+50\n/.test(first) && /cost\s+\d+ steps, \d+ KB of memory/.test(first), first)
is('no link to games that are not there', kit.games || await page.locator('#to-games').count() === 0, 'a link')

const says = {
  'A price for a player': ['Ada has level 7', /result\s+50\n/],
  'Different players': ['Ada: first chest', 'Bo: dragon armour', 'Cem: thank you, 3 keys'],
  'A class of the game': ['bought potion, 90 gold left', 'no horse: not enough gold for horse', '["potion", "shield"]'],
  'An endless loop': ['out of fuel'],
  'Too much memory': ['48 MB', 'out of memory', /^(?![^]*64 MB)/],
  'A mistake': ['30', "cannot read property 'price' of undefined"],
  'Lua': ['potion\tbought', 'not enough gold for horse', /result\s+20\n/],
}
is('each example is tried', JSON.stringify(kit.examples.map(e => e.title)) === JSON.stringify(Object.keys(says)), kit.examples.map(e => e.title))
for (const [name, all] of Object.entries(says)) {
  await page.click(`#examples >> text="${name}"`); const got = await run(page)
  for (const one of all) is(`${name} says ${one}`, one instanceof RegExp ? one.test(got) : got.includes(one), got)
  const lines = await marked(page), wants = { 'Too much memory': '6', 'A mistake': '8' }[name] ?? ''
  is(`${name} marks line ${wants || 'none'}`, lines.join() === wants, lines)
}

// The limit is the visitor's, and the page works on behind it.
await page.click('#examples >> text="An endless loop"'); await page.fill('#steps', '1000'); await page.click('#run'); await page.waitForSelector('#run >> text="Stop"'); await page.click('#run')
is('Stop ends a long run', (await ended(page)).includes('You stopped it'), await page.innerText('#said'))
await page.selectOption('#language', 'js'); await write(page, 'let n = 0\nfor (let i = 0; i < 1e5; i++) n += i\nn'); await page.fill('#steps', '1'); is('one million steps are too few', (await run(page)).includes('out of fuel'), await page.innerText('#said'))
await page.fill('#steps', '50'); is('and 50 are enough, in the same page', /result\s+4999950000\n/.test(await run(page)), await page.innerText('#said'))
await page.fill('#steps', ''); await page.click('#run'); is('no limit is no run', await page.evaluate(() => !document.getElementById('steps').validity.valid), 'valid'); await page.fill('#steps', '20')

// Mistakes, where they are.
await write(page, 'const a = 1\nconst b = ;\n'); await run(page); is('a wrong word marks its line', (await marked(page)).join() === '2', await page.innerText('#said'))
await write(page, 'const a = 1\n'); is('typing takes the mark away', (await marked(page)).length === 0, await marked(page))
await page.click('#script .cm-content'); await page.keyboard.press('Control+Enter'); is('Ctrl and Enter run it', /result\s+none/.test(await ended(page)) && await written(page) === 'const a = 1\n', await written(page))
await page.selectOption('#language', 'lua'); await write(page, 'local a = 1\nerror("no")'); await run(page); is('Lua too', (await marked(page)).join() === '2', await page.innerText('#said'))
await page.selectOption('#language', 'js'); await write(page, 'for (let i = 0; i < 5000; i++) console.log("<b>" + i)'); { const got = await run(page); is('many lines, as text', got.includes('<b>299') && got.includes('4,700 more lines') && !got.includes('<b>300\n') && got.includes('cost'), got.slice(-200)) }
await write(page, 'typeof fetch + typeof document + typeof process'); is('a script sees nothing of the browser', (await run(page)).includes('undefinedundefinedundefined'), await page.innerText('#said'))

// Types go away, each line stays, and what is more than a type says what to do.
await page.selectOption('#language', 'ts'); await write(page, 'interface Hero { hp: number }\nconst ada: Hero = { hp: 40 }\nada.hp + 2'); is('TypeScript runs', /result\s+42\n/.test(await run(page)), await page.innerText('#said'))
await write(page, 'type Kind = string\nconst kind: Kind = null as any\nkind.length'); is('a mistake behind types', (await run(page)).includes('script.ts:3:') && (await marked(page)).join() === '3', await page.innerText('#said'))
await write(page, 'let a: number = 1\nenum Kind { sword }'); is('an enum', (await run(page)).includes('script.ts:2:1: an enum is more than a type') && (await marked(page)).join() === '2', await page.innerText('#said'))
await page.selectOption('#language', 'js')

// An address that holds a script.
const shared = '// ğüş 😀 +/=\nconsole.log("shared")\n'.repeat(40) + 'game.gold'
await write(page, shared); await page.click('#share'); await page.waitForFunction(() => document.getElementById('shared').textContent); const address = page.url(); is('the address has the script', address.startsWith(home + '#js=') && address.length < 200, address)
{
  const other = await visit(address); await other.waitForFunction(() => document.getElementById('shared').textContent.startsWith('Somebody'))
  is('a shared address opens the same script, and does not run it', await other.innerText('#said') === '' && await other.evaluate(() => document.querySelector('#examples [aria-pressed=true]') === null), await other.innerText('#said'))
  const got = await run(other); is('and it runs', got.split('shared').length === 41 && /result\s+120\n/.test(got), got)
  await other.click('#share'); await other.waitForFunction(() => /address/.test(document.getElementById('shared').textContent)); is('all of it is the same', other.url() === address, other.url())
  for (const bad of ['#js=AAAA', '#lua=%%%', address.slice(home.length, -9)]) { await other.evaluate(h => { document.getElementById('shared').textContent = ''; location.hash = h }, bad); await other.waitForFunction(() => document.getElementById('shared').textContent); is(`a broken address, ${bad.slice(0, 12)}`, (await other.innerText('#shared')).includes('broken'), await other.innerText('#shared')) }
  await other.context().close()
}
{ // 50 MB of blanks in a short address.
  const bomb = await page.evaluate(async () => { const b = new Uint8Array(await new Response(new Blob([new Uint8Array(5e7)]).stream().pipeThrough(new CompressionStream('deflate-raw'))).arrayBuffer()); let s = ''; for (const x of b) s += String.fromCharCode(x); return '#js=' + btoa(s).replace(/\+/g, '-').replace(/\//g, '_').replace(/=+$/, '') })
  const other = await visit(home + bomb); await other.waitForFunction(() => document.getElementById('shared').textContent); is('a text without end in an address', (await other.innerText('#shared')).includes('broken'), await other.innerText('#shared')); await other.context().close()
}

// A plugin.
const drop = (on, name, bytes) => page.evaluate(([on, name, bytes]) => { const files = new DataTransfer(); files.items.add(new File([new Uint8Array(bytes)], name)); document.querySelector(on).dispatchEvent(new DragEvent('drop', { dataTransfer: files, bubbles: true, cancelable: true })) }, [on, name, [...bytes]])
const loot = fs.readFileSync(path.join(root, 'loot.wasm')), call = async (name, ...values) => { await page.selectOption('#function', name); for (const [i, v] of values.entries()) await page.locator('#arguments input').nth(i).fill(v); await page.click('#call'); return ended(page, '#answered') }
await page.click('#to-plugin'); await drop('#drop', 'mine.wasm', loot); await page.waitForSelector('#inside:not([hidden])')
is('what a plugin wants and has', await page.innerText('#wants') === 'game.give(i32, i32, i32)' && await page.innerText('#has') === 'memory, a memory\nopen(i32)\nforever()' && (await page.innerText('#file')).startsWith('mine.wasm, '), await page.innerText('#inside'))
{ const got = await call('open', '7'); is('a call', got.includes('which is the text "sword"') && /result\s+none/.test(got) && /cost\s+\d+ steps/.test(got), got) }
is('a wrong argument', (await call('open', 'x')).includes('argument 1 is no i32: x'), await page.innerText('#answered'))
is('a plugin without an end', (await call('forever')).includes('out of fuel'), await page.innerText('#answered')); is('and the next call', (await call('open', '1')).includes('gold'), await page.innerText('#answered'))
await drop('#drop', 'picture.wasm', Buffer.from('no plugin')); await page.waitForSelector('#answered[data-ended=error]'); is('a file that is no plugin', !await page.isVisible('#inside'), await page.innerText('#answered'))
await page.setInputFiles('#choose', path.join(root, 'loot.wasm')); await page.waitForSelector('#inside:not([hidden])'); is('a chosen file', (await call('open', '2')).includes('gold'), await page.innerText('#answered'))
await page.click('#to-write'); await drop('#script .cm-content', 'mine.lua', Buffer.from('return 6 * 7')); await page.waitForFunction(() => document.querySelector('#script .cm-content').textContent === 'return 6 * 7'); is('a script that somebody drops', /result\s+42/.test(await run(page)), await page.innerText('#said'))

// The panel in the same folder, and back.
await page.click('text="Events for a game"'); await page.waitForFunction(() => document.documentElement.dataset.ready === 'yes', null, { timeout: 60000 }); is('the panel', page.url() === home + 'panel/index.html' && await page.innerText('h1') === 'Events', page.url())

{ // With games beside it.
  const with_ = await visit(site + 'game-page/'); await with_.click('#to-games'); await with_.waitForURL('**/game/index.html'); is('the games', await with_.innerText('h1') === 'Games', with_.url()); await with_.context().close()
}

const phone = { viewport: { width: 390, height: 844 }, hasTouch: true, ...kind === 'firefox' ? {} : { isMobile: true } }
{
  const small = await visit(home, phone); await small.tap('#examples >> text="Different players"'); await small.tap('#run'); await ended(small)
  is('a phone: the end of a run is in sight', await small.evaluate(() => { const r = document.getElementById('said').getBoundingClientRect(); return r.top >= 0 && r.top < innerHeight - 60 }), 'below the screen')
  for (const tab of ['write', 'plugin']) {
    await small.tap('#to-' + tab); if (tab === 'plugin') { await small.tap('#small'); await small.waitForSelector('#inside:not([hidden])') }
    const wide = await small.evaluate(() => document.documentElement.scrollWidth); is(`a phone, ${tab}: nothing beside the screen`, wide === 390, wide)
  }
  await small.tap('#to-write'); const [a, b] = [await small.locator('#script').boundingBox(), await small.locator('#said').boundingBox()]; is('a phone: the result below the editor', b.y >= a.y + a.height && b.width > 300, JSON.stringify([a, b])); await small.context().close()
}
is('nothing asks another address', outside.length === 0, outside.join(' ')); is('no errors', errors.length === 0, errors.join('\n'))

if (pictures) for (const colorScheme of ['light', 'dark']) for (const [device, options] of [['desktop', {}], ['phone', phone]]) {
  fs.mkdirSync(pictures, { recursive: true }); const p = await visit(home, { ...options, colorScheme, deviceScaleFactor: 2 }), keep = async (name) => { await p.evaluate(() => { document.activeElement?.blur(); scrollTo(0, 0) }); await p.screenshot({ path: path.join(pictures, `${device}-${colorScheme}-${name}.png`), fullPage: true }) }
  for (const [name, example] of [['class', 'A class of the game'], ['mistake', 'A mistake'], ['loop', 'An endless loop']]) { await p.click(`#examples >> text="${example}"`); await run(p); await keep(name) }
  await p.click('#to-plugin'); await p.click('#small'); await p.waitForSelector('#inside:not([hidden])'); await p.locator('#arguments input').fill('7'); await p.click('#call'); await ended(p, '#answered'); await keep('plugin'); await p.context().close()
}
await browser.close(); server.close()
console.log(`page: ${right} right, ${wrong} wrong`); process.exit(wrong ? 1 : 0)
