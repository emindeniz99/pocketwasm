// The page: its engine with all cases, and its button "Run it on a server too" with the Worker behind it.
import fs from 'node:fs'
import path from 'node:path'

export default async function ({ is, all, address, home, at, apart, ours, theirs, most, pictures, playwright }) {
  const browser = await playwright.chromium.launch(), outside = [], errors = []
  const visit = async (options = {}) => {
    const context = await browser.newContext({ viewport: { width: 1280, height: 1000 }, ...options }), page = await context.newPage()
    context.on('request', r => { if (!r.url().startsWith(home) && !/^(blob|data):/.test(r.url())) outside.push(r.url()) }); page.on('pageerror', e => errors.push(String(e)))
    page.setDefaultTimeout(60000); await page.goto(home + 'play/'); return page
  }

  // ---- the two engines of the page: for scripts, and that of the panel for events. They get what the page gives them.
  const page = await visit(), engines = await page.evaluateHandle(files => {
    const open = (file) => { const w = new Worker(file, { type: 'module' }); return { w, ready: new Promise(yes => w.addEventListener('message', ({ data }) => data.ready && yes())) } }
    const both = { script: open(files[0]), event: open(files[1]) }
    return { ask: async (which, job) => { const { w, ready } = both[which]; await ready; return new Promise(yes => { w.addEventListener('message', function one({ data }) { if (data.id === job.id) { w.removeEventListener('message', one); yes(data) } }); w.postMessage(job) }) } }
  }, [at('engine.js'), at('panel/engine.js')].map(f => home + f))
  const lines = (facts) => facts.map(f => `${f.name}: ${f.text}`).join('\n')
  // As page.js makes facts of it. A line without a word goes on with the one before.
  const facts = (said) => { const r = []; for (const line of said.replace(/\n$/, '').split('\n')) { const [, name, text] = /^(prints|calls|result|cost|error|wrong|waits|wants|has): (.*)$/s.exec(line) ?? []; if (name) r.push({ name, text }); else if (r.length) r.at(-1).text += '\n' + line; else r.push({ name: 'error', text: line }) } return r }
  let count = 0
  for (const [id, c] of all.entries()) {
    if (c.page === false) continue
    count++
    const net = JSON.parse(c.net)
    if (c.event) {
      const got = await engines.evaluate((e, [id, event, plan, fuel, bytes]) => e.ask('event', { id, do: 'play', plan, wasm: Uint8Array.from(atob(event), x => x.charCodeAt(0)), fuel, bytes }), [id, c.event, c.tests, c.at.steps, c.at.megabytes << 20])
      const want = net.lines ?? '!' + net.error; is(`${c.name}: the panel gives the bytes of .NET`, got.lines === want, apart(want, got.lines ?? JSON.stringify(got)))
    } else {
      const { said, error } = await engines.evaluate((e, job) => e.ask('script', job), { id, name: 'script.' + c.language, file: c.script, engine: c.language === 'js' ? 'quickjs' : 'lua', words: ['-steps', String(c.at.steps / 1e6), '-memory', String(c.at.megabytes), '-clock', String(c.clock), '-seed', String(c.seed)] })
      const want = lines(theirs(net)), got = error ?? lines(ours(facts(said), net)); is(`${c.name}: the page gives the bytes of .NET`, got === want, apart(want, got))
    }
  }
  console.log(`${count} cases on the page`)

  // ---- the button
  const press = async (p) => { await p.click('#too'); await p.waitForSelector('#both[data-ended]'); return p.innerText('#equal') }, texts = (p) => p.evaluate(() => ['here', 'there'].map(id => document.getElementById(id).innerText))
  const write = (text) => page.fill('#script .cm-content', text)
  is('nobody asked the server until now', outside.length === 0, outside)
  for (const name of await page.locator('#examples button').allInnerTexts()) {
    await page.click(`#examples >> text="${name}"`); const said = await press(page), [here, there] = await texts(page)
    is(`${name}: equal, and both are there`, (here.startsWith('error') || here.includes('\nerror') ? said === 'Equal, to the last letter' : /^Equal, to the last letter and after the same [\d,]+ steps$/.test(said)) && here === there && here.length > 10, [said, here, there].join('\n'))
  }
  { const [here, there] = await page.evaluate(() => [...document.querySelectorAll('.beside h3')].map(h => h.innerText)); is('the time of each', /^In your browser \d+ ms$/.test(here) && /^On a server of Cloudflare \d+ ms, with the way there and back$/.test(there), [here, there]) }
  is('side by side', await page.evaluate(() => { const [a, b] = [...document.querySelectorAll('.beside > section')].map(e => e.getBoundingClientRect()); return a.top === b.top && a.right <= b.left + 1 && a.width > 300 }), 'below each other')
  await page.selectOption('#language', 'js'); await write('console.log(new Date().toISOString(), Math.random()); game.gold')
  { const said = await press(page), [here] = await texts(page); is('the time and luck are the same too', said.startsWith('Equal') && here.includes(new Date().toISOString().slice(0, 13)), said + here); await press(page); is('and others at the next press', (await texts(page))[0] !== here, here) }
  await write('for (let i = 0; i < 30000; i++) console.log("line " + i)'); { const said = await press(page), [here] = await texts(page); is('an answer that is cut', said.startsWith('Equal') && /[\d,]+ more lines/.test(here), said + here.slice(-200)) }
  await page.selectOption('#language', 'ts'); await write('const n: number = game.gold\nn * 2'); { const said = await press(page), [here] = await texts(page); is('TypeScript runs without its types in both', /^Equal, to the last letter and/.test(said) && here.includes('240'), said + here) }
  await write('const n: number = = 5'); { const said = await press(page); is('a line that is no TypeScript goes to no server', said.startsWith('Line 1: '), said) } await page.selectOption('#language', 'js')
  await page.fill('#steps', '1'); await write('let n = 0; for (let i = 0; i < 1e5; i++) n += i; n'); { const said = await press(page), all = await texts(page); is('the limit of the visitor holds in both', said === 'Equal, to the last letter' && all.every(t => t.includes('out of fuel')) && await page.innerText('#less') === '', said + all) } await page.fill('#steps', '1000'); { const said = await press(page); is('a server that allows less says so', said.startsWith('Equal') && (await page.innerText('#less')) === `This server allows ${most.steps.toLocaleString('en')} steps, so your browser got no more.`, await page.innerText('#less')) } await page.fill('#steps', '20')
  // A server that is another one: the page has to see it.
  for (const [what, change] of [['another result', a => ({ ...a, text: '6' })], ['one step more', a => ({ ...a, steps: a.steps + 1 })], ['a line less', a => ({ ...a, prints: a.prints.slice(1) })], ['another letter', a => ({ ...a, prints: [a.prints[0].replace('a', 'á')] })], ['an error', a => ({ ...a, error: 'script: no' })]]) {
    await write('console.log("a word"); 5'); await page.route(address + '/', async r => { const got = await r.fetch(); await r.fulfill({ response: got, json: change(await got.json()) }) }); const said = await press(page); await page.unroute(address + '/')
    is(`${what} is not equal`, said.startsWith('Not equal') && await page.locator('#both li.other').count() > 0, said)
  }
  // And one that does not answer.
  await page.route(address + '/', r => r.abort()); is('no answer', (await press(page)).startsWith('The server gave no answer'), await page.innerText('#equal')); await page.unroute(address + '/')
  await page.route(address + '/', r => r.fulfill({ status: 429, json: { wrong: 'too many requests from you: wait a minute' }, headers: { 'access-control-allow-origin': '*' } })); is('too many', await press(page) === 'The server says: too many requests from you: wait a minute', await page.innerText('#equal')); await page.unroute(address + '/')
  await write('1 + 1'); is('and it works again', (await press(page)).startsWith('Equal'), await page.innerText('#equal'))
  await page.click('#run'); await page.waitForSelector('#said[data-ended]'); is('the first button works as before', /result\s+2\n/.test(await page.innerText('#said')), await page.innerText('#said'))
  // The Content Security Policy: this address and no other.
  is('the page may ask no other address', await page.evaluate(() => fetch('http://127.0.0.1:9/', { method: 'POST' }).then(() => 'asked', () => new Promise(r => setTimeout(() => r(window.blocked), 100))), page.evaluate(() => { addEventListener('securitypolicyviolation', e => { window.blocked = e.effectiveDirective }) })) === 'connect-src', 'it may')
  is('it asked the Worker, and nobody else', outside.every(u => u === address + '/' || u === 'http://127.0.0.1:9/') && outside.length > 10, [...new Set(outside)].join(' ')); is('no errors', errors.length === 0, errors.join('\n'))

  const phone = { viewport: { width: 390, height: 844 }, hasTouch: true, isMobile: true }
  { const small = await visit(phone); await small.tap('#examples >> text="Lua"'); await press(small); is('a phone: nothing beside the screen', await small.evaluate(() => document.documentElement.scrollWidth) === 390, 'too wide'); await small.context().close() }
  if (pictures) for (const colorScheme of ['light', 'dark']) for (const [device, options] of [['desktop', {}], ['phone', phone]]) {
    fs.mkdirSync(pictures, { recursive: true }); const p = await visit({ ...options, colorScheme, deviceScaleFactor: 2 })
    for (const name of ['A class of the game', 'An endless loop']) { await p.click(`#examples >> text="${name}"`); await press(p); await p.screenshot({ path: path.join(pictures, `${device}-${colorScheme}-${name.split(' ').at(-1)}.png`), fullPage: true }) }
    await p.context().close()
  }
  return browser
}
