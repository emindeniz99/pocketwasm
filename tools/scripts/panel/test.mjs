// node test.mjs FOLDER: the panel that build.mjs made, in Chromium by Playwright, or BROWSER=firefox or webkit where they are installed. SCREENSHOT=FILE keeps a picture.
import crypto from 'node:crypto'
import fs from 'node:fs'
import http from 'node:http'
import { createRequire } from 'node:module'
import path from 'node:path'
import { build, bundle } from '../disk.mjs'
import { untranslated } from './languages.mjs'
import { sign, signOrder } from '../../sign.mjs'
const kind = process.env.BROWSER ?? 'chromium', { [kind]: engine } = createRequire(import.meta.url)('playwright'), root = path.resolve(process.argv[2]), samples = new URL('../../../samples/scripts/', import.meta.url).pathname
const types = { '.html': 'text/html', '.js': 'text/javascript', '.wasm': 'application/wasm', '.json': 'application/json' }, asked = []
const server = http.createServer((q, r) => {
  const name = path.normalize(decodeURIComponent(new URL(q.url, 'http://x').pathname)), file = path.join(root, name === '/' ? 'index.html' : name)
  asked.push(name)
  if (!fs.existsSync(file)) return r.writeHead(404).end()
  r.writeHead(200, { 'content-type': types[path.extname(file)] ?? 'application/octet-stream' }).end(fs.readFileSync(file))
})
await new Promise(yes => server.listen(0, '127.0.0.1', yes))
const home = `http://127.0.0.1:${server.address().port}/`, browser = await engine.launch(), page = await browser.newPage({ viewport: { width: 1280, height: 1150 }, deviceScaleFactor: process.env.SCREENSHOT ? 2 : 1 }), outside = [], errors = []
page.on('request', r => { if (!r.url().startsWith(home) && !r.url().startsWith('blob:') && !r.url().startsWith('data:')) outside.push(r.url()) })
page.on('pageerror', e => errors.push(String(e))); page.on('console', m => { if (m.type() === 'error') errors.push(m.text()) })
page.setDefaultTimeout(10000)
let right = 0, wrong = 0
const is = (what, good, got) => { if (good) right++; else { wrong++; console.log(`WRONG ${what}: ${String(got).slice(0, 600)}`) } }
const text = (id) => page.innerText('#' + id), has = async (what, id, ...parts) => { const t = await text(id); is(what, parts.every(p => t.includes(p)), t) }
// What is hidden still has its text of before.
const until = (id, part) => page.waitForFunction(([id, part]) => !document.getElementById(id).hidden && document.getElementById(id).innerText.includes(part), [id, part]).catch(async e => is(`waits for ${part}`, false, await text(id)))
const checked = async () => { await page.click('#check'); await page.waitForFunction(() => document.getElementById('checked').dataset.passed); return text('checked') }
// The list of calls is behind a fold for a template.
const pick = async (name, id) => { await page.selectOption('#template', name); await page.waitForSelector(id); await page.click('#inside > summary') }
const write = async (id, t) => { const was = await page.evaluate(() => document.documentElement.dataset.compiled); if (id === 'script') await page.fill('.cm-content', t); else await page.evaluate(([id, t]) => { const e = document.getElementById(id); e.value = t; e.dispatchEvent(new Event('input')) }, [id, t]); await page.waitForFunction(was => document.documentElement.dataset.compiled !== was, was) }
const saved = async (after = () => { }) => { const files = []; const hear = d => files.push(d); page.on('download', hear); await page.click('#save'); await page.waitForFunction(() => /^Saved|^Not saved|\.$/.test(document.getElementById('checked').textContent)); for (let i = 0; i < 50 && files.length < 3; i++) await page.waitForTimeout(20); page.off('download', hear); const r = {}; for (const f of files) r[f.suggestedFilename()] = fs.readFileSync(await f.path()); return r }

const t0 = performance.now()
await page.goto(home); await page.waitForFunction(() => document.documentElement.dataset.ready === 'yes', null, { timeout: 60000 })
{ // A designer who is faster than the engines.
  const early = await browser.newPage(); await early.goto(home, { waitUntil: 'commit' }); await early.waitForSelector('#template option[value=offer]', { state: 'attached' }); await early.selectOption('#template', 'offer'); const was = await early.evaluate(() => document.documentElement.dataset.ready)
  await early.waitForFunction(() => document.documentElement.dataset.ready === 'yes', null, { timeout: 60000 }); is('a template before the panel is ready', was !== 'yes' && await early.isEnabled('#start') && await early.isEnabled('#check') && await early.innerText('#state') === 'Ready', `${was} ${await early.innerText('#state')}`); await early.close()
}
console.log(`ready after ${Math.round(performance.now() - t0)} ms, ${asked.length} files`)

// The offer, as a player would meet it.
await page.click('#start'); await until('shop', '400 coins')
await has('the offer', 'shop', 'Weekend chest', '50 gems', '01:00:00')
await page.click('#shop'); await until('dialog', 'buy 50 gem'); await page.click('#dialog >> text="Buy"'); await until('player', '600 coins')
await has('has bought', 'player', '50 gems, 1 skin'); is('no offer any more', !await page.isVisible('#shop'), 'there')
await has('what it costs', 'price', 'steps so far', '20,000,000')
await page.click('#again'); await until('shop', '400 coins'); await page.click('text="+1 h"'); await page.waitForFunction(() => document.getElementById('shop').hidden); await until('log', '"price":300')
// Somebody who is faster than the beginning: the hour passes after it.
await page.evaluate(() => { document.getElementById('again').click(); document.querySelector('[data-time="3600000"]').click() }); await until('log', '01:00:00  hideOffer'); await has('an hour that somebody presses at once', 'log', '00:00:00  start gives true', '"price":300')

is('the check passes', await checked() === 'Passed', await text('result')); await has('where', 'result', '3 tests give what they should, in our engine and in this browser')
if (process.env.SCREENSHOT) { await page.click('#again'); await until('shop', '400 coins'); await page.click('#shop'); await until('dialog', 'buy 50 gem'); await page.screenshot({ path: process.env.SCREENSHOT, fullPage: true }) }
let files = await saved(), about = JSON.parse(files['weekend.json'])
// The module of the panel is that of the commands: the same compilers with the same text.
// The name of the file is in it, and here it is event.ts.
const folder = fs.mkdtempSync(path.join(root, '../panel-test-')); for (const [from, to] of [['offer.ts', 'event.ts'], ['game.d.ts', 'game.d.ts']]) fs.copyFileSync(path.join(samples, from), path.join(folder, to))
const own = Buffer.from(build(bundle(path.join(folder, 'event.ts'))).wasm)
is('the module is that of build.mjs', Buffer.compare(files[JSON.parse(files['weekend.json']).module.file], own) === 0, `${Object.keys(files)} and ${own.length} bytes`)
is('what it is', about.version === 1 && about.module.sha256 === crypto.createHash('sha256').update(own).digest('hex') && about.functions.includes('pay') && JSON.parse(about.start).discount === 25, JSON.stringify(about))
const key = crypto.generateKeyPairSync('ed25519').privateKey, pem = path.join(folder, 'key.pem'); fs.writeFileSync(pem, key.export({ format: 'pem', type: 'pkcs8' }))
await page.setInputFiles('#key', pem); await page.fill('#version', '300'); await page.click('#save'); await until( 'unsaved', 'NAME.json that your server has now')
// The number of an order grows beyond the last one, whatever the version is.
const lastOrder = path.join(folder, 'last.json'), last = async (text) => { fs.writeFileSync(lastOrder, text); await page.setInputFiles('#last', []); await page.setInputFiles('#last', lastOrder) }, signedLast = signOrder(key, String(files['weekend.json']).replace('"serial": 1,', '"serial": 700,'))
await last(signedLast.replace('700', '701')); await page.click('#save'); await until( 'unsaved', 'somebody changed it')
await last(signedLast.replace('"weekend"', '"other"')); await page.click('#save'); await until( 'unsaved', 'another event')
await last(signedLast); files = await saved()
is('signed as sign.mjs signs', Buffer.compare(files['weekend.300.wasm'], sign(key, 'weekend', '300', own)) === 0, Object.keys(files).join())
{ const order = String(files['weekend.json']), o = JSON.parse(order); is('and the order for the game', o.signature && signOrder(key, order) === order && o.serial === 701 && o.game === 'com.example.sample' && o.channel === 'store' && o.module.sha256 === crypto.createHash('sha256').update(files['weekend.300.wasm']).digest('hex'), order) }
{ // Taken back: the same order, with an end that is now.
  await page.evaluate(() => { document.getElementById('stop').closest('details').open = true }); await page.click('#stop'); await until('unsaved', 'choose the NAME.json'); await last(signedLast)
  const [d] = await Promise.all([page.waitForEvent('download'), page.click('#stop')]), order = fs.readFileSync(await d.path(), 'utf8'), o = JSON.parse(order); is('the panel takes an event back', d.suggestedFilename() === 'weekend.json' && signOrder(key, order) === order && o.serial === 701 && Math.abs(Date.parse(o.ends) - Date.now()) < 60000, order); await until('stopped', 'number 701') }
await page.evaluate(() => { document.getElementById('gifts').closest('details').open = true }); for (const [gifts, says] of [['a lot', 'write gifts as'], ['10 gem, 1 skin', 'cannot give 50 gem']]) { await page.fill('#gifts', gifts); await page.click('#save'); await has('gifts: ' + gifts, 'unsaved', says) }
await page.fill('#gifts', '50 gem, 1 skin'); await page.fill('#times', '1'); await page.fill('#channel', 'test'); await last(signedLast); files = await saved(); { const o = JSON.parse(files['weekend.json']); is('the limits of the event', JSON.stringify(o.gifts) === '[{"kind":"gem","count":50},{"kind":"skin","count":1}]' && o.giftsInDay === 1 && o.channel === 'test', files['weekend.json']) }
await page.fill('#gifts', ''); await page.fill('#times', ''); await page.fill('#channel', 'store'); await page.setInputFiles('#key', []); await page.fill('#name', 'Week end'); await page.click('#save'); await has('a wrong name', 'unsaved', 'small letters')
await page.fill('#name', 'weekend'); await page.fill('#begins', '2027-01-02T00:00'); await page.fill('#ends', '2027-01-01T00:00'); await page.click('#save'); await has('ends before it begins', 'unsaved', 'before it begins')

// Mistakes, with their lines.
await write('script', 'import { pay } from "game"\nexport function start(): void {\n  pay("a lot")\n}')
await has('a wrong type', 'messages', "event.ts:3 error: Argument of type 'string'"); is('no start', await page.isDisabled('#start') && await page.isDisabled('#save'), 'can start')
await page.click('#messages button'); is('the place', await page.evaluate(() => { const s = getSelection(); return s.anchorNode.parentElement.closest('.cm-line').textContent }) === '  pay("a lot")', 'elsewhere')
is('the mistake is marked', await page.locator('.cm-lintRange-error').innerText() === '"a lot"' || await page.locator('.cm-lintRange-error').count() === 1, await page.locator('.cm-lintRange-error').count())
// The editor knows the game: a function that is not imported comes with its import.
await write('script', 'import { pay } from "game"\nexport function start(): void {\n  \n}')
await page.click('.cm-line >> nth=2'); await page.keyboard.press('End'); await page.keyboard.type('giveRew'); await page.waitForSelector('.cm-tooltip-autocomplete >> text=giveReward'); await page.waitForSelector('.cm-completionInfo >> text=once for each id'); await page.waitForTimeout(200); await page.keyboard.press('Enter')
await page.waitForFunction(() => document.querySelector('.cm-content').innerText.includes('giveReward, pay')).catch(() => is('the import comes too', false, '')); is('the word', (await page.innerText('.cm-content')).includes('\n  giveReward'), await page.innerText('.cm-content'))
await page.keyboard.type('("a", [{ kind: "'); await page.waitForSelector('.cm-tooltip.say b >> text=items'); await page.waitForSelector('.cm-tooltip-autocomplete'); is('the kinds of things', (await page.innerText('.cm-tooltip-autocomplete')).includes('skin'), await page.innerText('.cm-tooltip-autocomplete')); await page.keyboard.press('Escape')
await page.hover('.cm-line >> nth=0 >> text=pay'); await page.waitForSelector('.cm-tooltip-hover >> text=Takes coins from the player').catch(() => is('says what a word is', false, ''))
await write('tests', '{ "tests": [{ "steps": [{ "call": "start", "with": ["größe"], "gives": "GRÖSSE" }] }] }')
await write('script', 'export function start(s: string): string {\n  return s.toUpperCase()\n}')
is('what JZ does otherwise', await checked() === 'Not passed', ''); await has('it says so', 'result', 'DIFFERENT test 1, step 1', 'this browser: gives "GRÖSSE"', 'JZ on PocketWasm: gives "GRößE"', 'JZ compiles this otherwise'); await has('with a warning', 'messages', 'event.ts:2 warning: toUpperCase')
await write('tests', '{ "tests": [{ "steps": [{ "call": "start" }] }] }')
await write('script', 'export function start(): void { for (;;) { } }')
is('an endless script', await checked() === 'Not passed', ''); await has('its limit', 'result', 'Limit')
await page.click('#start'); await until('log', 'Limit'); is('the page goes on', true)
await write('script', 'export function start(): number { return 1 }'); await write('tests', '{ "tests": [] }'); is('without a test', await checked() === 'Not passed', ''); await has('says so', 'result', 'no test')
await write('tests', '{ "tests": ['); await has('tests that are no JSON', 'messages', 'tests error:')
// A script from somebody else reaches neither the network nor the page.
await write('tests', '{ "tests": [{ "steps": [{ "call": "start", "gives": 3 }] }] }')
await write('script', `export function start(): number { return 3 }`)
is('a plain script', await checked() === 'Passed', await text('result'))
const reach = await page.evaluate(async (home) => { const frame = document.createElement('iframe'); frame.setAttribute('sandbox', 'allow-scripts'); frame.src = 'frame.html'; document.body.append(frame); await new Promise(r => { frame.onload = r }); const said = new Promise(r => addEventListener('message', e => r(e.data), { once: true })); frame.contentWindow.postMessage({ code: `postMessage({ ready: true }); onmessage = async () => { let net = 'reached'; try { await fetch('${home}kit.json') } catch { net = 'nothing' } let store = 'reached'; try { await new Promise((y, n) => { const q = indexedDB.open('x'); q.onerror = n; q.onsuccess = y }) } catch { store = 'nothing' } postMessage({ net, store, origin: self.origin }) }`, job: {} }, '*'); const r = await said; frame.remove(); return r }, home)
is('the frame reaches nothing', reach.net === 'nothing' && reach.store === 'nothing' && reach.origin === 'null', JSON.stringify(reach))
errors.length = errors.filter(e => !/Content Security Policy|Fetch API cannot load/.test(e)).length

// The templates.
await pick('daily', '#f-text')
await page.click('text="New player"'); await until('dialog', 'Day 1 of 7: 50 gold')
await page.click('text="+1 min"'); is('stands still while time goes on', await page.isVisible('#dialog'), 'gone'); await page.click('#dialog >> text=Take'); await until('player', '1,050 coins'); await until('log', 'giveReward')
await page.click('#start'); await until('log', 'saved()'); is('one reward a day', !await page.isVisible('#dialog'), 'another')
await page.fill('#f-take', ''); await has('a text that is empty', 'wrong-take', 'is empty'); is('no save', await page.isDisabled('#save') && await page.isDisabled('#start'), 'can')
await page.fill('#f-take', 'Mine'); await page.fill('#f-rewards-0-count', '5000'); await has('more than the game gives', 'wrong-rewards', 'the game gives 1000 gold at a time, and this is 5000'); is('no check for it', await page.isDisabled('#check'), 'can'); await page.fill('#f-rewards-0-count', '7'); is('settings', await checked() === 'Passed', await text('result')); await page.fill('#begins', ''); await page.fill('#name', 'daily'); files = await saved(); about = JSON.parse(files['daily.json'])
is('settings are saved', JSON.parse(about.start).take === 'Mine' && JSON.parse(about.start).rewards[0].count === 7 && about.template === 'daily' && about.ends === '2027-01-01T00:00:00Z', JSON.stringify(about))
const licences = fs.readFileSync(path.join(root, 'licences.txt'), 'utf8'); is('the licences of what is in the panel', ['@codemirror/view', 'typescript', 'jz', '.NET', 'pocketwasm'].every(n => licences.includes('\n' + n)) && licences.includes('Marijn Haverbeke') && licences.includes('.NET Foundation'), licences.slice(0, 900))
is('the module is as it was tested', Buffer.compare(files[about.module.file], fs.readFileSync(path.join(root, 'templates/daily.wasm'))) === 0, 'another')
await pick('message', '#f-once'); await page.click('text="New player"'); await until('dialog', 'Thank you'); await page.click('[aria-label=Close]'); await page.waitForFunction(() => document.getElementById('dialog').hidden); await has('the message was closed', 'log', 'askNow')
await pick('treasure', '#f-picture'); if (!await page.isVisible('#remote')) await page.click('#inside > summary'); await page.fill('#remote', '{"double-weekend":"on"}'); await page.click('text="New player"'); await until('dialog', 'A treasure!'); is('its picture too', await page.waitForSelector('#dialog img[src$="/pictures/chest.png"]', { timeout: 5000 }).then(() => true, () => false), 'none'); await page.click('#dialog >> text="Open"'); await until('player', '1,200 coins'); await until('log', 'request("/events/taken"')
await page.click('#start'); await page.waitForSelector('#nothing'); is('not twice', !await page.isVisible('#dialog'), 'a window'); await has('and no more coins', 'player', '1,200 coins')
await pick('countdown', '#f-until')
await page.fill('#f-until', new Date(Date.now() + 7200000).toISOString().slice(0, 17) + '30'); await page.click('#start'); await until('badge', 'begins in'); await page.click('text="+1 h"'); await page.waitForFunction(() => /0[01]:(59|00):\d\d/.test(document.getElementById('badge').textContent)); await page.click('text="+1 h"'); await page.click('text="+1 min"'); await until('badge', 'is on')
await page.selectOption('#template', 'offer'); await page.waitForSelector('#f-title'); await page.click('text="New player"'); await until('shop', '400 coins'); await page.click('#shop'); await until('dialog', 'Buy Weekend chest for 400'); await page.click('#dialog >> text="Buy"'); await until('player', '600 coins')
// The clock of what is shown, also for clicks that do not wait for each other.
await page.click('text="New player"'); await page.waitForSelector('#shop')
is('for a designer no list of calls', !await page.isVisible('#log'), 'open')
await page.evaluate(() => { const b = document.querySelector('[data-time="60000"]'); for (let i = 0; i < 31; i++) b.click() }); await page.waitForFunction(() => document.getElementById('log').textContent.includes('00:30:00') && document.querySelector('#shop .clock').textContent.startsWith('00:29'), null, { timeout: 5000 }).catch(() => { }); await page.waitForTimeout(300); is('29 of 60 minutes are left after 31', (await text('shop')).includes('00:29:00') && (await text('shop')).includes('300 coins'), await text('shop'))
// The wheel: the chances before the turn, a prize of the game's drawing, a list in the form, and one turn a day.
await page.selectOption('#template', 'wheel'); await page.waitForSelector('#f-prizes-4-shares'); await page.click('text="New player"'); await until('dialog', '1 skin: 1 %'); await page.click('#dialog >> text="Turn"'); await until('dialog', 'You get'); await page.click('#dialog >> text="Great"'); await page.click('#start'); await page.waitForSelector('#nothing'); is('one turn a day', !await page.isVisible('#dialog'), 'another')
await page.click('text="+1 day"'); await page.click('#start'); await until('dialog', '1 skin: 1 %'); await page.click('[aria-label=Close]'); is('its name', await page.inputValue('#name') !== 'weekend', 'weekend'); await page.click('#f-prizes >> text="Add"'); is('a new prize', await page.inputValue('#f-prizes-5-count') === '1' && await page.inputValue('#f-prizes-5-shares') === '1', 'none'); await page.fill('#f-picture', 'My Wheel'); await has('a picture that is no name', 'wrong-picture', 'Picture: only small letters'); await page.fill('#f-picture', 'mine'); await page.fill('#f-prizes-5-count', '1'); is('it passes', await checked() === 'Passed', await text('result')); await has('a picture that is not here', 'result', 'no picture mine'); await page.fill('#f-prizes-5-count', '101'); await page.fill('#f-text', 'No list'); await has('no list', 'wrong-text', '{chances} has to stand somewhere'); await page.fill('#f-text', 'Two\nlines {chances}'); is('a text has lines', await page.inputValue('#f-text') === 'Two\nlines {chances}', await page.inputValue('#f-text')); await has('too many gems on a wheel', 'wrong-prizes', 'number 6: the game gives 100 gem at a time'); await page.fill('#f-prizes-5-count', '1'); is('the wheel', await checked() === 'Passed', await text('result'))
// A hunt has lists inside of a list.
await page.selectOption('#template', 'hunt'); await page.waitForSelector('#f-clues-2-places-2'); await page.click('#f-clues > button'); is('a new clue', await page.locator('#f-clues-3-places input').count() === 2, 'none'); await has('is empty yet', 'wrong-clues', 'Clues, day by day, number 4, Clue: is empty'); await page.click('[aria-label="Remove number 4"]'); await page.fill('#f-clues-0-right', '4'); await page.click('#check'); await until('result', 'clue 1: place 4 is the right one, and there are 3'); await page.fill('#f-clues-0-right', '1')
await page.click('text="New player"'); await until('dialog', 'ships sleep'); await page.click('[aria-label=Close]'); await until('badge', 'Treasure hunt'); await page.click('#badge'); await until('dialog', 'ships sleep'); await page.click('#dialog >> text="The harbour"'); await until('dialog', 'You found 100 gold!'); await page.click('#dialog >> text="Great"'); await until('badge', 'Next clue in'); await page.click('text="+1 day"'); await until('dialog', 'My arms turn')
await page.selectOption('#template', 'offer'); await page.waitForSelector('#f-buy')
// Turkish.
is('each text has a Turkish one', untranslated(samples).tr.length === 0, untranslated(samples).tr.join(' | '))
await page.selectOption('#language', 'tr'); await until('template', 'Mağazada teklif'); await has('the form', 'form', 'Başlık', 'Altın olarak fiyat'); await page.click('text="Yeni oyuncu"'); await until('shop', '50 elmas'); is('the buttons', await text('start') === 'Başlat' && await page.getAttribute('html', 'lang') === 'tr', await text('start'))
is('the examples', await page.inputValue('#f-title') === 'Hafta sonu sandığı' && await page.inputValue('#f-id') === 'weekend-chest', await page.inputValue('#f-title')); await page.fill('#f-title', 'Mein Text'); await page.selectOption('#language', 'en'); is('what somebody wrote stays', await page.inputValue('#f-title') === 'Mein Text' && await page.inputValue('#f-buy') === 'Satın al', await page.inputValue('#f-title')); await page.selectOption('#language', 'tr'); await page.fill('#f-title', ''); await has('a mistake', 'wrong-title', 'Başlık: boş'); await page.fill('#f-title', 'Sandık'); is('the check', await checked() === 'Geçti', await text('result')); await page.reload(); await page.waitForFunction(() => document.documentElement.dataset.ready === 'yes', null, { timeout: 60000 }); is('it stays Turkish', await text('start') === 'Başlat', await text('start'))
// A check says nothing about what came after it began.
await page.selectOption('#template', 'offer'); await page.waitForSelector('#f-title')
for (const [what, id, value] of [['a setting', '#f-title', 'Other'], ['a limit', '#fuel', '19']]) {
  await page.locator(id).evaluate((e, value) => { document.getElementById('check').click(); e.value = value; e.dispatchEvent(new Event('input')) }, value)
  await page.waitForFunction(() => document.getElementById('checked').dataset.passed); is(`${what} that changes while the check runs`, await text('checked') === 'Geçmedi' && await page.isDisabled('#save') && !await page.isDisabled('#check'), await text('checked') + await text('result')); is('and checked again', await checked() === 'Geçti', await text('result'))
}
await page.selectOption('#template', '')
// A failure marks its line and says it in plain words.
await page.selectOption('#language', 'en'); const broken = 'import { pay } from "game"\ninterface S { list: string[] }\nexport function start(s: S | null): number {\n  const all = s ?? { list: [] }\n  return all.list[3]!.length\n}\nexport function touched(): void { pay(5000) }'
await write('script', broken); await page.evaluate(() => { document.getElementById('settings').value = '' }); await page.click('#start'); await until('trouble', 'Line 5: The script asks for something of a value that is not there.'); is('the line is marked', await page.evaluate(() => document.querySelector('.cm-lintRange-error')?.closest('.cm-line').textContent) === '  return all.list[3]!.length', await page.locator('.cm-lintRange-error').count())
await write('tests', '{ "tests": [{ "steps": [{ "call": "start", "with": [null], "gives": 1 }] }] }'); await checked(); await has('the check says the line too', 'result', 'at event.ts:5')
await write('script', 'export function start(): void { setTimeout(() => {\n  for (;;) { } }, 5) }'); await page.click('#start'); await page.click('[data-time="1000"]'); await until('trouble', 'Line 2: The script does too much at once.')
await write('script', 'import { loadPicture } from "game"\nexport function start(): void {\n  loadPicture("a").then(() => {\n    throw new RangeError("the wrong moon") })\n}'); await page.click('#start'); await until('trouble', 'Line 4: the wrong moon')
// A template says which setting it is about.
await page.selectOption('#template', 'hunt'); await page.waitForSelector('#f-clues-0-right'); await page.fill('#f-title', 'Hunt'); await page.fill('#f-clues-1-right', '4'); await checked(); await has('the setting', 'result', 'place 4 is the right one', 'It is about the setting "Clues, day by day".'); await page.click('#start'); await until('trouble', 'It is about the setting "Clues, day by day".')
// The source that is saved, and a report of that version from a phone.
await page.fill('#f-clues-1-right', '2'); is('it passes again', await checked() === 'Passed', await text('result')); await page.fill('#name', 'hunt'); await page.fill('#version', '7'); await page.fill('#begins', ''); await page.fill('#ends', ''); files = await saved(); const source = files['hunt.7.source.json'], hunt = fs.readFileSync(path.join(samples, 'templates/hunt.ts'), 'utf8')
is('the source of this version', source && JSON.parse(source).files[0].text === hunt && JSON.parse(source).sha256 === JSON.parse(files['hunt.json']).module.sha256 && JSON.parse(source).version === 7, String(source).slice(0, 200))
// Opened again, all is as it was, and the version is the next one.
await page.selectOption('#template', ''); await page.fill('#name', 'other'); await page.setInputFiles('#open', { name: 'hunt.7.source.json', mimeType: 'application/json', buffer: source }); await until('state', 'The next version is 8'); is('a saved event', await page.inputValue('#f-title') === 'Hunt' && await page.inputValue('#f-clues-1-right') === '2' && await page.inputValue('#name') === 'hunt' && await page.inputValue('#version') === '8' && await page.inputValue('#template') === 'hunt', await page.inputValue('#name'))
is('and it passes', await checked() === 'Passed', await text('result')); await page.setInputFiles('#open', { name: 'a.json', mimeType: 'application/json', buffer: Buffer.from('{}') }); await until('state', 'no source file')
await page.selectOption('#template', ''); await page.click('#phone-failed > summary'); const line = hunt.split('\n').findIndex(l => l.includes('giveReward("clue-')) + 1
const phone = (o) => page.fill('#report', JSON.stringify({ name: 'hunt', version: 7, report: `error: Error\nline: ${line}\ncall: giveReward\nsteps: 4711`, ...o }))
await page.setInputFiles('#source', { name: 'hunt.7.source.json', mimeType: 'application/json', buffer: source }); await phone({}); await until('found', `Line ${line}: giveReward("clue-`); await has('in plain words', 'found', 'The game refused "giveReward".', 'Event hunt, version 7.'); is('that text is in the editor', await page.evaluate(() => document.querySelector('.cm-lintRange-error')?.closest('.cm-line').textContent.includes('giveReward("clue-')), 'no mark')
await page.fill('#report', [1, 2, 3].map(i => JSON.stringify({ name: i < 3 ? 'hunt' : 'other', version: 7, report: `error: Error\nline: ${line}\ncall: giveReward` })).join('\n')); await until('found', '2 times: event hunt, version 7'); await has('many reports', 'found', '1 times: event other', 'Line ')
await phone({ version: 8 }); await until('found', 'The source file is that of hunt, version 7'); await page.fill('#report', 'hello'); await until('found', 'This is no report'); await phone({ report: 'error: <img src=x onerror=alert(1)>\nline: 99:1' }); await until('found', 'Its line is in another file'); is('a report is only text', await page.locator('#found img').count() === 0, 'an element')
await page.fill('#report', 'error: Limit, out of fuel: the script took too many steps\nline: 2\nsteps: 20000000\n    at wasm-function[31]:0x1a2'); await until('found', 'A loop without an end?'); await has('its calls', 'found', 'wasm-function[31]:0x1a2'); await page.selectOption('#language', 'tr')
// Who gets an event: "Players from level 5 find a chest this weekend, with 100 gold, once."
await page.selectOption('#language', 'en'); await page.selectOption('#template', 'treasure'); await page.waitForSelector('#f-minimumLevel'); await page.fill('#f-minimumLevel', '5'); await page.fill('#level', '4'); await page.click('text="New player"'); await page.waitForSelector('#nothing'); is('a level too low', !await page.isVisible('#dialog'), 'a window')
await page.fill('#level', '5'); await page.click('text="New player"'); await until('dialog', 'You found an old chest'); await page.selectOption('#f-buyers', 'buyers'); await page.click('text="New player"'); await page.waitForSelector('#nothing'); is('has bought nothing before', !await page.isVisible('#dialog'), 'a window')
await page.check('#before'); await page.click('#f-countries button'); await page.waitForSelector('#f-countries input'); await page.fill('#f-countries input', 'DE'); await page.click('text="New player"'); await page.waitForSelector('#nothing'); is('from another country', !await page.isVisible('#dialog'), 'a window')
await page.fill('#country', 'de'); await page.click('text="New player"'); await until('dialog', 'You found an old chest'); is('Check plays a player who gets it', await checked() === 'Passed', await text('result')); await page.fill('#f-countries input', 'Germany'); await until('wrong-countries', 'two capital letters'); await page.uncheck('#before'); await page.fill('#level', '12'); await page.fill('#country', 'TR')
// Version 2: a view of parts, what happens in the game, and what an older game lacks.
await page.selectOption('#language', 'en'); await page.selectOption('#template', 'race'); await page.waitForSelector('#f-levels'); await page.fill('#f-levels', '3'); await page.fill('#f-until', new Date(Date.now() + 6900000).toISOString().slice(0, 17) + '30'); await page.fill('#days', '0'); await page.fill('#f-minimumDays', '1'); await page.click('text="New player"'); await page.waitForSelector('#nothing'); is('too new a player', !await page.isVisible('#view'), 'a view')
await page.fill('#days', '3'); await page.click('text="New player"'); await until('view', '0 / 3'); await has('its text', 'view', 'Win 3 levels and get', 'Play', 'Close', '01:5'); const clockOf = async () => (await text('view')).match(/01:5\d:\d\d/)?.[0], early = await clockOf(); is('its picture', await page.isVisible('#view img[src$="/pictures/chest.png"]'), 'none')
await page.click('text="+1 min"'); await page.waitForFunction((early) => !document.getElementById('view').textContent.includes(early), early); const later = await clockOf(); await page.click('#tell'); await until('view', '1 / 3'); is('a move plays once', await page.locator('#view .fade').count() === 0, 'again'); is('the bar', Math.abs(await page.evaluate(() => document.querySelector('#view progress').value) - 1 / 3) < .01, ''); is('the clock goes on after a change', later < early && await clockOf() === later, early + ' ' + later + ' ' + await clockOf())
await page.selectOption('#what', 'levelLost'); await page.click('#tell'); await page.selectOption('#what', 'levelWon'); await page.click('#view >> text="Play"'); await page.waitForSelector('#view', { state: 'hidden' }); await page.click('#inside > summary'); await until('log', 'openScreen("levels", null)'); await page.click('#badge'); await until('view', '1 / 3'); await page.click('#view >> text="Close"'); await page.click('#tell'); await page.click('#tell'); await until('log', 'comes after 5 seconds, or at a touch'); is('no window just after a close', !await page.isVisible('#dialog'), 'a window'); await page.click('text="+1 min"'); await until('dialog', 'You did it!'); await until('log', 'track("done"')
is('it passes', await checked() === 'Passed', await text('result')); await page.fill('#version', '1'); await page.fill('#begins', ''); await page.fill('#ends', ''); files = await saved(); about = JSON.parse(files[Object.keys(files).find(f => /^[a-z-]+\.json$/.test(f))]); is('what an older game can do without', about.optional.includes('showView') && about.optional.includes('track') && !about.optional.includes('save') && about.functions.includes('save'), JSON.stringify(about.optional))
await page.selectOption('#template', ''); const parts = `import { changeView, showView, type Part } from "game"
const line = (i: number): Part => ({ kind: "text", id: "l" + i, in: "s", text: "line " + i })
let said = ""
export function start(): void {
  showView([{ kind: "tabs", id: "t" }, { kind: "column", id: "a", in: "t", text: "First" }, { kind: "column", id: "b", in: "t", text: "Second" },
    { kind: "field", id: "name", in: "a" }, { kind: "text", id: "echo", in: "a", text: "-" }, { kind: "scroll", id: "s", in: "b" }, line(0), line(1), { kind: "button", id: "less", text: "Less" }])
}
export function used(id: string, text: string): void {
  if (id === "name") changeView([{ kind: "text", id: "echo", text: "Hello " + text }])
  if (id === "less") changeView([{ kind: "gone", id: "l0" }])
  said += id
}
export function wrong(): void { showView([{ kind: "text", in: "nobody" }]) }`
await write('script', parts); await has('newer than some players', 'messages', 'showView came with version 2 of the game, and some players still have version 1'); await page.evaluate(() => { document.getElementById('settings').value = '' }); await page.click('#start'); await until('view', 'Second'); await page.click('#view input'); await page.keyboard.type('Ada'); await until('view', 'Hello Ada'); is('the field keeps the keys', await page.evaluate(() => document.activeElement.value) === 'Ada', await page.evaluate(() => document.activeElement.outerHTML))
await page.click('#view >> text="Second"'); await until('view', 'line 0'); await page.click('#view >> text="Less"'); await page.waitForFunction(() => !document.getElementById('view').textContent.includes('line 0')); await has('the open tab stays', 'view', 'line 1')
await write('script', parts.replace('{ kind: "field", id: "name", in: "a" }', '{ kind: "button", in: "a" }')); await page.click('#start'); await until('trouble', 'Line 5: a button needs an id'); await page.selectOption('#language', 'en')
// Things in the scene, an ad and a reminder.
await page.selectOption('#template', 'balloon'); await page.waitForSelector('#f-thing'); await page.fill('#coins', '1000'); await page.click('text="New player"'); await until('things', 'sky-right'); is('its picture', await page.isVisible('#things img[alt=balloon]'), 'none'); await page.click('#things button'); await until('dialog', 'The balloon had 50 gold on board.'); is('it went', !await page.isVisible('#things'), 'there')
await page.click('#dialog >> text="Again, for an ad"'); await until('dialog', 'Here the game shows one'); await page.click('#dialog >> text="Watched to the end"'); await until('dialog', '50 gold more'); await has('twice', 'player', '1,100 coins'); await page.click('#dialog >> text="Great"'); is('a reminder', await page.evaluate(() => document.getElementById('log').textContent.includes('remind("tomorrow"')), 'none'); await page.selectOption('#template', '')
// A price belongs to the button that says it, and the game asks for all else.
await write('script', `import { pay, showView } from "game"
export function start(): void { try { pay(5) } catch (e) { console.log((e as Error).message) } showView([{ kind: "button", id: "buy", text: "Buy", price: 100 }]) }
export function used(id: string): void { if (id === "buy") { pay(100); console.log("paid 100") } }`); await page.fill('#coins', '1000'); await page.click('text="New player"'); await until('dialog', 'The game asks'); is('no view yet', !await page.isVisible('#view'), 'a view'); await page.click('#dialog >> text="Pay"'); await until('view', 'Buy 🪙 100'); await has('paid', 'player', '995 coins'); await page.click('#view >> text="Buy"'); await until('log', 'paid 100'); await has('and not asked again', 'player', '895 coins')
await page.click('text="New player"'); await until('dialog', 'The game asks'); await page.click('[aria-label=Close]'); await until('log', 'the player does not want to pay'); await has('nothing paid', 'player', '1,000 coins'); await page.click('text="+1 min"'); await until('view', 'Buy'); await page.selectOption('#language', 'tr')
// Thousands of lines: the page goes on, and says how many it left out.
await write('script', 'export function start(): void { for (let i = 0; i < 15000; i++) console.log(i) }'); await page.click('#start'); await page.waitForFunction(() => document.getElementById('log').lastElementChild?.textContent.includes('14999')).catch(async () => is('the last line', false, (await text('log')).slice(-300))); is('the last lines', await page.evaluate(() => document.getElementById('log').childElementCount) === 501, await page.evaluate(() => document.getElementById('log').childElementCount)); await has('and how many before', 'log', 'Bunlardan önceki 14.500 satır')
// What a script of its own asks for goes by the same table.
await page.selectOption('#language', 'en'); await write('script', 'import { giveItems } from "game"\nexport function start(): void { try { giveItems([{ kind: "gem", count: 60 }, { kind: "gem", count: 41 }]) } catch (e) { console.log((e as Error).message) } }'); await write('tests', '{ "tests": [{ "steps": [{ "call": "start" }] }] }')
is('a list that the game refuses', await checked() === 'Not passed', await text('result')); await has('says why', 'result', 'the game refuses giveItems: an event cannot give 101 gem'); await page.click('#start'); await until('log', 'an event cannot give 101 gem')
is('nothing from another server', outside.length === 0, outside.join(' ')); is('no error of the page', errors.length === 0, errors.join('\n'))
await browser.close(); server.close()
console.log(`panel in ${kind}: ${right} right, ${wrong} wrong`); process.exit(wrong ? 1 : 0)
