// node test.mjs FOLDER [PICTURES]: the pages to try it in the folder that site/build.mjs made, in Chromium by Playwright, or BROWSER=firefox or webkit where they are installed. PICTURES: a folder for pictures of it, on a desktop and on a phone, light and dark.
// The editor beside the games is tried with a game that only answers, and, when FOLDER has the games from Unity, with those too.
import fs from 'node:fs'
import http from 'node:http'
import { createRequire } from 'node:module'
import os from 'node:os'
import path from 'node:path'
import { gzipSync } from 'node:zlib'
import { fakeBuild, files } from '../../test/ScriptGames/fake.mjs'
import { named } from '../../site/names.mjs'
import { base } from '../../site/where.mjs'
import { games } from './template.mjs'

const kind = process.env.BROWSER ?? 'chromium', { [kind]: engine } = createRequire(import.meta.url)('playwright'), root = path.resolve(process.argv[2]), pictures = process.argv[3], { at } = named(root)
const types = { '.html': 'text/html', '.js': 'text/javascript', '.css': 'text/css', '.wasm': 'application/wasm', '.json': 'application/json', '.webmanifest': 'application/manifest+json' }
// In the place of the games from Unity one that only answers. Its build has one game, and the page brings the others. And a build of somebody else, with the folder editor beside it and the lines of unity/script-games.md.
const texts = await games(), stand = fs.mkdtempSync(path.join(fs.realpathSync(os.tmpdir()), 'games-')), page_ = (folder, games, change) => fs.writeFileSync(path.join(stand, folder, 'index.html'), change(fakeBuild(path.join(stand, folder), games)))
process.on('exit', () => fs.rmSync(stand, { recursive: true }))
page_('game', { 'arena.js': '// older' }, () => fs.readFileSync(path.join(root, 'game/index.html'), 'utf8').replace(/(id="build">).*?(?=<\/script>)/, (_, begin) => begin + JSON.stringify(files)))
page_('own', { 'shop.lua': 'local gold = 1\n' }, page => page.replace('</head>', () => /```html\n(<link[^]*?)```/.exec(fs.readFileSync(new URL('../../unity/script-games.md', import.meta.url), 'utf8'))[1] + '</head>'))
const kit = JSON.parse(fs.readFileSync(path.join(root, at('kit.json')), 'utf8'))
// FOLDER where it stands on GitHub, and game-page the same with those games.
const server = http.createServer((q, r) => {
  const [, first, rest] = new RegExp(`^(${base}|/game-page/|/own/)([^?]*)`).exec(decodeURIComponent(q.url)) ?? [], name = path.normalize('/' + (!rest || rest.endsWith('/') ? (rest ?? '') + 'index.html' : rest))
  const file = first === '/own/' && !name.startsWith('/editor/') ? path.join(stand, 'own', name) : first === '/game-page/' && fs.existsSync(path.join(stand, name)) ? path.join(stand, name) : path.join(root, first === '/own/' ? at(name.slice(1)) : name)
  if (!first || !fs.existsSync(file)) return r.writeHead(404).end()
  r.writeHead(200, { 'content-type': types[path.extname(file)] ?? 'application/octet-stream' }).end(fs.readFileSync(file))
})
await new Promise(yes => server.listen(0, '127.0.0.1', yes))
const site = `http://127.0.0.1:${server.address().port}/`, home = site + base.slice(1), start = home + 'play/', browser = await engine.launch(kind === 'chromium' ? { args: ['--use-gl=angle', '--use-angle=swiftshader', '--enable-unsafe-swiftshader'] } : {}), outside = [], errors = []
const visit = async (address, options = {}) => {
  const context = await browser.newContext({ viewport: { width: 1280, height: 900 }, ...options }), page = await context.newPage()
  context.on('request', r => { if (!r.url().startsWith(site) && !/^(blob|data):/.test(r.url())) outside.push(r.url()) })
  page.on('pageerror', e => errors.push(String(e))); page.on('console', m => { if (m.type() === 'error') errors.push(`${m.text()} ${m.location().url}`) })
  page.setDefaultTimeout(30000); await page.goto(address); return page
}
let right = 0, wrong = 0
const is = (what, good, got) => { if (good) right++; else { wrong++; console.log(`WRONG ${what}: ${String(got).slice(0, 600)}`) } }
const ended = async (page, list = '#said') => { await page.waitForSelector(list + '[data-ended]'); return page.innerText(list) }
const run = async (page) => { await page.click('#run'); return ended(page) }
const write = (page, text) => page.fill('#script .cm-content', text), written = (page) => page.evaluate(() => [...document.querySelectorAll('#script .cm-line')].map(l => l.textContent).join('\n'))
const marked = (page) => page.evaluate(() => [...document.querySelectorAll('#script .cm-line')].flatMap((l, i) => l.querySelector('.cm-lintRange-error') ? [i + 1] : []))

const t0 = performance.now(), page = await visit(start), first = await run(page)
console.log(`the first result after ${Math.round(performance.now() - t0)} ms, from an empty cache and a server on this machine, with a load of ${os.loadavg()[0].toFixed(1)} on ${os.cpus().length} cores`)
is('the first example runs before anybody waits for the engine', first.includes('Ada has level 7') && /result\s+50\n/.test(first) && /cost\s+\d+ steps, \d+ KB of memory/.test(first), first)
is('its own two tabs, and nothing of the head once more', (await page.locator('.tool [role=tab]').allInnerTexts()).join() === 'A script,Your plugin', await page.locator('.tool [role=tab]').allInnerTexts())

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
  const lines = await marked(page), wants = { 'Too much memory': '6', 'A mistake': '9' }[name] ?? ''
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

// An address that holds a script.
const shared = '// ğüş 😀 +/=\nconsole.log("shared")\n'.repeat(40) + 'game.gold'
await write(page, shared); await page.click('#share'); await page.waitForFunction(() => document.getElementById('shared').textContent); const address = page.url(); is('the address has the script', address.startsWith(start + '#js=') && address.length < 200, address)
{
  const other = await visit(address); await other.waitForFunction(() => document.getElementById('shared').textContent.startsWith('Somebody'))
  is('a shared address opens the same script, and does not run it', await other.innerText('#said') === '' && await other.evaluate(() => document.querySelector('#examples [aria-pressed=true]') === null), await other.innerText('#said'))
  const got = await run(other); is('and it runs', got.split('shared').length === 41 && /result\s+120\n/.test(got), got)
  await other.click('#share'); await other.waitForFunction(() => /address/.test(document.getElementById('shared').textContent)); is('all of it is the same', other.url() === address, other.url())
  for (const bad of ['#js=AAAA', '#lua=%%%', address.slice(start.length, -9)]) { await other.evaluate(h => { document.getElementById('shared').textContent = ''; location.hash = h }, bad); await other.waitForFunction(() => document.getElementById('shared').textContent); is(`a broken address, ${bad.slice(0, 12)}`, (await other.innerText('#shared')).includes('broken'), await other.innerText('#shared')) }
  await other.context().close()
}
{ // 50 MB of blanks in a short address.
  const bomb = await page.evaluate(async () => { const b = new Uint8Array(await new Response(new Blob([new Uint8Array(5e7)]).stream().pipeThrough(new CompressionStream('deflate-raw'))).arrayBuffer()); let s = ''; for (const x of b) s += String.fromCharCode(x); return '#js=' + btoa(s).replace(/\+/g, '-').replace(/\//g, '_').replace(/=+$/, '') })
  const other = await visit(start + bomb); await other.waitForFunction(() => document.getElementById('shared').textContent); is('a text without end in an address', (await other.innerText('#shared')).includes('broken'), await other.innerText('#shared')); await other.context().close()
}

// The same editor as beside the games, with what this game has.
await page.click('#examples >> text="A mistake"'); await run(page); await page.selectOption('#language', 'ts'); await write(page, ''); await page.click('#script .cm-content'); await page.keyboard.type('const all: number = 6 * 7\ngame.', { delay: 25 }); await page.waitForSelector('.cm-tooltip-autocomplete li')
is('what the game has, while somebody writes', (await page.locator('.cm-tooltip-autocomplete li').allInnerTexts()).map(t => t.replace(/[^]*\n|^\W/g, '')).join() === 'bag,buy,gold,level,player', await page.locator('.cm-tooltip-autocomplete li').allInnerTexts())
await page.click('#run'); await page.waitForSelector('#said[data-ended=error]'); is('half a line of TypeScript', (await page.innerText('#said')).includes('script.ts:2:6: Identifier expected.') && (await marked(page)).join() === '2', await page.innerText('#said'))
await write(page, 'enum Kind { Small }\nKind.Small'); is('what does not go away with the types', (await run(page)).includes('script.ts:1:6: ') && (await marked(page)).join() === '1', await page.innerText('#said'))
await write(page, 'const all: number = 6 * 7\nall'); is('TypeScript runs without its types', /result\s+42/.test(await run(page)), await page.innerText('#said'))
await write(page, 'let all: number = 6 * 7\nall = "none"'); await page.waitForSelector('.wrong-types >> text=Type'); is('a wrong type', await page.innerText('.wrong-types') === "Line 2: Type 'string' is not assignable to type 'number'." && (await marked(page)).join() === '2', await page.innerText('.wrong-types'))
await page.click('.choice input'); await page.waitForSelector('#script .monaco-editor .squiggly-error'); is('Monaco has the text and the mark', (await page.locator('#script .view-line').allInnerTexts()).join('\n').replaceAll('\u00a0', ' ') === 'let all: number = 6 * 7\nall = "none"', await page.locator('#script .view-line').allInnerTexts())
await page.click('#examples >> text="A mistake"'); await run(page); await page.waitForSelector('#script .squiggly-error'); await page.click('.choice input'); await page.waitForSelector('#script .cm-lintRange-error'); is('and what the engine says stays with the text', (await marked(page)).join() === '9', await marked(page))

// A plugin.
const drop = (on, name, bytes) => page.evaluate(([on, name, bytes]) => { const files = new DataTransfer(); files.items.add(new File([new Uint8Array(bytes)], name)); document.querySelector(on).dispatchEvent(new DragEvent('drop', { dataTransfer: files, bubbles: true, cancelable: true })) }, [on, name, [...bytes]])
const loot = fs.readFileSync(path.join(root, at('loot.wasm'))), call = async (name, ...values) => { await page.selectOption('#function', name); for (const [i, v] of values.entries()) await page.locator('#arguments input').nth(i).fill(v); await page.click('#call'); return ended(page, '#answered') }
await page.click('#to-plugin'); await drop('#drop', 'mine.wasm', loot); await page.waitForSelector('#inside:not([hidden])')
is('what a plugin wants and has', await page.innerText('#wants') === 'game.give(i32, i32, i32)' && await page.innerText('#has') === 'memory, a memory\nopen(i32)\nforever()' && (await page.innerText('#file')).startsWith('mine.wasm, '), await page.innerText('#inside'))
{ const got = await call('open', '7'); is('a call', got.includes('which is the text "sword"') && /result\s+none/.test(got) && /cost\s+\d+ steps/.test(got), got) }
is('a wrong argument', (await call('open', 'x')).includes('argument 1 is no i32: x'), await page.innerText('#answered'))
is('a plugin without an end', (await call('forever')).includes('out of fuel'), await page.innerText('#answered')); is('and the next call', (await call('open', '1')).includes('gold'), await page.innerText('#answered'))
await drop('#drop', 'picture.wasm', Buffer.from('no plugin')); await page.waitForSelector('#answered[data-ended=error]'); is('a file that is no plugin', !await page.isVisible('#inside'), await page.innerText('#answered'))
await page.setInputFiles('#choose', path.join(root, at('loot.wasm'))); await page.waitForSelector('#inside:not([hidden])'); is('a chosen file', (await call('open', '2')).includes('gold'), await page.innerText('#answered'))
await page.click('#to-write'); await drop('#script .cm-content', 'mine.lua', Buffer.from('return 6 * 7')); await page.waitForFunction(() => document.querySelector('#script .cm-content').textContent === 'return 6 * 7'); is('a script that somebody drops', /result\s+42/.test(await run(page)), await page.innerText('#said'))

// The panel in the same folder, and back.
await page.goto(home + 'panel/index.html'); await page.waitForFunction(() => document.documentElement.dataset.ready === 'yes', null, { timeout: 60000 }); is('the panel, with the head of all pages', (await page.innerText('h1')).startsWith('Write an event') && await page.locator('#start').isEnabled(), await page.innerText('h1'));

const phone = { viewport: { width: 390, height: 844 }, hasTouch: true, ...kind === 'firefox' ? {} : { isMobile: true } }
{
  const small = await visit(start, phone); await small.tap('#examples >> text="Different players"'); await small.tap('#run'); await ended(small)
  is('a phone: the end of a run is in sight', await small.evaluate(() => { const r = document.getElementById('said').getBoundingClientRect(); return r.top >= 0 && r.top < innerHeight - 60 }), 'below the screen')
  for (const tab of ['write', 'plugin']) {
    await small.tap('#to-' + tab); if (tab === 'plugin') { await small.tap('#small'); await small.waitForSelector('#inside:not([hidden])') }
    const wide = await small.evaluate(() => document.documentElement.scrollWidth); is(`a phone, ${tab}: nothing beside the screen`, wide === 390, wide)
  }
  await small.tap('#to-write'); const [a, b] = [await small.locator('#script').boundingBox(), await small.locator('#said').boundingBox()]; is('a phone: the result below the editor', b.y >= a.y + a.height && b.width > 300, JSON.stringify([a, b])); await small.context().close()
}
// ---- the editor, for all that write in it: letters by the keyboard, and what both editors show

const inside = { plain: { text: '.cm-content', words: '.cm-tooltip-autocomplete li', chosen: '.cm-tooltip-autocomplete li[aria-selected]', says: '.cm-completionInfo', call: '.cm-tooltip.say b', marks: '.cm-lintRange-error', line: '.cm-line' }, monaco: { text: '.monaco-editor .view-lines', words: '.suggest-widget.visible .monaco-list-row', chosen: '.suggest-widget.visible .monaco-list-row.focused', says: '.suggest-details .docs', call: '.parameter-hints-widget .parameter.active', marks: '.squiggly-error', line: '.view-line' } }
const which = (page) => page.evaluate(() => document.querySelector('.monaco-editor') ? 'monaco' : 'plain'), its = async (page) => inside[await which(page)]
const seen = async (page, what) => (await page.locator((await its(page))[what]).allInnerTexts()).map(t => t.replaceAll('\u00a0', ' ').replace(/^[^\w-]+\n?|\n[^]*/g, '').trim())
// To the end of the line. On a phone it can stand on two rows, by a font that another computer has not, and the first End goes to the end of the row.
const end = async (page) => { await page.keyboard.press('End'); await page.keyboard.press('End') }
// Begins a line below this one. First into sight, for an editor has only those lines in the page.
const behind = async (page, line) => { await page.evaluate(t => scriptPage.show(scriptPage.read().split('\n').findIndex(l => l.startsWith(t)) + 1, 0), line); const one = page.locator((await its(page)).line, { hasText: line }).first(); await one.click({ position: { x: 3, y: 8 } }); await end(page); await page.keyboard.press('Enter') }
const until = (page, what, is, value, timeout = 20000) => page.waitForFunction(new Function('v', `return (${is})(v)`), value, { timeout }).then(() => true, () => { throw new Error('never: ' + what) })
const type = (page, text) => page.keyboard.type(text, { delay: 25 })

// What goes to a real game stands in got from then on, as that to the other one does.
const listen = (page) => page.evaluate(() => { if (window.got) return; window.got = []; const real = unity.SendMessage.bind(unity); unity.SendMessage = (object, method, json) => { got.push(JSON.parse(json)); real(object, method, json) } })

/** What a visitor does with the games. isReal: the build from Unity, which says what happened in its message. */
async function play(name, address, isReal, options = {}) {
  const page = await visit(address, options), asked = [], ok = (what, good, got) => is(`${name}: ${what}`, good, got), isPhone = !!options.isMobile, press = (on) => isPhone ? page.tap(on) : page.click(on)
  page.on('request', r => asked.push(r.url().replace(site, '')))
  await page.reload(); await page.waitForSelector('#tabs [role=tab]', { timeout: 120000 })
  await listen(page)
  const last = () => page.evaluate(() => got.filter(c => c.do === 'script').at(-1)), message = () => page.textContent('#message'), read = () => page.evaluate(() => scriptPage.read())
  const says = (text) => until(page, text, "t => document.getElementById('message').textContent.includes(t)", text), sent = (text) => until(page, 'sent: ' + text, "t => got.filter(c => c.do === 'script').at(-1)?.code.includes(t)", text)
  const tab = async (name) => { await press(`#tabs >> text=${name}`); await says(name + ' begins from the front.') }

  await says('topple.js begins from the front.'); ok('the tower comes first', (await page.locator('#tabs [role=tab]').first().innerText()) === 'topple.js' && await read() === texts.texts['topple.js'], await page.locator('#tabs').innerText()); await press('#tabs >> text=arena.js'); await says('arena.js begins from the front.')
  ok('the page has the games of the repository, and one in TypeScript', (await page.locator('#tabs [role=tab]').allTextContents()).join() === Object.keys(texts.texts).join() && texts.made['arena.ts'] && await read() === texts.texts['arena.js'], await page.locator('#tabs').innerText())
  const early = asked.filter(f => /editor[.\w]*\//.test(f)).map(f => path.basename(f)).sort().join()
  ok('a first visit loads neither TypeScript nor Monaco', early === 'editor.css,game.css,games.js,writer.js', early)

  for (const kind of ['plain', 'monaco']) {
    if (kind === 'monaco') { await press('.choice input'); await page.waitForSelector('.monaco-editor .view-line'); ok('Monaco comes with the switch, and has the text', await which(page) === 'monaco' && (await read()).replace('// plain\n', '') === texts.texts['towers.js'] && (await read()).includes('// plain\n'), await read()) }
    const e = inside[kind], its_ = `${kind}, `

    // Suggestions, with what they do. JavaScript, TypeScript, Lua.
    for (const [file, line, call] of [['arena.js', 'const HERO', 'move(thing: number, x: number'], ['arena.ts', 'const HERO', 'move(thing: number, x: number'], ['board.lua', 'local START_SEEDS', 'stage.move(thing: integer, x: number']]) {
      await tab(file); await behind(page, line); await type(page, 'stage.')
      // The list of the word before the point can still be there.
      await page.waitForSelector(e.words, { timeout: 60000 }); await until(page, 'the words of stage', `s => /add/.test(document.querySelector(s)?.textContent)`, e.words).catch(() => { })
      // Monaco draws only the words that are to be seen, all in their order.
      const words = (await seen(page, 'words')).map(w => w.replace(/^ƒ|\(method\).*/g, '').trim())
      ok(its_ + `${file}: stage. shows what a stage can do, and nothing else`, words.slice(0, 6).join() === 'add,burst,button,chase,corners,count', words)
      await type(page, 'mo'); await until(page, 'move is chosen', `s => /move/.test(document.querySelector(s)?.textContent)`, e.chosen)
      if (kind === 'plain' || !isPhone) { await until(page, 'the description of move', `s => /Goes there in so many seconds/.test(document.querySelector(s)?.textContent)`, e.says); ok(its_ + `${file}: and what it does`, (await page.locator('.cm-completionInfo, .suggest-details').first().innerText()).replace(/\s+/g, ' ').includes(call), await page.locator('.cm-completionInfo, .suggest-details').first().innerText()) }
      // For 75 ms after its words come, the plain editor takes Enter for a new line, so that nobody takes a word by mistake. No person is as fast as this test.
      if (isPhone) await page.tap(`${e.words} >> text=move`); else { await page.waitForTimeout(150); await page.keyboard.press('Enter') }
      await type(page, '(1, '); await until(page, 'x is the next', `s => /^x: number$/.test(document.querySelector(s)?.textContent)`, e.call)
      ok(its_ + `${file}: the word is written`, (await read()).split('\n').some(l => l.startsWith('stage.move(1, ')), (await read()).slice(0, 700))
      ok(its_ + `${file}: what is less for Lua is said`, (await page.innerText('.choice .note') === 'Lua: suggestions without types') === (file === 'board.lua'), await page.innerText('.choice .note'))
      await page.keyboard.press('Escape'); await press('#back'); await says(file + ' has changed')
    }

    // TypeScript.
    await tab('arena.ts'); ok(its_ + 'the engine gets TypeScript without its types', (await last()).code === texts.made['arena.ts'] && !/SPEED: number/.test((await last()).code), (await last()).code.slice(0, 900))
    await behind(page, 'const HERO'); await type(page, 'const wide: number = "wide"'); await sent('const wide         = "wide"')
    await until(page, 'a wrong type', "() => document.querySelector('.wrong-types').checkVisibility()"); const line = (await read()).split('\n').findIndex(l => l.startsWith('const wide')) + 1
    ok(its_ + 'a wrong type is marked and said', await page.innerText('.wrong-types') === `Line ${line}: Type 'string' is not assignable to type 'number'.` && await page.locator(e.marks).count() === 1, await page.innerText('.wrong-types'))
    const before = (await last()).id; await type(page, '\n)'); await until(page, 'a broken line', "() => document.getElementById('message').className === 'error'")
    ok(its_ + 'half a line does not go to the game', (await last()).id === before && (await message()).startsWith(`arena.ts has a mistake in line ${line + 1}.`), await message())
    await press('#back'); await says('arena.ts has changed'); await until(page, 'the mark goes', "s => !document.querySelector('.wrong-types').checkVisibility() && !document.querySelector(s)", e.marks)

    // A mistake that the engine finds, and a loop without an end.
    await tab('board.lua'); await behind(page, 'local START_SEEDS'); await type(page, 'oops()'); await until(page, 'an error', "() => document.getElementById('message').className === 'error'")
    await page.evaluate(line => scriptPage.show(line, 0), Number(/board\.lua:(\d+)/.exec(await message())?.[1] ?? 1)); await page.waitForTimeout(200)
    ok(its_ + 'the line of an error in Lua is marked', await page.locator(e.marks).count() === 1 && /board\.lua:\d+/.test(await message()), await message())
    await press('#back')
    for (const name of [...kind === 'plain' ? Object.keys(texts.texts).filter(n => n !== 'towers.js') : [], 'towers.js']) {
      await tab(name); await press('#loop'); await until(page, 'an error', "() => document.getElementById('message').className === 'error'", undefined, 60000)
      if (isReal) ok(its_ + name + ': an endless loop is stopped', /An endless loop\?/.test(await message()), await message())
      ok(its_ + name + ': it is in sight', await page.locator(e.line, { hasText: /while\s(\(true\)|true\sdo)/ }).first().waitFor({ timeout: 3000 }).then(() => true, () => false) && (await last()).code.includes(name.endsWith('.lua') ? 'while true do end' : 'while (true) {}'), await read())
      await press('#back'); await says(name + ' has changed')
    }

    // Each game keeps its text, and Ctrl+Z does not bring that of another one.
    await behind(page, 'const RANGE'); await type(page, '// ' + kind); await page.evaluate(() => [...document.querySelectorAll('#tabs [role=tab]')].find(b => b.textContent === 'arena.js').click()); await says('arena.js begins from the front.')
    if (!isPhone) { await behind(page, 'const HERO'); await page.keyboard.press('Backspace'); for (let i = 0; i < 5; i++) await page.keyboard.press('Control+z'); ok(its_ + 'Ctrl+Z ends at the text of this game', await read() === texts.texts['arena.js'], (await read()).slice(0, 200)) }
    await tab('towers.js'); ok(its_ + 'a text stays with its game', (await read()).includes('\n// ' + kind + '\n'), (await read()).slice(0, 400))
  }
  const late = [...new Set(asked.filter(f => /editor[.\w]*\//.test(f)).map(f => path.basename(f).replace(/-\w{8}\.ttf/, '.ttf')))].sort().join()
  ok('all is from the folder', late === 'codicon.ttf,editor.css,game.css,games.js,knows.js,monaco-worker.js,monaco.css,monaco.js,stage.d.lua,stage.d.ts,state.d.lua,state.d.ts,world.d.lua,world.d.ts,writer.js', late)

  // The choice stays, and the way back is there.
  const open = await page.innerText('#tabs [aria-selected=true]'); await page.reload(); await page.waitForSelector('.monaco-editor .view-line', { timeout: 60000 }); ok('the choice stays', await page.isChecked('.choice input'), 'not chosen'); await page.waitForSelector('#tabs [role=tab]', { timeout: 120000 }); await says(open + ' begins'); ok('and the game that was open', open !== 'topple.js' && await page.innerText('#tabs [aria-selected=true]') === open, open)
  await listen(page); await press('.choice input'); await page.waitForSelector('.cm-content'); ok('and back', await which(page) === 'plain' && await read() === texts.texts[open], await read())

  // Share: the address has the script, and it plays only when somebody wants it.
  await tab('arena.ts'); await page.evaluate(t => scriptPage.write(t), texts.texts['arena.ts'].replace('MONSTER_SPEED: number = 11', 'MONSTER_SPEED: number = 33')); await sent('MONSTER_SPEED         = 33'); await press('.under .btn:last-of-type'); await until(page, 'shared', "() => /address/.test(document.querySelector('.under .quiet').textContent)")
  const shared = page.url(); ok('the address has the script', shared.startsWith(address + '?game=arena.ts#arena.ts=') && shared.length < 5000, shared.slice(0, 100)); await page.context().close()
  const other = await visit(isPhone ? shared.replace('?game=arena.ts', '') : shared, options); // On the phone as the addresses were before 2027-01-02.
  await other.waitForSelector('#tabs [role=tab]', { timeout: 120000 }); const text = (on) => other.locator(on).textContent()
  await until(other, 'a game', "() => document.getElementById('message').textContent === 'arena.ts begins from the front.'"); await listen(other)
  const theirs = () => other.evaluate(() => got.filter(c => c.do === 'script' && /MONSTER_SPEED\s*= 33/.test(c.code)).length)
  ok('it says so where the visitor looks first', await other.evaluate(() => { scrollTo(0, 0); const { top, bottom } = document.querySelector('.shared').getBoundingClientRect(); return bottom > top && bottom < innerHeight / 2 }), 'below the screen')
  ok('a shared script is shown, and the game plays its own', (await other.evaluate(() => scriptPage.read())).includes('= 33') && await theirs() === 0 && await other.isVisible('.shared'), await text('#message'))
  await other.locator('.cm-line', { hasText: 'const HERO' }).click({ position: { x: 3, y: 8 } }); await end(other); await other.keyboard.type(' // read'); await other.waitForTimeout(1500); await other.click('#again'); await other.waitForTimeout(500); ok('nor when somebody writes in it', await theirs() === 0, await theirs())
  await other.click('#back'); await other.waitForTimeout(100); ok('their text goes with Change back', !await other.isVisible('.shared') && await other.evaluate(() => scriptPage.read()) === texts.texts['arena.ts'], await text('#message')); await other.evaluate(h => { location.hash = '#'; location.hash = h }, new URL(shared).hash); await other.waitForSelector('.shared:visible')
  await other.click('.shared button'); await until(other, 'their script', "() => got.some(c => c.do === 'script' && /MONSTER_SPEED\\s*= 33/.test(c.code) && c.on)"); ok('until the button', !await other.isVisible('.shared') && (await other.evaluate(() => scriptPage.read())).includes('= 33'), await text('#message'))
  await other.evaluate(() => { location.hash = '#nothing.js=AAAA' }); await until(other, 'broken', "() => /broken/.test(document.querySelector('.under .quiet').textContent)"); ok('a broken address says so', (await other.evaluate(() => scriptPage.read())).includes('= 33'), await text('.under .quiet'))
  if (isPhone) { ok('nothing beside the screen', await other.evaluate(() => document.documentElement.scrollWidth) === 390, await other.evaluate(() => document.documentElement.scrollWidth)) }
  await other.context().close()
}
{ // What the editor says of its size is true, and the page of the games did not get much larger.
  const size = (...files) => files.reduce((n, f) => n + gzipSync(fs.readFileSync(path.join(root, at('editor/' + f)))).length, 0), all = fs.readdirSync(path.dirname(path.join(root, at('editor/writer.js')))), text = fs.readFileSync(path.join(root, at('editor/writer.js')), 'utf8')
  const first = size('writer.js', 'games.js', 'editor.css'), typing = size('knows.js') / 1e6, monaco = size(...all.filter(f => /^(monaco|codicon)/.test(f))) / 1e6
  console.log(`the editor, zipped: ${Math.round(first / 1000)} KB at first, ${typing.toFixed(2)} MB with the first letter, ${monaco.toFixed(2)} MB with Monaco`)
  is('a first visit gets at most 200 KB more', first < 200_000, first); is('the page says how large the rest is', text.includes(`The suggestions load, ${typing.toFixed(1)} MB`) && text.includes(`it loads, ${monaco.toFixed(1)} MB`), [typing, monaco])
}
await play('the games', site + 'game-page/game/index.html', false)
await play('the games on a phone', site + 'game-page/game/index.html', false, phone)
if (fs.existsSync(path.join(root, 'game/Build'))) await play('the games from Unity', home + 'game/index.html', true)

for (const [who, isSafari] of [['Safari on a phone', true], ['another browser', false]]) { // The home screen: what the page says of the game that is open, at the start, by its address and after a tap. Safari takes the first manifest that it sees and no other, so it gets none.
  const all = Object.keys(texts.names), title = /<title>(.*?)</.exec(fs.readFileSync(path.join(root, 'game/index.html'), 'utf8'))[1], context = await browser.newContext(phone), page = await context.newPage(), start = site + 'game-page/game/', address = name => start + (name === all[0] ? '' : '?game=' + name); page.setDefaultTimeout(30000); page.on('pageerror', e => errors.push(String(e)))
  if (isSafari) await page.addInitScript(() => { navigator.standalone = false })
  const says = async (name, when) => {
    await page.waitForFunction(name => document.querySelector('#tabs [aria-selected=true]')?.textContent === name, name)
    const { manifest, ...got } = await page.evaluate(async () => { const at = what => document.querySelector(what), links = [...document.querySelectorAll('link[rel=manifest]')]; return { name: document.title, short_name: at('meta[name=apple-mobile-web-app-title]').content, isApp: at('meta[name=apple-mobile-web-app-capable]').content, icon: (await fetch(at('link[rel=apple-touch-icon]').href)).status, manifest: links.length > 1 ? 'more than one' : links[0] ? await (await fetch(links[0].href)).json() : null } }), { name: own, short_name } = texts.names[name]
    is(`${who}, ${name} ${when}: the page says this game`, JSON.stringify(got) === JSON.stringify({ ...isSafari ? { name: own, short_name } : { name: title, short_name: 'Games' }, isApp: 'yes', icon: 200 }) && page.url() === address(name), JSON.stringify([got, page.url()])); is(`${who}, ${name} ${when}: ${isSafari ? 'no manifest' : 'its manifest'}`, isSafari ? manifest === null : manifest?.name === own && manifest.short_name === short_name && manifest.start_url === '../index.html?game=' + name, JSON.stringify(manifest))
  }
  await page.goto(start); await says(all[0], 'at the start'); for (const name of [...all.slice(1), all[0]]) { await page.locator(`#tabs >> text="${name}"`).tap(); await says(name, 'after a tap') }
  for (const name of all) { await page.goto('about:blank'); await page.goto(start + '?game=' + name); await says(name, 'by its address') }
  await context.close()
}
{ // The folder editor beside the build of somebody else.
  const page = await visit(site + 'own/'); await page.waitForSelector('#tabs [role=tab]'); await page.click('.cm-line >> nth=1'); await type(page, 'stage.'); await page.waitForSelector('.cm-tooltip-autocomplete li')
  is('a build of somebody else keeps its scripts, and has the editor', await page.locator('#tabs').innerText() === 'shop.lua' && (await page.evaluate(() => scriptPage.read())) === 'local gold = 1\nstage.', await page.evaluate(() => scriptPage.read())); await page.context().close()
}
for (const editor of kind === 'firefox' ? [] : ['plain', 'monaco']) { // The keyboard of a phone lies over the page, and only visualViewport hears of it. There is none here, so the test takes its place.
  const page = await visit(start, { ...phone, viewport: { width: 390, height: 664 } }), left = 374
  await page.context().addInitScript(() => { let hidden = 0; const v = Object.defineProperties(new EventTarget(), Object.getOwnPropertyDescriptors({ get width() { return innerWidth }, get height() { return innerHeight - hidden }, get pageTop() { return scrollY }, get pageLeft() { return scrollX }, offsetTop: 0, offsetLeft: 0, scale: 1 })); Object.defineProperty(window, 'visualViewport', { value: v }); window.keyboard = (height) => { hidden = height; v.dispatchEvent(new Event('resize')) } })
  await page.goto(site + 'game-page/game/index.html?game=arena.js'); await page.waitForSelector('#tabs [role=tab]'); if (editor === 'monaco') { await page.tap('.choice input'); await page.waitForSelector('.monaco-editor .view-line') }
  await behind(page, 'function nextWave'); await page.evaluate(h => keyboard(innerHeight - h), left); await page.waitForTimeout(300); await type(page, 'stage.'); await page.waitForSelector(inside[editor].words); await page.waitForTimeout(500)
  const at = await page.locator(inside[editor].line, { hasText: /^\s*stage\.$/ }).first().boundingBox(), list = await page.locator(editor === 'plain' ? '.cm-tooltip-autocomplete' : '.suggest-widget.visible').boundingBox()
  is(`the keyboard of a phone, ${editor}: the line is above it`, at && at.y >= 0 && at.y + at.height <= left, JSON.stringify(at))
  is(`${editor}: so are the words, and not over the line`, list.y >= 0 && list.y + list.height <= left + 1 && list.x >= 0 && list.x + list.width <= 390 && (list.y + list.height <= at.y + 6 || list.y >= at.y + at.height - 6), JSON.stringify([at, list]))
  const letters = await page.evaluate(() => getComputedStyle(document.activeElement).fontSize); is(`${editor}: Safari does not zoom in`, parseFloat(letters) >= 16, letters)
  await page.evaluate(() => { document.activeElement.blur(); keyboard(0) }); is(`${editor}: and without it all is as before`, await page.evaluate(() => document.body.style.marginBottom + document.querySelector('.writer').style.maxHeight) === '', 'a margin'); await page.context().close()
}
if (kind !== 'firefox') { // Safari counts the scroll of the page in offsetTop too, while its keyboard is open. An iPad showed no words then.
  const page = await visit(start, { ...phone, viewport: { width: 390, height: 664 } }), left = 374
  await page.context().addInitScript(() => { let hidden = 0; const v = Object.defineProperties(new EventTarget(), Object.getOwnPropertyDescriptors({ get width() { return innerWidth }, get height() { return innerHeight - hidden }, get pageTop() { return scrollY }, pageLeft: 0, get offsetTop() { return hidden ? scrollY : 0 }, offsetLeft: 0, scale: 1 })); Object.defineProperty(window, 'visualViewport', { value: v }); window.keyboard = (height) => { hidden = height; v.dispatchEvent(new Event('resize')) } })
  await page.goto(start); await page.waitForSelector('.writer .cm-line'); await page.click('.cm-line >> nth=2'); await page.evaluate(h => keyboard(innerHeight - h), left); await page.waitForTimeout(400)
  const scrolled = await page.evaluate(() => scrollY); await end(page); await page.keyboard.type('\ngame.', { delay: 30 }); await page.waitForSelector('.cm-tooltip-autocomplete li'); await page.waitForTimeout(400)
  const at = await page.locator('.cm-line', { hasText: /^\s*game\.$/ }).first().boundingBox(), list = await page.locator('.cm-tooltip-autocomplete').boundingBox()
  is('a keyboard as in Safari: the page went down', scrolled > 0, scrolled)
  is('the line is above it', at && at.y >= 0 && at.y + at.height <= left, JSON.stringify(at))
  is('and so are the words', list && list.y >= 0 && list.y + list.height <= left + 1, JSON.stringify(list)); await page.context().close()
}
if (kind !== 'firefox') { // The page goes on a little when the list of Monaco is there already. An iPad showed it over the line that was written.
  const page = await visit(start, { ...phone, viewport: { width: 390, height: 664 } }), { words } = inside.monaco
  // As Safari does: offsetTop has the scroll in it, and has it a moment late.
  await page.context().addInitScript(() => { let late = 0; const v = Object.defineProperties(new EventTarget(), Object.getOwnPropertyDescriptors({ get width() { return innerWidth }, get height() { return innerHeight }, get pageTop() { return scrollY }, pageLeft: 0, get offsetTop() { return window.isSafari ? late : 0 }, offsetLeft: 0, scale: 1 })); Object.defineProperty(window, 'visualViewport', { value: v }); addEventListener('scroll', () => setTimeout(() => { late = scrollY }, 50)) })
  await page.goto(start); await page.waitForSelector('.writer .cm-line'); await page.tap('.choice input'); await page.waitForSelector('.monaco-editor .view-line')
  await page.click('.view-line >> nth=2'); await end(page); await page.keyboard.type('\ngame.', { delay: 30 }); await page.waitForSelector(words); await page.waitForTimeout(400)
  const line = page.locator('.view-line', { hasText: /^\s*game\.$/ }).first(), apart = async () => { const at = await line.boundingBox(), list = await page.locator('.suggest-widget.visible').boundingBox(); return Math.round(list.y > at.y ? list.y - at.y - at.height : at.y - list.y - list.height) }
  const before = await apart(); await page.evaluate(() => scrollBy(0, 11)); await page.waitForTimeout(400); const after = await apart()
  is('the list of Monaco stays at its line when the page goes on', after === before && await page.evaluate(() => scrollY) >= 11, [before, after])
  // Monaco looks for room with the place of the line in the whole page. So with the line at the upper edge of a page that is far down it finds none below, and puts the list above, where it does not fit either.
  await page.keyboard.press('Escape'); await page.waitForSelector(words, { state: 'hidden' }); await page.keyboard.press('Backspace'); await page.waitForFunction(() => window.bare = [...document.querySelectorAll('.view-line')].find(l => /^\s*game$/.test(l.textContent))); await page.waitForTimeout(300)
  await page.evaluate(() => scrollBy(0, bare.getBoundingClientRect().top - 12)); await page.waitForTimeout(300)
  await page.keyboard.type('.'); await page.waitForSelector(words); await page.waitForTimeout(400); const at = await line.boundingBox(), list = await page.locator('.suggest-widget.visible').boundingBox()
  is('nor does it lie over a line at the upper edge', at.y < 40 && list.y >= at.y + at.height - 2 && list.y + list.height <= 664, JSON.stringify([at, list]))
  await page.evaluate(() => { isSafari = true; scrollBy(0, -9) }); await page.waitForTimeout(400)
  const [margin, scrolled] = await page.evaluate(() => [document.documentElement.style.getPropertyValue('--behind'), scrollY]); is('and what Safari says late counts', margin === scrolled + 'px', [margin, scrolled]); await page.context().close()
}
{ // The policy of the page with the games: no script but those of this server, no code out of a text, and no other server.
  const page = await (await browser.newContext()).newPage(); await page.goto(site + 'game-page/game/index.html'); await page.waitForSelector('#tabs [role=tab]')
  const stopped = await page.evaluate(async () => {
    const all = []; addEventListener('securitypolicyviolation', e => all.push(e.effectiveDirective))
    document.head.append(Object.assign(document.createElement('script'), { textContent: 'window.bad = 1' })); setTimeout('window.bad = 2'); await fetch('https://example.com/').catch(() => { }); new Image().src = 'https://example.com/a.png'
    await new Promise(r => setTimeout(r, 300)); return [window.bad, ...new Set(all)].join()
  })
  is('the policy', stopped === ',script-src-elem,script-src,connect-src,img-src', stopped); await page.context().close()
}

{ const all = fs.readFileSync(path.join(root, 'licences.txt'), 'utf8'), none = ['monaco-editor', 'dompurify', 'marked', '@vscode/diff', 'codicon.ttf', 'typescript', 'ts-blank-space', '@codemirror/view', 'the script engines'].filter(n => !new RegExp(`^${n}[ ,]?.*\\n[^]*^={80}\\n${n}`, 'm').test(all)); is('the licences of all parts', !none.length, none) }
is('nothing asks another address', outside.length === 0, outside.join(' ')); is('no errors', errors.length === 0, errors.join('\n'))

if (pictures) for (const colorScheme of ['light', 'dark']) for (const [device, options] of [['desktop', {}], ['phone', phone]]) {
  fs.mkdirSync(pictures, { recursive: true }); const p = await visit(start, { ...options, colorScheme, deviceScaleFactor: 2 }), keep = async (name) => { await p.evaluate(() => { document.activeElement?.blur(); scrollTo(0, 0) }); await p.screenshot({ path: path.join(pictures, `${device}-${colorScheme}-${name}.png`), fullPage: true }) }
  for (const [name, example] of [['class', 'A class of the game'], ['mistake', 'A mistake'], ['loop', 'An endless loop']]) { await p.click(`#examples >> text="${example}"`); await run(p); await keep(name) }
  await p.click('#to-plugin'); await p.click('#small'); await p.waitForSelector('#inside:not([hidden])'); await p.locator('#arguments input').fill('7'); await p.click('#call'); await ended(p, '#answered'); await keep('plugin'); await p.context().close()
}
await browser.close(); server.close()
console.log(`page: ${right} right, ${wrong} wrong`); process.exit(wrong ? 1 : 0)
