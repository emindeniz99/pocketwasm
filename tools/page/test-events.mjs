// node test-events.mjs FOLDER [PICTURES]: the page of the event demo in Chromium by Playwright, or BROWSER=firefox or webkit where they are installed, with the folder editor that build.mjs made in FOLDER. The game is the C# of the sample on the stand-in for Unity, so all but Unity itself is real. When FOLDER has a build with the demo, that one is tried too, as far as a page can see into it.
// node test-events.mjs FOLDER serve: the same for somebody who wants to try it by hand, at the address that it prints. PORT: another one each time without it.
// PICTURES: a folder for pictures of it, on a computer and on a phone, light and dark. Needs the SDK of .NET 10.
import fs from 'node:fs'
import http from 'node:http'
import { createRequire } from 'node:module'
import os from 'node:os'
import path from 'node:path'
import { loader, standIn, theirs } from '../../test/EventDemo/stand-in.mjs'
import { base } from '../../site/where.mjs'
import { files } from './template.mjs'

const root = path.resolve(process.argv[2]), pictures = process.argv[3], work = fs.mkdtempSync(path.join(fs.realpathSync(os.tmpdir()), 'events-'))
process.on('exit', () => fs.rmSync(work, { recursive: true, force: true })); process.on('SIGINT', () => process.exit()); process.on('SIGTERM', () => process.exit())
const game = standIn(work), types = { '.html': 'text/html', '.js': 'text/javascript', '.css': 'text/css', '.wasm': 'application/wasm', '.json': 'application/json', '.txt': 'text/plain' }
// The page of the event demo in FOLDER, for a build with other names. It asks for the files of the game beside itself, and for all else where the website stands.
const made = fs.readFileSync(path.join(root, 'events/index.html'), 'utf8'), kit = JSON.parse(/id="kit">(.*?)<\/script>/.exec(made)[1]), page_ = names => made.replace(JSON.stringify(kit.build), () => JSON.stringify(files(names)))
const own = { '/page/events/index.html': page_(theirs), '/page/game/Build/g.loader.js': loader, '/page/broken/index.html': page_({ ...theirs, LOADER_FILENAME: 'none.js' }) }
// FOLDER where it stands on GitHub, and page with the stand-in.
const server = http.createServer((q, r) => {
  if (q.url.startsWith('/stand-in/')) return void game.answer(q, r)
  const name = path.normalize(decodeURIComponent(q.url.split('?')[0]).replace(/\/$/, '/index.html')), file = path.join(root, name.slice(base.length)), text = own[name] ?? (name.startsWith(base) && fs.existsSync(file) ? fs.readFileSync(file) : null)
  r.writeHead(text === null ? 404 : 200, { 'content-type': types[path.extname(name)] ?? 'application/octet-stream' }).end(text ?? '')
})
await new Promise(yes => server.listen(Number(process.env.PORT ?? 0), '127.0.0.1', yes))
const site = `http://127.0.0.1:${server.address().port}/`, address = site + 'page/events/'
if (pictures === 'serve') { console.log(address); await new Promise(() => { }) }

const kind = process.env.BROWSER ?? 'chromium', { [kind]: engine } = createRequire(import.meta.url)('playwright')
const browser = await engine.launch(kind === 'chromium' ? { args: ['--use-gl=angle', '--use-angle=swiftshader', '--enable-unsafe-swiftshader'] } : {}), outside = [], errors = []
const phone = { viewport: { width: 390, height: 664 }, hasTouch: true, ...kind === 'firefox' ? {} : { isMobile: true } }
const open = async (options = {}, where = address) => {
  const context = await browser.newContext({ viewport: { width: 1280, height: 800 }, ...options }), page = await context.newPage()
  context.on('request', r => { if (!r.url().startsWith(site) && !/^(blob|data):/.test(r.url())) outside.push(r.url()) })
  page.on('pageerror', e => errors.push(String(e))); page.on('console', m => { if (m.type() === 'error') errors.push(m.text()) })
  page.setDefaultTimeout(30000); await page.goto(where); return page
}
let right = 0, wrong = 0
const is = (what, good, got) => { if (good) right++; else { wrong++; console.log(`WRONG ${what}: ${String(got).slice(0, 600)}`) } }
const { values, script } = kit

/** The cursor behind the line `let event`. The editor has only those lines in the page that are to be seen. */
const write = page => page.evaluate(() => { const content = document.querySelector('#script .cm-content'), view = content.cmTile?.view ?? content.cmView.view, text = view.state.doc.toString(), anchor = text.indexOf('\n', text.indexOf('\nlet event\n') + 1); view.dispatch({ selection: { anchor }, scrollIntoView: true }); view.focus() })
/** Until these texts are on the screen of the game. */
const sees = async (page, ...texts) => { try { await page.waitForFunction(all => all.every(t => window.words?.includes(t)), texts, { timeout: 20000 }); return true } catch { console.log(`never on the screen: ${texts.join(' | ')}, but ${(await page.evaluate(() => window.words))?.join(' | ')}`); return false } }
const says = (page, text) => page.waitForFunction(t => document.getElementById('said').textContent.includes(t) || document.getElementById('message').textContent.includes(t), text)
const last = page => page.evaluate(() => got.filter(c => c.do === 'script').at(-1)), sent = page => page.evaluate(() => [...document.querySelectorAll('#sent [data-part]')].map(e => e.textContent).join(''))
/** The values, as the script that went has them in its first lines. */
const inside = code => new Function(`const garden = {}\n${code.slice(0, code.indexOf('// ---- Below this line'))}return { offers: { new: newOffer, big: bigOffer }, days: rewards, missed, wheel: { price: spinCosts, seed, prizes } }`)()
/** A finger on the game, as the windows are laid out: from the middle, up and to the right. After half a second, for a window has to fly in first. */
const touch = async (page, x, y) => { await page.waitForTimeout(600); const c = page.locator('#unity-canvas'), { width, height } = await c.boundingBox(), one = Math.min(width / 1080, height / 1200); await c.click({ position: { x: width / 2 + x * one, y: height / 2 - y * one } }) }
const BUY = [0, -410], TAKE = [0, -430], SPIN = [0, -448], CLOSE = [430, 522]

{ // On a computer, one thing after the other.
  const t0 = performance.now(), page = await open(); is('the page says what it is about', (await page.innerText('h1')).includes('in the store'), await page.innerText('h1'))
  is('the offer comes by itself', await sees(page, 'Spring flowers', '120'), 'not there'); console.log(`the offer is there ${((performance.now() - t0) / 1000).toFixed(1)} s after the visit, with the stand-in`)
  is('all is in sight without scrolling', await page.evaluate(() => ['price', 'seconds', 'facts', 'unity-canvas'].every(id => document.getElementById(id).getBoundingClientRect().bottom < innerHeight)), 'below the screen')
  { const { code } = await last(page); is('what goes is what stands there', await sent(page) === code && JSON.stringify(inside(code)) === JSON.stringify(values), code)
    is('and its size', await page.innerText('#bytes') === Buffer.byteLength(code).toLocaleString('en') && /^[\d,]+ of them zipped,$/.test(await page.innerText('#what')), await page.innerText('#facts')) }
  is('it is a script, and below its first lines that of the sample', await page.isVisible('[data-part=rule]') && (await last(page)).code.endsWith(script.slice(script.indexOf('// ---- what the game calls')).replace('event = JSON.parse(values)', 'event = form').replace(/\/\/ The rule: .*\nconst mine = .*\n/, '')), (await last(page)).code); is('the lines that stay as they are are folded', !await page.isVisible('[data-part=rest]') && !await page.isVisible('[data-part=days]'), 'they are there'); await page.click('.fold >> text=the windows and the buttons'); is('and a button shows them', await page.isVisible('[data-part=rest]'), 'no'); await page.click('.fold >> text=the windows and the buttons')
  is('the values alone are behind it', await page.textContent('#values') === JSON.stringify(values) && !await page.isVisible('#values') && await page.textContent('#values-size') === String(Buffer.byteLength(JSON.stringify(values))), await page.textContent('#values-size'))

  // The moment that explains it: somebody pulls the price.
  await page.focus('#pull'); for (let i = 0; i < 10; i++) await page.keyboard.press('ArrowLeft')
  is('the price in the game follows the form', await sees(page, '110') && await page.inputValue('#price') === '110', await page.inputValue('#price'))
  is('what is new is marked', (await page.locator('#sent mark').allTextContents()).join() === '110' && inside((await last(page)).code).offers.new.price === 110, await page.locator('#sent mark').allTextContents())
  is('and it says in plain words what happened', /^You changed the price from \d+ to 110\. [\d,]+ bytes went to the phone\. The app is the same as before\.$/.test(await page.innerText('#told')), await page.innerText('#told'))
  is('and how long it took', /on the screen after \d+ ms/.test(await page.innerText('#took')), await page.innerText('#took'))
  const before = await page.evaluate(() => got.length); await page.fill('#price', ''); await page.waitForTimeout(200); is('no price is no change', await page.evaluate(() => got.length) === before, 'something went')
  await page.fill('#price', '95'); is('a number that somebody writes', await sees(page, '95') && await page.inputValue('#pull') === '95', await page.inputValue('#pull'))
  await page.fill('#title', ''); await page.locator('#title').pressSequentially('Tulips "now" <b>', { delay: 120 }); is('while somebody writes, and then all of it', await sees(page, 'Tulips "now" <b>') && await page.evaluate(() => new Set(got.map(c => /title: 'T[^<]{0,11}',/.exec(c.code)?.[0]).filter(Boolean)).size) > 2, await page.evaluate(() => got.at(-1).code))
  is('and the text is still what goes', await sent(page) === (await last(page)).code && inside((await last(page)).code).offers.new.title === 'Tulips "now" <b>', (await last(page)).code)
  await page.check('input[name=picture][value=pumpkin]', { force: true }); await page.fill('#many-of-it', '2'); is('another picture and count', await sees(page, '2 pumpkins for your garden', '×2'), 'no')

  // Buy it in the game.
  await touch(page, ...BUY); await says(page, 'Bought: Tulips "now" <b>, 95 coins'); is('bought with the coins of the demo', await sees(page, '405'), 'no'); is('the way back is offered', await page.isVisible('#back-again'), 'hidden')
  await page.click('#back-again'); is('and brings the offer back', await sees(page, 'Tulips "now" <b>') && !await page.isVisible('#back-again'), 'no')
  await page.check('input[name=seconds][value="10"]', { force: true }); is('ten seconds', await page.waitForFunction(() => window.words?.some(w => /^00:(10|0\d)$/.test(w)), null, { timeout: 20000 }).then(() => true, () => false), await page.evaluate(() => words)); await says(page, 'The offer ran out'); is('it runs out by itself', await sees(page, 'Too late'), 'no')
  await page.waitForFunction(() => !words.includes('Too late')); await page.check('input[name=seconds][value="172800"]', { force: true }); is('with more time it comes again', await sees(page, 'Tulips "now" <b>', '2 d 00 h'), 'no')

  // Another player gets another offer out of the same script.
  const same = (await last(page)).code; await page.check('input[name=player][value=big]', { force: true })
  is('a big spender sees another offer', await sees(page, 'A whole orchard', '9,000', '25,000', 'Level 48'), 'no'); is('and the form has it', await page.inputValue('#title') === 'A whole orchard' && await page.inputValue('#price') === '9000', await page.inputValue('#title')); is('nothing else went to the players', (await last(page)).code === same && (await page.innerText('#told')).startsWith('Nothing new went to the phone.'), (await last(page)).code)
  is('the offer of this player stands there, and the other one is folded', await page.isVisible('[data-part=big]') && !await page.isVisible('[data-part=new]'), 'both or none')
  await page.fill('#price', '7000'); is('his price', await sees(page, '7,000'), 'no'); await page.check('input[name=player][value=new]', { force: true }); is('the other one has kept his', await sees(page, 'Tulips "now" <b>', '95', '405'), 'no')

  // Seven days. The buttons of the game open the part of the form that belongs to them.
  await touch(page, ...CLOSE); await page.waitForFunction(() => !words.includes('Tulips "now" <b>')); { const c = await page.locator('#unity-canvas').boundingBox(), one = Math.min(c.width / 1080, c.height / 1200); await page.mouse.click(c.x + 130 * one, c.y + 285 * one) }
  await page.waitForSelector('#days:not([hidden])'); is('a button in the game opens its part of the form', await sees(page, 'Daily rewards', 'Take day 1') && await page.getAttribute('#to-days', 'aria-selected') === 'true', await page.getAttribute('#to-days', 'aria-selected'))
  await page.locator('#rewards .row').nth(1).locator('input').fill('7'); await page.locator('#rewards .row').nth(1).locator('select').selectOption('sunflower'); is('another reward for day 2', await sees(page, '×7') && inside((await last(page)).code).days[1].join() === 'sunflower,7' && await page.isVisible('[data-part=days]'), (await last(page)).code)
  await touch(page, ...TAKE); await says(page, 'Day 1 taken: 50 coins'); is('taken', await sees(page, 'Come back tomorrow', '455'), 'no')
  await page.click('text="Next day"'); is('the next day', await sees(page, 'Take day 2'), 'no'); await touch(page, ...TAKE); await says(page, 'Day 2 taken: 7 sunflowers')
  await page.reload(); is('a visit later the offer comes again', await sees(page, 'Spring flowers'), 'no'); await page.click('#to-days'); is('and what is taken stays', await sees(page, 'Come back tomorrow', '455'), 'no')
  await page.click('text="Two days later"'); is('who misses a day begins again', await sees(page, 'Take day 1'), 'no'); await page.check('input[name=missed][value=wait]', { force: true }); is('or goes on, as the form says', await sees(page, 'Take day 3', 'Come when you like. Nothing gets lost.'), 'no')

  // The wheel.
  await page.focus('#to-days'); await page.keyboard.press('ArrowRight'); is('the arrow keys go through the parts', await sees(page, 'Lucky wheel', '×20 · 35%'), 'no')
  const row = n => page.locator('#prizes .row').nth(n), came = () => page.locator('.came').allTextContents(); await row(1).locator('input').last().fill('70'); is('another chance', await sees(page, '×20 · 51.9%', '×1 · 1.5%'), 'no'); is('it says that they are parts', (await page.innerText('#proof')).includes('add up to 135'), await page.innerText('#proof'))
  await row(1).locator('input').last().fill('35'); await page.click('#many'); await page.waitForFunction(() => document.querySelector('.came').textContent); const first = await came(); is('a thousand spins', Math.abs(first.reduce((n, t) => n + parseFloat(t), 0) - 100) < 0.01 && Math.abs(parseFloat(first[0]) - 35) < 7, first)
  await page.click('#many'); await page.waitForTimeout(300); is('the same seed gives the same numbers', (await came()).join() === first.join(), await came()); await page.fill('#seed', '8'); is('another seed forgets them', (await came()).join('') === '', await came()); await page.click('#many'); await page.waitForFunction(() => document.querySelector('.came').textContent); is('and gives others', (await came()).join() !== first.join(), await came())
  await touch(page, ...SPIN); await says(page, 'Seed 8, spin 1: '); const won = await page.innerText('#said li >> nth=0'); await page.click('#same'); await touch(page, ...SPIN); await says(page, ', as before'); is('the same seed gives the same spin', (await page.innerText('#said li >> nth=0')) === won + ', as before', await page.innerText('#said'))

  // The script. The editor comes when somebody opens this part.
  is('no editor before', await page.evaluate(() => performance.getEntriesByType('resource').every(r => !r.name.includes('writer.js'))), 'it is there'); await page.click('#made > summary'); await page.waitForSelector('#script .cm-line')
  await page.click('#loop'); await says(page, 'An endless loop?'); is('an endless loop is stopped, and said', (await page.innerText('#message')).endsWith('The game goes on with the script from before.') && await page.locator('#script .cm-line', { hasText: 'while (true) {}' }).isVisible(), await page.innerText('#message'))
  const drawn = await page.evaluate(() => window.drawn); await page.click('#to-days'); is('the game plays on', await sees(page, 'Daily rewards') && await page.waitForFunction(n => window.drawn > n, drawn, { timeout: 20000 }).then(() => true, () => false), 'it stands'); await page.click('#undo'); await says(page, 'The game has your script.')
  const change = (from, to) => page.evaluate(([from, to]) => { const v = document.querySelector('#script .cm-content').cmTile?.view ?? document.querySelector('#script .cm-content').cmView.view, at = v.state.doc.toString().indexOf(from); v.dispatch({ changes: { from: at, to: at + from.length, insert: to } }) }, [from, to])
  await change("'Daily rewards'", "'Each day'"); is('a change of the script shows in the window that is open', await sees(page, 'Each day'), 'no'); is('and the page shows the script of the visitor', (await sent(page)).includes("'Each day'") && await page.innerText('#bytes') === Buffer.byteLength((await last(page)).code).toLocaleString('en'), await page.innerText('#facts'))
  await page.locator('#rewards .row').nth(2).locator('input').fill('9'); await page.waitForFunction(() => got.at(-1).code?.includes("['coin', 9]") && got.at(-1).code.includes("'Each day'")); is('the form goes on, and what somebody wrote stays', await sees(page, 'Each day', '×9'), 'no'); await change("['coin', 9]", "['coin', 8]"); is('a line of the form that somebody writes over', await sees(page, 'Each day', '×8') && (await sent(page)) === (await last(page)).code, await sent(page))
  await write(page); await page.keyboard.type('\nweak()', { delay: 25 }); await says(page, 'weak is not defined'); { const { code } = await last(page), line = code.slice(0, code.indexOf('weak()')).split('\n').length; is('a mistake says its line', (await page.innerText('#message')).startsWith(`events.js:${line}:`), await page.innerText('#message')) } is('a mistake marks its line', await page.locator('#script .cm-line', { hasText: 'weak()' }).locator('.cm-lintRange-error').count() === 1 && (await page.innerText('#message')).includes('weak is not defined'), await page.innerText('#message')); is('and the window stays', await sees(page, 'Each day'), 'no')
  await page.click('#undo'); is('and back', await sees(page, 'Daily rewards'), 'no')
  await write(page); await page.keyboard.type('\ngarden.', { delay: 25 }); await page.waitForSelector('.cm-tooltip-autocomplete li', { timeout: 60000 }); is('it knows what the game offers', (await page.locator('.cm-tooltip-autocomplete li').allInnerTexts()).map(t => t.replace(/[^]*\n|^\W/g, '')).slice(0, 4).join() === 'button,coins,day,give', await page.locator('.cm-tooltip-autocomplete li').allInnerTexts()); await page.keyboard.press('Escape'); await page.click('#undo'); await says(page, 'The game has your script.')

  await page.click('#begin'); await page.click('#to-offer'); is('from the front, with what stands in the form', await sees(page, 'Spring flowers', '500'), 'no'); await page.context().close()
}

{ // On a phone.
  const page = await open(phone); is('a phone: the offer comes', await sees(page, 'Spring flowers'), 'no'); const box = s => page.locator(s).boundingBox()
  is('the game and the price are both in sight', (await box('#unity-canvas')).y >= 0 && (await box('#pull')).y + (await box('#pull')).height < 664 && (await box('#unity-canvas')).y + (await box('#unity-canvas')).height < 664, JSON.stringify([await box('#unity-canvas'), await box('#pull')]))
  for (const part of ['offer', 'days', 'wheel']) { await page.tap('#to-' + part); await page.waitForTimeout(100); is(`${part}: nothing is wider than the phone`, await page.evaluate(() => document.documentElement.scrollWidth) === 390, await page.evaluate(() => document.documentElement.scrollWidth)) }
  await page.evaluate(() => scrollTo(0, 500)); await page.waitForTimeout(200); is('the game stays while the form goes', Math.abs((await box('.phone')).y - 8) < 2, JSON.stringify(await box('.screen')))
  is('a finger finds the buttons', await page.evaluate(() => [...document.querySelectorAll('#form button, #form .seg label, .pictures label, #begin')].filter(b => b.offsetParent).filter(b => b.getBoundingClientRect().height < 32).map(b => b.textContent || b.title).join()) === '', await page.evaluate(() => [...document.querySelectorAll('#form button, #form .seg label, .pictures label, #begin')].filter(b => b.offsetParent && b.getBoundingClientRect().height < 32).map(b => (b.textContent || b.title) + b.getBoundingClientRect().height).join())); is('Safari does not zoom in', await page.evaluate(() => [...document.querySelectorAll('#form input, #form select')].every(i => parseFloat(getComputedStyle(i).fontSize) >= 16)), 'small letters')
  is('a finger on the game does not pull the page', await page.evaluate(() => getComputedStyle(document.querySelector('#unity-canvas')).touchAction) === 'none', 'it does'); await page.context().close()
}
if (kind !== 'firefox') for (const isSafari of [false, true]) { // The keyboard of a phone lies over the page. There is none here, so the test takes the place of visualViewport. Safari moves the page under it and says so in offsetTop, where it counts the scroll of the page too: an iPad said scrollY 57, offsetTop 57 and pageTop 57 at once.
  const context = await browser.newContext(phone), page = await context.newPage(), left = 330
  await page.addInitScript((isSafari) => { let hidden = 0, down = 0; const v = Object.defineProperties(new EventTarget(), Object.getOwnPropertyDescriptors({ get width() { return innerWidth }, get height() { return innerHeight - hidden }, get pageTop() { return scrollY + down }, pageLeft: 0, get offsetTop() { return down + (isSafari && hidden ? scrollY : 0) }, offsetLeft: 0, scale: 1 })); Object.defineProperty(window, 'visualViewport', { value: v }); window.keyboard = (height, moved) => { hidden = height; down = moved; v.dispatchEvent(new Event('resize')) } }, isSafari)
  await page.goto(address); await sees(page, 'Spring flowers'); await page.tap('#title'); await page.keyboard.press('End'); await page.evaluate(([h, d]) => keyboard(innerHeight - h, d), [left, isSafari ? 120 : 0]); await page.waitForTimeout(300)
  const down = isSafari ? 120 : 0, [screen, title] = await Promise.all(['.screen', '#title'].map(s => page.locator(s).boundingBox()))
  is(`the keyboard${isSafari ? ' in Safari' : ''}: the game is beside the field, and both above the keyboard`, screen.y >= down && screen.y + screen.height <= down + left && screen.height > 200 && screen.x >= title.x + title.width && title.y >= down && title.y + title.height <= down + left, JSON.stringify([screen, title])); await page.keyboard.type('!'); is('and what somebody writes shows', await sees(page, 'Spring flowers!'), 'no')
  const from = await page.evaluate(() => { scrollBy(0, -40); visualViewport.dispatchEvent(new Event('scroll')); return scrollY }); await page.waitForTimeout(400); is('and a finger that moves the page moves it for good', await page.evaluate(() => scrollY) === from, [from, await page.evaluate(() => scrollY)])
  await page.evaluate(() => { document.activeElement.blur(); keyboard(0, 0) }); await page.waitForTimeout(100); is('without it all is as before', await page.evaluate(() => document.documentElement.style.getPropertyValue('--down') || '0px') === '0px', await page.evaluate(() => document.documentElement.style.cssText)); await context.close()
}

{ // A build that is not there.
  const page = await open({}, site + 'page/broken/'); await says(page, 'A file is missing.'); is('a game that does not load says so', await page.innerText('#loads') === 'The game did not load.', await page.innerText('#loads')); await page.click('#to-days'); is('and the form still works', await page.isVisible('#days'), 'no'); errors.splice(0, errors.length, ...errors.filter(e => !/404/.test(e))); await page.context().close()
}
{ // This server only.
  const page = await (await browser.newContext()).newPage(); await page.goto(address); const stopped = await page.evaluate(async () => { const all = []; addEventListener('securitypolicyviolation', e => all.push(e.effectiveDirective)); document.head.append(Object.assign(document.createElement('script'), { textContent: 'window.bad = 1' })); await fetch('https://example.com/').catch(() => { }); new Image().src = 'https://example.com/a.png'; await new Promise(r => setTimeout(r, 300)); return [window.bad, ...new Set(all)].join() }); is('the policy', stopped === ',script-src-elem,connect-src,img-src', stopped); await page.context().close()
}

if (fs.existsSync(path.join(root, 'game/Build'))) { // The build from Unity. The page cannot read its screen: it says what it was told.
  const page = await open({}, site + base.slice(1) + 'events/'); await page.waitForFunction(() => !document.querySelector('.loads') && /on the screen/.test(document.getElementById('took').textContent), null, { timeout: 120000 }); await page.waitForTimeout(3500)
  is('Unity: the game took the script and the values', await page.innerText('#message') === '', await page.innerText('#message')); await page.fill('#price', '95'); await page.waitForTimeout(300); is('Unity: a new price', await page.innerText('#message') === '' && /after \d+ ms/.test(await page.innerText('#took')), await page.innerText('#facts')); console.log(`Unity: a new price is ${await page.innerText('#took')}, in a browser without a graphics card`)
  await touch(page, ...BUY); await says(page, 'Bought: Spring flowers, 95 coins'); is('Unity: a finger buys', true); await page.click('#to-days'); await touch(page, ...TAKE); await says(page, 'Day 1 taken: 50 coins'); await page.click('#to-wheel'); await touch(page, ...SPIN); await says(page, 'Seed 7, spin 1: '); is('Unity: takes a reward and spins', true)
  await page.click('#made > summary'); await page.waitForSelector('#script .cm-line'); await page.click('#loop'); await says(page, 'An endless loop?'); await page.click('#undo'); await says(page, 'The game has your script.'); is('Unity: an endless loop, and back', true); await page.context().close()
} else console.log('NOT TRIED: Unity itself, for the folder has no build with the event demo')

is('nothing asks another address', outside.length === 0, outside.join(' ')); is('no errors', errors.length === 0, errors.join('\n'))

if (pictures) for (const colorScheme of ['light', 'dark']) for (const [device, options] of [['computer', {}], ['phone', phone]]) {
  fs.mkdirSync(pictures, { recursive: true }); const p = await open({ ...options, colorScheme, deviceScaleFactor: 2 }), keep = async name => { await p.waitForTimeout(700); await p.screenshot({ path: path.join(pictures, `${device}-${colorScheme}-${name}.png`) }) }
  await sees(p, 'Spring flowers'); await p.fill('#price', '95'); await p.evaluate(() => document.activeElement.blur()); await keep('1-offer'); await p.locator('input[value=big]').evaluate(e => e.click()); await p.evaluate(() => scrollTo(0, 0)); await keep('2-big-spender')
  await p.locator('input[value=new]').evaluate(e => e.click()); await p.click('#to-days'); await touch(p, ...TAKE); await p.waitForTimeout(700); await p.click('text="Next day"'); await keep('3-days'); await p.click('#to-wheel'); await touch(p, ...SPIN); await says(p, 'spin 1'); await p.click('#many'); await keep('4-wheel')
  await p.click('#made > summary'); await p.waitForSelector('#script .cm-line'); await p.click('#loop'); await says(p, 'An endless loop?'); await keep('5-loop'); await p.context().close()
}
await browser.close(); server.close(); await game.end()
console.log(`events: ${right} right, ${wrong} wrong`); process.exit(wrong ? 1 : 0)
