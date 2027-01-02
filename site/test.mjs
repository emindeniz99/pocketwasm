// node test.mjs FOLDER [PICTURES]: the whole website that build.mjs made, in Chromium by Playwright, or BROWSER=firefox or webkit where they are installed. PICTURES: a folder for pictures of it.
// links.mjs looks through the files without a browser; ../tools/page/test.mjs and test-events.mjs play the pages play/, game/ and events/ in full. This one visits all pages, and plays what the front page has.
import fs from 'node:fs'
import http from 'node:http'
import { createRequire } from 'node:module'
import path from 'node:path'
import { gzipSync } from 'node:zlib'
import { toAddress } from '../tools/page/page/address.js'
import { stripper } from '../tools/typescript/typescript.mjs'
import { guides } from './guides.mjs'
import { named } from './names.mjs'
import { base } from './where.mjs'

const kind = process.env.BROWSER ?? 'chromium', { [kind]: engine } = createRequire(import.meta.url)('playwright'), root = path.resolve(process.argv[2]), pictures = process.argv[3], words = JSON.parse(fs.readFileSync(new URL('src/words.json', import.meta.url), 'utf8')), { at: now } = named(root)
const types = { '.html': 'text/html', '.js': 'text/javascript', '.css': 'text/css', '.wasm': 'application/wasm', '.json': 'application/json', '.svg': 'image/svg+xml', '.webp': 'image/webp', '.avif': 'image/avif', '.mp4': 'video/mp4', '.webm': 'video/webm', '.png': 'image/png', '.gif': 'image/gif', '.woff2': 'font/woff2', '.md': 'text/markdown', '.txt': 'text/plain', '.xml': 'text/xml' }
const server = http.createServer((q, r) => {
  const name = decodeURIComponent(q.url.split('?')[0]); let file = name.startsWith(base) ? path.join(root, path.normalize('/' + name.slice(base.length))) : ''
  if (file && fs.existsSync(file) && fs.statSync(file).isDirectory()) file = path.join(file, 'index.html')
  if (!file || !fs.existsSync(file)) return r.writeHead(404).end()
  const all = fs.readFileSync(file), [, from, to] = /bytes=(\d+)-(\d*)/.exec(q.headers.range) ?? []
  if (from === undefined) return r.writeHead(200, { 'content-type': types[path.extname(file)] ?? 'application/octet-stream', 'content-length': all.length, 'accept-ranges': 'bytes' }).end(all)
  const part = all.subarray(+from, to ? +to + 1 : undefined); r.writeHead(206, { 'content-type': types[path.extname(file)], 'content-length': part.length, 'content-range': `bytes ${from}-${+from + part.length - 1}/${all.length}` }).end(part)
})
await new Promise(yes => server.listen(0, '127.0.0.1', yes))
const site = `http://127.0.0.1:${server.address().port}`, home = site + base, outside = [], errors = []
const browser = await engine.launch(kind === 'chromium' ? { args: ['--use-gl=angle', '--use-angle=swiftshader', '--enable-unsafe-swiftshader'] } : {})
const worker = fs.readFileSync(path.join(root, 'index.html'), 'utf8').match(/data-server="([^"]*)"/)?.[1], hasGame = fs.existsSync(path.join(root, 'game/Build')), hasEngine = fs.existsSync(path.join(root, now('engine.js')))
const open = async (address, options = {}, before) => {
  const context = await browser.newContext({ viewport: { width: 1280, height: 900 }, ...options }), page = await context.newPage()
  context.on('request', r => { if (!r.url().startsWith(home) && !/^(blob|data):/.test(r.url()) && !(worker && r.url().startsWith(worker))) outside.push(r.url()) })
  page.on('pageerror', e => errors.push(`${address}: ${e}`)); page.on('console', m => { if (m.type() === 'error') errors.push(`${address}: ${m.text()} ${m.location().url}`) })
  page.setDefaultTimeout(30000); await before?.(page); await page.goto(home + address); return page
}
let right = 0, wrong = 0
const is = (what, good, got) => { if (good) right++; else { wrong++; console.log(`WRONG ${what}: ${String(got).slice(0, 600)}`) } }
const phone = { viewport: { width: 390, height: 844 }, hasTouch: true, ...kind === 'firefox' ? {} : { isMobile: true } }, live = name => `[data-live="${name}"]`, plays = page => page.waitForSelector(`${live('stage')}[data-state=plays]`, { timeout: 120000 })
const wide = page => page.evaluate(() => document.documentElement.scrollWidth - innerWidth)

/** Words that are too weak on what is behind them, below 4.5 to 1, or 3 for large ones. A picture or a fade behind them is left out, for nobody can say one colour of it. */
const weak = page => page.evaluate(() => {
  const pen = document.createElement('canvas').getContext('2d', { willReadFrequently: true })
  const colour = css => { pen.clearRect(0, 0, 1, 1); pen.fillStyle = css; pen.fillRect(0, 0, 1, 1); const [r, g, b, a] = pen.getImageData(0, 0, 1, 1).data; return [r, g, b, a / 255] }
  const over = (a, b) => [0, 1, 2].map(i => a[i] * a[3] + b[i] * (1 - a[3])).concat(1), light = c => [0.2126, 0.7152, 0.0722].reduce((n, w, i) => { const v = c[i] / 255; return n + w * (v <= 0.03928 ? v / 12.92 : ((v + 0.055) / 1.055) ** 2.4) }, 0)
  const found = new Set(), walk = document.createTreeWalker(document.body, NodeFilter.SHOW_TEXT)
  for (let t; (t = walk.nextNode());) {
    const e = t.parentElement
    if (!t.data.trim() || !e.checkVisibility({ opacityProperty: true, visibilityProperty: true }) || e.closest('svg, script, style, [aria-disabled], [disabled], .sr-only, .skip')) continue
    const style = getComputedStyle(e); let back = null, isPicture = false
    for (let up = e, layers = []; up; up = up.parentElement) { const s = getComputedStyle(up); if (s.backgroundImage !== 'none') { isPicture = true; break } const c = colour(s.backgroundColor); if (c[3]) layers.push(c); if (c[3] === 1 || !up.parentElement) { back = layers.reduceRight((below, one) => over(one, below), [255, 255, 255, 1]); break } }
    if (isPicture) continue
    const [a, b] = [light(over(colour(style.color), back)), light(back)].sort((x, y) => y - x), is = (a + .05) / (b + .05), large = parseFloat(style.fontSize) >= 24 || parseFloat(style.fontSize) >= 18.6 && style.fontWeight >= 700
    if (is < (large ? 3 : 4.5) - .02) found.add(`${is.toFixed(1)} “${t.data.trim().slice(0, 30)}”`)
  }
  return [...found].slice(0, 8)
})

// HALF=1: all pages, and the way from each to each. HALF=2: what one can do on them. Without it both, one after the other.
const half = process.env.HALF, end = async () => { is('nothing asks another address', !outside.length, outside.join(' ')); is('no errors', !errors.length, errors.join('\n')); await browser.close(); server.close(); console.log(`site${half ? ', half ' + half : ''}: ${right} right, ${wrong} wrong`); process.exit(wrong ? 1 : 0) }

if (half !== '2') { // Each page once, on a phone of 360 points and on a computer, light and dark.
  const all = ['', 'docs/', ...guides.map(g => `docs/${g.slug}/`), '404.html'], small = await open('', { ...phone, viewport: { width: 360, height: 740 } }), large = await open('', { reducedMotion: 'reduce' })
  for (const [i, one] of all.entries()) {
    await small.goto(home + one); await large.goto(home + one)
    is(`${one || 'the front page'} is no wider than a phone of 360`, await wide(small) <= 0, await wide(small)); is(`${one || 'the front page'} is no wider than the screen`, await wide(large) <= 0, await wide(large))
    is(`${one || 'the front page'} has one title`, await large.locator('h1').count() === 1, await large.locator('h1').count())
    // All are made in the same way, so some are enough for the colours.
    if (i % 8 && i > 2) continue
    for (const colorScheme of ['light', 'dark']) { await large.emulateMedia({ colorScheme, reducedMotion: 'reduce' }); await large.reload(); const all = await weak(large); is(`${one || 'the front page'}, ${colorScheme}: letters are strong enough`, !all.length, all.join(', ')) }
  }
  for (const one of ['play/index.html', 'events/index.html', 'game/index.html'].filter(f => fs.existsSync(path.join(root, f)))) for (const colorScheme of ['light', 'dark']) { const page = await open(one, { colorScheme }); await page.waitForTimeout(800); const all = await weak(page); is(`${one}, ${colorScheme}: letters are strong enough`, !all.length, all.join(', ')); is(`${one} has the way home`, await page.locator(`.look-head a.look-name`).evaluate(a => a.pathname) === base, await page.locator('.look-head a').first().getAttribute('href')); await page.context().close() }
  await small.context().close(); await large.context().close()
}

if (half !== '2') { // Somebody goes through all tabs, from each page to each other one. The head is the same everywhere: as high, the logo and the words at the same places, and only the mark of the page moves on.
  const tabs = { Events: 'events/', Games: 'game/', Code: 'play/', Docs: 'docs/' }, from = ['', ...Object.values(tabs).filter(one => fs.existsSync(path.join(root, one, 'index.html'))), 'docs/scripts/', 'panel/', '404.html'].filter(one => fs.existsSync(path.join(root, one.replace(/\/$|^$/, '/index.html'))))
  const head = page => page.evaluate(() => { const at = e => { const { x, y, width, height } = e.getBoundingClientRect(); return [x, y, width, height].map(n => Math.round(n * 10) / 10) }, one = s => document.querySelector(s); return { head: at(one('.look-head')), logo: at(one('.look-head .look-name svg')), name: at(one('.look-head .look-name')), tabs: [...document.querySelectorAll('.look-tabs a')].map(a => [a.textContent, a.pathname, ...at(a)]), wide: document.documentElement.clientWidth, light: at(one('.look-light')), back: [one('html'), document.body, one('.look-head'), one('.foot')].map(e => getComputedStyle(e).backgroundColor), edge: document.querySelector('meta[name=theme-color]').content, letters: getComputedStyle(one('.look-tabs')).font, scheme: getComputedStyle(document.documentElement).colorScheme, sky: getComputedStyle(one('.hero, .lost')).backgroundImage } }), here = page => page.evaluate(() => [...document.querySelectorAll('.look-tabs [aria-current]')].map(a => a.textContent).join())
  for (const [what, options] of [['a computer', {}], ['a tablet', { viewport: { width: 768, height: 1024 } }], ['a phone', phone], ['a small phone', { ...phone, viewport: { width: 360, height: 640 } }]]) for (const colorScheme of ['light', 'dark']) {
    const page = await open('404.html', { ...options, colorScheme, reducedMotion: 'reduce' }), all = await head(page), first = JSON.stringify(all), cover = what.endsWith('phone')
    // The front page of a phone has Docs and GitHub alone in one row of 52, and the other three behind a button in their part. Logo and switch stand where they do on all others.
    if (cover) {
      await page.goto(home); const { head: at, logo, name, light, tabs: some, back, scheme } = await head(page), seen = await page.evaluate(() => [...document.querySelectorAll('.look-head a, .look-head button')].filter(e => e.checkVisibility()).map(e => { const { left, right, top, bottom } = e.getBoundingClientRect(); return { text: e.textContent, left, right, fits: left >= 0 && right <= innerWidth && top >= 0 && bottom <= 52 } }))
      is(`${what}, ${colorScheme}: the front page has one row, with the logo and the switch at their places`, at[3] === 52 && JSON.stringify([logo, name.slice(0, 2), light, back, scheme]) === JSON.stringify([all.logo, all.name.slice(0, 2), all.light, all.back, all.scheme]), JSON.stringify([at, logo, light]) + first)
      is(`${what}, ${colorScheme}: Docs and GitHub beside them, and nothing over another`, seen.map(one => one.text).join() === 'PocketWasm,Docs,GitHub,' && seen.every((one, i) => one.fits && (!i || one.left >= seen[i - 1].right)), JSON.stringify(seen))
      for (const [part, to] of [['#events', 'events/'], ['#games', 'game/'], ['#write', 'play/']]) if (fs.existsSync(path.join(root, to, 'index.html'))) { await page.goto(home); await page.tap(`${part} a.btn[href^="${base}${to}"]`); await page.waitForURL(url => url.pathname === base + to); is(`${what}, ${colorScheme}: the button in ${part} leads to ${to}`, await here(page) === Object.keys(tabs).find(name => tabs[name] === to), page.url()) }
      await page.goto(home + '404.html')
    }
    is(`${what}, ${colorScheme}: all tabs are there, in order, and inside the screen`, await page.evaluate(() => [...document.querySelectorAll('.look-tabs a')].map(a => a.textContent).join()) === 'Events,Games,Code,Docs,GitHub' && await page.evaluate(() => [...document.querySelectorAll('.look-head a')].every(a => { const r = a.getBoundingClientRect(); return a.checkVisibility() && r.left >= 0 && r.right <= innerWidth && r.height >= 30 })), first)
    for (const one of from) {
      if (one || !cover) { await page.goto(home + one); is(`${what}, ${colorScheme}: ${one || 'the front page'} has the same head`, JSON.stringify(await head(page)) === first, JSON.stringify(await head(page)) + '\n' + first) }
      else await page.goto(home)
      const mark = Object.keys(tabs).find(name => one.startsWith(tabs[name])) ?? (one === 'panel/' ? 'Events' : ''); is(`${what}, ${colorScheme}: ${one || 'the front page'} says where one is`, await here(page) === mark, await here(page))
      // Each tab by a click, once for each page is enough.
      if (colorScheme === 'light' && what !== 'a tablet') for (const [name, to] of Object.entries(tabs)) if (fs.existsSync(path.join(root, to, 'index.html')) && (one || !cover || name === 'Docs')) { await page.goto(home + one, { waitUntil: 'commit' }); await page.click(`.look-tabs >> text="${name}"`); await page.waitForURL(home + to, { waitUntil: 'commit' }); await page.waitForSelector('.look-tabs a >> nth=4'); is(`${what}: from ${one || 'the front page'} to ${name}`, await here(page) === name, page.url()) }
    }
    await page.context().close()
  }
  // The ground, the head and the foot are one colour without a fade, and the bars of a phone take it: Safari the ground of the page, others theme-color.
  for (const colorScheme of ['light', 'dark']) { const page = await open('', { colorScheme }), { back, edge } = await head(page), wanted = { light: 'rgb(191, 227, 255)', dark: 'rgb(11, 23, 48)' }[colorScheme]; is(`${colorScheme}: the edges of the window are the sky`, [...back, edge].every(one => one === wanted), [back, edge]); await page.context().close() }
  const wheel = await open('docs/scripts/'); await wheel.mouse.wheel(0, 900); await wheel.waitForTimeout(300); is('the head stays at the upper edge', await wheel.evaluate(() => scrollY > 500 && document.querySelector('.look-head').getBoundingClientRect().y === 0), 'it went'); await wheel.context().close()
}

if (half !== '2') { // The button for light and dark: one click is light, the next dark, the next as the system has it. Each page after it has the same, from its first picture on, and so has a new visit.
  const dark = [11, 23, 48], sky = [191, 227, 255], pages = ['', 'events/', 'game/', 'play/', 'panel/', 'docs/', 'docs/scripts/', '404.html'].filter(one => fs.existsSync(path.join(root, one.replace(/\/$|^$/, '/index.html'))))
  const page = await open('', { colorScheme: 'light', reducedMotion: 'reduce' }), seen = page => page.evaluate(() => { const style = getComputedStyle(document.documentElement); return { ground: style.backgroundColor.match(/\d+/g).map(Number).join(), scheme: style.colorScheme, edge: document.querySelector('meta[name=theme-color]').content, says: document.querySelector('.look-light').getAttribute('aria-label') } }), good = ({ ground, scheme, edge, says }, to, name) => ground === to.join() && edge === `rgb(${to.join(', ')})` && says === 'Light or dark: ' + name && scheme === { 'light': 'light', 'dark': 'dark' }[name]
  const button = page.locator('.look-light'); is('it begins as the system has it', (await seen(page)).says === 'Light or dark: as your system has it', JSON.stringify(await seen(page))); await page.emulateMedia({ colorScheme: 'dark' }); await page.waitForTimeout(300); is('and follows it', (await seen(page)).ground === dark.join(), JSON.stringify(await seen(page)))
  await button.focus(); await page.keyboard.press('Enter'); is('light, while the system is dark', good(await seen(page), sky, 'light'), JSON.stringify(await seen(page))); await page.emulateMedia({ colorScheme: 'light' }); await button.click(); is('dark, while the system is light', good(await seen(page), dark, 'dark'), JSON.stringify(await seen(page)))
  await page.context().addInitScript(() => { window.grounds = new Set(); const look = () => { if (document.body) grounds.add(getComputedStyle(document.documentElement).backgroundColor); requestAnimationFrame(look) }; look() })
  for (const one of pages) { // What the system would give never shows: every picture of the page that the browser draws has the chosen ground.
    await page.goto(home + one); await page.waitForTimeout(200); is(`${one || 'the front page'} is dark as well, from its first picture on`, good(await seen(page), dark, 'dark') && await page.evaluate(() => [...grounds].join()) === `rgb(${dark.join(', ')})`, JSON.stringify(await seen(page)) + await page.evaluate(() => [...grounds].join())); const all = await weak(page); is(`${one || 'the front page'}: and its letters are strong enough`, !all.length, all.join(', '))
  }
  const code = page => page.evaluate(() => getComputedStyle(document.querySelector('.expressive-code pre, .expressive-code .frame')).getPropertyValue('--ec-frm-edBg') + getComputedStyle(document.querySelector('.expressive-code pre code span span')).color)
  await page.goto(home + 'docs/scripts/'); const night = await code(page); await page.locator('.look-light').click(); is('and the next click is the system again', (await seen(page)).says.endsWith('as your system has it') && (await seen(page)).ground === sky.join(), JSON.stringify(await seen(page))); is('the code of a guide follows', await code(page) !== night, night)
  if (hasEngine) { // Both editors.
    await page.goto(home + 'play/'); await page.waitForSelector('.cm-line'); const colours = of => page.evaluate(of => { const e = document.querySelector(of), up = e => getComputedStyle(e).backgroundColor === 'rgba(0, 0, 0, 0)' ? up(e.parentElement) : getComputedStyle(e).backgroundColor; return up(e) + getComputedStyle(e).color }, of)
    const day = await colours('.cm-content'); await page.click('.look-light'); await page.click('.look-light'); is('the editor follows', await colours('.cm-content') !== day, day); await page.click('.choice input'); await page.waitForSelector('.monaco-editor .view-line'); const late = await colours('.monaco-editor .view-line span span'); await page.click('.look-light'); await page.waitForTimeout(500); is('and that of VS Code', await colours('.monaco-editor .view-line span span') !== late, late); await page.click('.look-light')
  }
  const again = await page.context().newPage(); await again.goto(home); is('a new visit has what was chosen', (await seen(again)).says === (hasEngine ? 'Light or dark: light' : 'Light or dark: as your system has it'), JSON.stringify(await seen(again))); await page.context().close()
  const bare = await open('', { javaScriptEnabled: false, colorScheme: 'dark' }); is('without JavaScript there is no button, and the system says it', !await bare.isVisible('.look-light') && await bare.evaluate(() => getComputedStyle(document.documentElement).backgroundColor) === `rgb(${dark.join(', ')})`, 'a button'); await bare.context().close()
}

if (half === '1') await end()

{ // The front page on a computer. What a first visit loads, as a server sends it that zips; the game and what comes with it is not in it.
  const got = new Map(), count = page => page.on('response', async r => { const url = r.url(); if (url.startsWith(home) && r.ok()) got.set(url.slice(home.length) || 'index.html', r.request().resourceType()) })
  const size = names => names.reduce((n, f) => { const all = fs.readFileSync(path.join(root, f)); return n + (/\.(woff2|avif|mp4|webm)$/.test(f) ? all.length : gzipSync(all).length) }, 0) / 1000, isFilm = f => /arena-moves/.test(f), isGame = f => /^(events\/game|game|editor[.\w]*)\//.test(f)
  const still = await open('', { reducedMotion: 'reduce' }, count); await still.waitForLoadState('networkidle'); const first = [...got.keys()].filter(f => !isGame(f)), at = size(first)
  is('the game waits when somebody wants things to stand still', ![...got.keys()].some(isGame) && await still.isVisible(live('play')) === hasGame, [...got.keys()].filter(isGame)); is('and so does the moving picture', ![...got.keys()].some(isFilm), 'it moves')
  for (let y = 0; y < 9000; y += 500) { await still.mouse.wheel(0, 500); await still.waitForTimeout(40) } await still.waitForLoadState('networkidle')
  const whole = size([...got.keys()].filter(f => !isGame(f))), film = [now('pictures/arena-moves.mp4')]; console.log(`a first visit of the front page: ${Math.round(at)} KB in ${first.length} files, and ${Math.round(whole)} KB when somebody has seen all of it, without the game and the moving picture of ${Math.round(size(film))} KB`)
  is('it is below 400 KB', whole + size(film) < 400, whole); await still.context().close()
}

{ // Its words are there without a script, and so is the way to all of it.
  const bare = await open('', { javaScriptEnabled: false }), text = (await bare.innerText('body')).replace(/\s+/g, ' ')
  for (const one of [...words.top.title, words.top.lead, words.events.title, words.games.title, words.code.title, words.numbers.core, words.numbers.tests, words.ask.list[0][1], 'Ask on GitHub Issues', 'For AI agents', words.write.says[0]]) is(`without JavaScript: “${one.slice(0, 40)}”`, text.includes(one), 'not there')
  is('without JavaScript no button that does nothing', await bare.evaluate(() => [...document.querySelectorAll('button')].every(b => !b.checkVisibility())), await bare.locator('button:visible').allInnerTexts()); await bare.context().close()
}

{ // An address that somebody shared when the page with scripts was the first one.
  const script = 'console.log("from an old address")', page = await open(await toAddress('js', script)); await page.waitForURL('**/play/**')
  await page.waitForFunction(() => document.getElementById('shared')?.textContent); is('an old address with a script goes to play/, and has it', (await page.innerText('#shared')).startsWith('Somebody') && (await page.innerText('#script .cm-content')).trim() === script, await page.innerText('#script')); await page.context().close()
  const near = await open('#games'); is('a place in the page is no script', near.url() === home + '#games', near.url()); await near.context().close()
}

const plain = stripper(fs.readFileSync(new URL('../tools/typescript/typescript.wasm', import.meta.url))), page = await open(''), look = async () => page.locator(live('screen')).screenshot()
{ // By the keyboard.
  await page.keyboard.press('Tab'); is('the first key leads past the head', await page.evaluate(() => document.activeElement.className) === 'skip', await page.evaluate(() => document.activeElement.outerHTML.slice(0, 200))); is('and one sees where one is', await page.evaluate(() => getComputedStyle(document.activeElement).outlineStyle) === 'solid', 'no line')
  const seen = []; for (let i = 0; i < 60; i++) { await page.keyboard.press('Tab'); seen.push(await page.evaluate(() => document.activeElement.dataset?.live ?? document.activeElement.dataset?.try ?? '')) }
  for (const one of ['pull', 'rule', 'language', 'fold', ...hasEngine ? ['script', 'run'] : []]) is(`a key comes to ${one}`, seen.includes(one), seen.filter(Boolean).join()); await page.evaluate(() => scrollTo(0, 0))
}
const shown = (page, language = 'ts') => page.locator(`pre.${language} [data-live=part]`).allTextContents().then(all => all.join('')), button = page => page.getAttribute('img[data-live=button]', 'src').then(src => path.basename(src, '.avif')), set = (page, value) => page.fill(live('pull'), String(value))
{ // The form, without the game: the pictures follow it, by the rule of the script. The script on the page is the one that the sample plays in test/EventDemo.
  const still = await open('', { reducedMotion: 'reduce' }), first = await shown(still); is('the script has no mark left, and both functions', /^let price: number\n\nfunction onEvent\(\) \{\n.*\n  price = garden\.coins < 1000 \? 60 : 120\n/.test(first) && first.includes('\nfunction onWindow(window: number, part: string) {\n') && first.endsWith('}\n'), first)
  is('a player with 500 coins gets the low price', await button(still) === 'price-60' && await still.innerText(live('pays')) === 'the low price.', await button(still)); await set(still, 90); is('the slider changes the script, its size and the picture', (await shown(still)) === first.replace('? 60', '? 90') && await button(still) === 'price-90' && await still.innerText(live('price')) === '90', await shown(still))
  await set(still, 110); await still.check('.rules input[value="100"]'); is('with the other rule he pays all', (await shown(still)) === first.replace('1000 ? 60', '100 ? 110') && await button(still) === 'price-120' && await still.innerText(live('pays')) === 'the full price.', await button(still)); is('the size is that of the script', Number(await still.innerText('.ts ' + live('bytes'))) === Buffer.byteLength(await shown(still)), await still.innerText('.ts ' + live('bytes')))
  const fold = still.locator('.ts [data-fold=wide]'), line = still.locator('.ts .folded.wide'); is('lines are folded', !await line.isVisible(), 'they are there'); await fold.click(); is('and a button shows them', await line.isVisible() && await fold.getAttribute('aria-expanded') === 'true', 'no'); await still.context().close()
  for (let price = 30; price <= 120; price += 10) is(`there is a picture of ${price}`, fs.existsSync(path.join(root, now(`pictures/price-${price}.avif`))), 'no'); is('and one for who shares a link', fs.existsSync(path.join(root, 'pictures/share.png')), 'no')
}
{ // The languages of the first script: by a finger, by the keyboard and without JavaScript, light and dark. test/Rule plays the same texts.
  const all = words.top.languages, text = id => fs.readFileSync(new URL('src/rule/event.' + id, import.meta.url), 'utf8'), height = page => page.evaluate(() => [document.documentElement.scrollHeight, scrollY, document.querySelector('.stage').getBoundingClientRect().height].join())
  const seen = page => page.evaluate(() => [...document.querySelectorAll('.stage .each > *')].filter(e => e.checkVisibility({ visibilityProperty: true })).map(e => e.tagName + ' ' + e.classList.item(e.classList.length - 1)).join()), good = (page, id) => seen(page).then(s => s === `PRE ${id},P ${id}`)
  is('TypeScript is the first one, and then Lua, Python and C#', all.map(l => l.name).join() === 'TypeScript,Lua,Python,C#', all.map(l => l.name).join())
  for (const [what, options] of [['a phone', phone], ['a small phone', { ...phone, viewport: { width: 360, height: 740 } }], ['a computer', {}], ['without JavaScript', { javaScriptEnabled: false }]]) for (const colorScheme of ['light', 'dark']) {
    const page = await open('', { ...options, colorScheme, reducedMotion: 'reduce' }), at = `${what}, ${colorScheme}`, before = await height(page), box = await page.locator('.stage .langs').boundingBox(); await page.waitForTimeout(200); is(`${at}: one sees TypeScript, and no other`, await good(page, 'ts'), await seen(page))
    for (const { id, name } of [...all.slice(1), all[0]]) {
      const label = page.locator('.stage .langs label', { hasText: name }), r = await label.boundingBox(); is(`${at}: ${name} is large enough for a finger, and whole`, r.height >= 38 && r.width >= 24 && r.x >= box.x && r.x + r.width <= box.x + box.width + .5, JSON.stringify([r, box])); await label.scrollIntoViewIfNeeded(); const top = await height(page)
      if (options.hasTouch) await label.tap(); else await label.click(); is(`${at}: ${name} opens`, await good(page, id), await seen(page)); is(`${at}: and nothing below it moves`, await height(page) === top && top.split(',')[0] === before.split(',')[0], `${top} ${await height(page)}`); is(`${at}: ${name} is the text that is tested`, await shown(page, id) === text(id), await shown(page, id)); const bad = await weak(page); is(`${at}: ${name}, letters are strong enough`, !bad.length, bad.join(', '))
      if (hasGame && what !== 'without JavaScript') is(`${at}: the button that plays it stands only at the one that the game runs`, await page.isVisible(live('play')) === (id === 'ts'), name)
    }
    await page.context().close()
  }
  const keys = await open('', { reducedMotion: 'reduce' }); await keys.focus('[data-live=language]'); for (const { id, name } of [...all.slice(1), all[0]]) { await keys.keyboard.press('ArrowRight'); is(`a key goes on to ${name}`, await good(keys, id), await seen(keys)); is('and one sees where one is', await keys.evaluate(() => getComputedStyle(document.activeElement.nextElementSibling).outlineStyle) === 'solid', 'no line') }
  // The form writes its numbers into each of them, and each says how large it is.
  await set(keys, 90); await keys.check('.rules input[value="100"]'); for (const { id, name, size: [n, word] } of all) { is(`the form changes ${name} too`, await shown(keys, id) === text(id).replace(/\b1000\b/, '100').replace(/\b60\b/, '90'), await shown(keys, id)); const says = await keys.textContent(`.bytes.${id} b`); is(`${name} says how large it is`, says === (word === 'bytes' ? `${Buffer.byteLength(await shown(keys, id))} bytes` : `${n} ${word}`), says) }
  await keys.click('.ts [data-fold=wide]'); await keys.check('[data-live=language][value=py]'); is('lines that one unfolded are so in the next language too', await keys.isVisible('.py .folded.wide') && await keys.getAttribute('.py [data-fold=wide]', 'aria-expanded') === 'true', 'no'); await keys.context().close()
  { // On a phone, and for each place on the screen that the button can have.
    const hand = await open('', { viewport: { width: 390, height: 844 }, isMobile: true, hasTouch: true, reducedMotion: 'reduce' })
    for (const at of [60, 400, 780]) { const lies = () => hand.evaluate(() => Math.round(document.querySelector('.stage .langs').getBoundingClientRect().top)), fold = hand.locator('.ts [data-fold=narrow]'); await fold.evaluate((e, y) => scrollBy({ top: e.getBoundingClientRect().top - y, behavior: 'instant' }), at); const before = await lies(); await fold.tap(); await hand.waitForTimeout(200); const after = await lies(); is(`the lines open where one tapped, ${at} from the top`, before === after, `${before} -> ${after}`); await fold.tap() }
    await hand.context().close()
  }
}
if (hasGame) { // The game and the form, and nobody has touched it.
  await page.reload()
  await plays(page); await page.evaluate(() => scrollTo(0, 0)); await page.waitForTimeout(900); const before = await look(), took = () => page.waitForFunction(() => / ms$/.test(document.querySelector('[data-live=took]').textContent)); is('by itself the rule has changed once, and is as it was', await button(page) === 'price-60', await button(page))
  const sent = page.evaluate(() => new Promise(then => { const g = document.querySelector('iframe').contentWindow.game, real = g.timed; let last; g.timed = async c => { last = c; const a = await real(c); then({ ...last, ...a }); return a } }))
  await page.focus(live('pull')); for (let i = 0; i < 3; i++) await page.keyboard.press('ArrowRight'); const { do: what, code, ok, text } = await sent
  is('the game gets the TypeScript on the page, without its types and as long, and runs it', what === 'script' && ok && code === plain(await shown(page)) && Buffer.byteLength(code) === Number(await page.innerText('.ts ' + live('bytes'))) && code.includes('? 90 :'), `${text}\n${code}`); await took(); await page.waitForTimeout(900); const after = await look(); is('and shows another price', !before.equals(after), 'the same picture'); is('without a mistake', await page.innerText(live('state')) === '', await page.innerText(live('state')))
  const { x, y, width, height } = await page.locator('iframe').boundingBox(); await page.mouse.click(x + width * .5, y + height * .715); await page.waitForTimeout(1500); is('the player buys', !after.equals(await look()), 'the same picture')
  await page.mouse.move(x + width / 2, y + height / 2); await page.mouse.wheel(0, 300); await page.waitForTimeout(500); is('the wheel moves the page also above the game', await page.evaluate(() => scrollY) > 100, await page.evaluate(() => scrollY))
}
{ // The film. Whether it moves is asked of the film, and not of a name: an animated picture stood still and black on an iPhone while the test for its name was right.
  const film = page.locator('[data-film=moves]'), button = '[data-film=button]', at = () => film.evaluate(v => v.currentTime), runs = async () => { const from = await at(); await page.waitForTimeout(600); return await at() !== from }
  await film.scrollIntoViewIfNeeded(); await page.waitForTimeout(600); is('it moves while somebody sees it', await runs(), await at())
  await film.evaluate(v => { v.currentTime = v.duration - .2 }); await page.waitForTimeout(900); is('it begins again at its end', await runs() && await at() < 5, await at())
  await page.click(button); is('a button stops it', !await runs() && await page.innerText(button) === 'Play', await page.innerText(button)); await page.click(button); is('and lets it go on', await runs() && await page.innerText(button) === 'Pause', 'it stands')
  await page.evaluate(() => scrollTo(0, 0)); await page.waitForTimeout(400); is('out of sight it stands', !await runs(), 'it moves')
  await film.evaluate(v => { v.play = () => Promise.reject(new DOMException('', 'NotAllowedError')) }); await film.scrollIntoViewIfNeeded(); await page.waitForTimeout(400); is('a phone that lets no film begin by itself has a button that says Play', await page.innerText(button) === 'Play', await page.innerText(button))
  const head = fs.readFileSync(path.join(root, now('pictures/arena-moves.mp4'))).subarray(0, 9000).toString('latin1'); is('the film for an iPhone is H.264, with its table at the front', head.includes('avc1') && !head.slice(0, head.indexOf('avc1')).includes('mdat'), head.slice(0, 60))
}
if (hasEngine) { // The field for a script.
  let now_ = 'ts'; const asked = []; page.context().on('request', r => asked.push(r.url())); const loaded = name => asked.some(url => new RegExp(`/${name}[^/]*$`).test(url)), run = async text => { if (text !== undefined) await page.fill(`[data-try=script].${now_}`, text); await page.evaluate(() => { delete document.querySelector('[data-try=here]').dataset.ended }); await page.click('[data-try=run]'); await page.waitForSelector('[data-try=here][data-ended]', { timeout: 60000 }); return page.innerText('[data-try=here]') }
  is('the engine was not there before', await page.evaluate(() => performance.getEntriesByType('resource').every(r => !/_framework|quickjs/.test(r.name))), 'it was'); const first = await run(); is('the engine says what the page says before', first.startsWith(words.write.says.join('\n') + '\n') && /\d+ steps/.test(first), first)
  is('a mistake', (await run('let a: number = ;')).includes('script.ts:1'), await page.innerText('[data-try=here]')); is('an endless loop ends', (await run('while (true) {}')).includes('out of fuel'), await page.innerText('[data-try=here]')); is('and the next one runs', (await run('6 * 7')).startsWith('42'), await page.innerText('[data-try=here]'))
  is('a mistake that shows while it runs', (await run('const a: number = 1\noops()')).includes('script.js:2'), await page.innerText('[data-try=here]')); is('what Lua needs is not there before somebody runs Lua', !loaded('lua') && loaded('typescript'), asked.join(' '))
  await page.check('[data-try=language][value=lua]'); is('the other language shows its own text', await page.isVisible('textarea.lua') && !await page.isVisible('textarea.ts') && await page.inputValue('textarea.lua') === words.write.languages[1][2], await page.inputValue('textarea.lua')); is('and what stands beside it pales, for it is of the one before', await page.evaluate(() => getComputedStyle(document.querySelector('[data-try=here]')).opacity) < 1, 'it does not')
  now_ = 'lua'; const lua = await run(); is('Lua says the same', lua.startsWith(words.write.says.join('\n') + '\n') && loaded('lua') && await page.evaluate(() => getComputedStyle(document.querySelector('[data-try=here]')).opacity) === '1', lua); is('a mistake in Lua', (await run('local a = = 1')).includes('script.lua:1'), await page.innerText('[data-try=here]'))
  { const to = new URL(await page.getAttribute('[data-try=larger]', 'href'), home), other = await open(to.href.slice(home.length)); await other.waitForFunction(() => document.getElementById('shared')?.textContent); is('the large editor gets Lua as Lua', (await other.innerText('#script .cm-content')).trim() === 'local a = = 1' && await other.inputValue('#language') === 'lua', await other.innerText('#script')); await other.context().close() }
  await page.check('[data-try=language][value=ts]'); now_ = 'ts'; is('and the TypeScript is as it was', await page.inputValue('textarea.ts') === 'const a: number = 1\noops()', await page.inputValue('textarea.ts')); await run('6 * 7'); await page.waitForTimeout(300)
  const larger = await page.getAttribute('[data-try=larger]', 'href'); await page.goto(new URL(larger, home).href); await page.waitForFunction(() => document.getElementById('shared')?.textContent); is('the large editor gets the script', (await page.innerText('#script .cm-content')).trim() === '6 * 7' && await page.inputValue('#language') === 'ts', await page.innerText('#script'))
  if (worker) { // A stand-in for the Worker, which ../tools/server/test plays for real.
    const two = await open('', { reducedMotion: 'reduce' }, page => page.route(worker + '/**', r => { const q = JSON.parse(r.request().postData()); return r.fulfill({ json: { prints: ['Ada has level 7'], text: '50', steps: 1, kilobytes: 1, clock: q.clock, seed: q.seed, limit: q.steps, megabytes: q.megabytes }, headers: { 'access-control-allow-origin': '*' } }) }))
    await two.click('[data-try=too]'); await two.waitForSelector('[data-try=there][data-ended]', { timeout: 60000 }); is('the same script on a server, beside the one here', (await two.innerText('[data-try=there]')).startsWith('Ada has level 7\n50') && (await two.innerText('[data-try=here]')).startsWith('Ada has level 7\n50') && /^(Equal|Not equal)/.test(await two.innerText('[data-try=state]')), await two.innerText('#write')); await two.context().close()
  } else is('no button for a server that is not there', await page.goto(home).then(() => page.locator('[data-try=too]').count()) === 0, 'a button')
}
await page.context().close()

if (hasEngine) { // The letters of the editor come late, and the ones before them are narrow: the lines of Monaco end inside of the field all the same.
  const late = await open('play/', {}, async page => { await page.addInitScript(() => { localStorage.setItem('pocketwasm.editor', 'monaco'); new MutationObserver((_, all) => { if (document.head) { all.disconnect(); document.head.append(Object.assign(document.createElement('style'), { textContent: ":root { --look-code: 'JetBrains Mono', 'Liberation Serif', serif !important; }" })) } }).observe(document, { childList: true, subtree: true }) }); await page.route('**/jetbrains-mono.woff2', async r => { await new Promise(then => setTimeout(then, 4000)); await r.continue() }) })
  await late.waitForSelector('.monaco-editor .view-line', { timeout: 60000 }); await late.evaluate(() => document.fonts.load('14px "JetBrains Mono"')); await late.click('.view-line >> nth=2'); await late.keyboard.press('End'); await late.keyboard.type(' // ' + 'word '.repeat(60)); await late.waitForTimeout(600)
  const [wide, field] = await late.evaluate(() => [Math.max(...[...document.querySelectorAll('.view-line')].map(l => l.firstElementChild.getBoundingClientRect().right)), document.querySelector('.monaco-editor').getBoundingClientRect().right]); is('the editor of VS Code measures the letters that it has in the end', wide < field, [wide, field]); await late.context().close()
}

{ // On a phone.
  const small = await open('', phone); await small.waitForLoadState('networkidle'); is('a phone: nothing beside the screen', await wide(small) <= 0, await wide(small)); const high = await small.evaluate(() => document.documentElement.scrollHeight / innerHeight); console.log(`the front page is ${high.toFixed(1)} screens of a phone`)
  if (hasGame) { is('a phone: the game waits for the button', await small.locator('iframe').count() === 0 && await small.isVisible(live('play')), 'it loads'); await small.tap(live('play')); await plays(small); await set(small, 40); await small.waitForFunction(() => / ms$/.test(document.querySelector('[data-live=took]').textContent)); is('a phone: and then it plays', await small.isVisible('iframe'), 'no') }
  is('a phone: Safari does not zoom in', await small.evaluate(() => [...document.querySelectorAll('input:not([type=range], [type=radio]), textarea')].every(e => parseFloat(getComputedStyle(e).fontSize) >= 16)), 'small letters'); await small.context().close()
}

if (hasGame) { // The whole screen, in both ways: as the browser gives it, and the whole window where it has that for videos alone, as Safari on an iPhone.
  const ways = { 'the browser': undefined, 'an iPhone': page => page.addInitScript(() => { delete Element.prototype.requestFullscreen; Object.defineProperty(document, 'fullscreenEnabled', { get: () => false }) }) }
  for (const [way, before] of Object.entries(ways)) for (const [name, address, box] of [['the events', 'events/', '.screen'], ['the games', 'game/?game=arena.js', '#screen'], ['the front page', '', live('screen')]]) {
    const page = await open(address, { ...phone, viewport: { width: 390, height: 780 } }, before), its = `the whole screen by ${way}, ${name}`; if (!address) { await page.tap(live('play')); await plays(page) } else await page.waitForFunction(() => !document.querySelector('.loads') && (document.querySelector('.ev') || /front/.test(document.getElementById('message').textContent)), null, { timeout: 120000 })
    const button = page.locator('.look-fill'); await button.scrollIntoViewIfNeeded(); const small = await page.locator(box).boundingBox(); await button.tap(); await page.waitForSelector(box + '.look-full'); await page.waitForTimeout(400)
    /** [the box fills the screen, the game stands below or beside the bar and fills the rest, its picture has the same shape, nothing behind it moves] */
    const state = () => page.evaluate(async box => {
      const e = document.querySelector(box), game = e.querySelector('canvas, iframe'), r = e.getBoundingClientRect(), g = game.getBoundingClientRect(), b = e.querySelector('.look-bar').getBoundingClientRect()
      const canvas = game.tagName === 'IFRAME' ? game.contentDocument.querySelector('canvas') : game, near = (a, b, by = 1.5) => Math.abs(a - b) <= by
      return { fills: near(r.x, 0) && near(r.y, 0) && near(r.width, innerWidth) && near(r.height, innerHeight), rest: (near(g.width, innerWidth) && near(g.height + b.height, innerHeight)) || (near(g.height, innerHeight) && near(g.width + b.width, innerWidth)), shape: near(canvas.width / canvas.height, canvas.clientWidth / canvas.clientHeight, .03), stands: getComputedStyle(document.documentElement).overflowY === 'hidden', native: !!document.fullscreenElement, close: e.querySelector('.look-bar button').checkVisibility(), sizes: [r.width, r.height, g.width, g.height, b.width, b.height, canvas.width, canvas.height].map(Math.round).join() }
    }, box), good = s => s.fills && s.rest && s.shape && s.stands && s.close && s.native === !before
    // A browser lets nobody change a window that fills the screen, so the phone in it turns.
    const phone_ = kind === 'chromium' && await page.context().newCDPSession(page), turn = async (width, height) => { if (phone_) await phone_.send('Emulation.setDeviceMetricsOverride', { width, height, deviceScaleFactor: 1, mobile: true }); else await page.setViewportSize({ width, height }); await page.waitForTimeout(1500) }
    const upright = await state(); is(its, good(upright), JSON.stringify(upright))
    await turn(780, 390); const turned = await state(); is(`${its}: and with the phone on its side`, good(turned), JSON.stringify(turned)); await turn(390, 780); const back = await state(); is(`${its}: and upright again`, good(back), JSON.stringify(back))
    // A slow phone: the place of the game has not got its height back when the browser says that the screen is left, and the page above it is another one for a moment.
    const slow = await page.addStyleTag({ content: `${box}:not(.look-full) { height: 9px !important; min-height: 0; aspect-ratio: auto !important; } .lead { display: none; }` })
    if (way === 'an iPhone' && name === 'the games') await page.keyboard.press('Escape'); else await page.locator('.look-bar button').tap(); await page.waitForSelector(box + ':not(.look-full)'); await page.waitForTimeout(300); await slow.evaluate(e => e.remove()); await page.waitForTimeout(300); const after = await page.locator(box).boundingBox()
    is(`${its}: Close brings the page back as it was`, Math.abs(after.width - small.width) < 2 && Math.abs(after.height - small.height) < 2 && Math.abs(after.y - small.y) < 2 && !await page.evaluate(() => !!document.fullscreenElement || document.documentElement.classList.contains('look-still')) && await button.isVisible(), JSON.stringify([small, after, await page.evaluate(() => [!!document.fullscreenElement, document.documentElement.className])])); await page.context().close()
  }
}
if (hasGame) { // The picture of a game on the front page leads to this game.
  const page = await open('', { ...phone, reducedMotion: 'reduce' }), tiles = page.locator('.tiles a'), list = words.games.list; is('each game has its picture on the front page', await tiles.count() === list.length, await tiles.count())
  for (const [i, [, name, , file]] of list.entries()) {
    const tile = tiles.nth(i); await tile.scrollIntoViewIfNeeded(); await page.waitForTimeout(200); const at = await page.evaluate(() => scrollY), box = await tile.boundingBox(), picture = await tile.locator('img').boundingBox()
    is(`${name}: the whole tile is the link`, await tile.getAttribute('aria-label') === name && (await tile.innerText()).trim() === name && box.height >= picture.height + 15 && box.width === picture.width, JSON.stringify([box, picture]))
    await page.touchscreen.tap(...i % 2 ? [picture.x + picture.width / 2, picture.y + picture.height / 2] : [box.x + 20, box.y + box.height - 8]); await page.waitForURL(home + 'game/?game=' + file); await page.waitForFunction(() => /\d/.test(document.getElementById('time').textContent), null, { timeout: 120000 })
    const tab = page.locator('#tabs [aria-selected=true]'), { x, y, width } = await tab.boundingBox(); is(`${name}: this game has begun, and one sees its tab`, await tab.innerText() === file && await page.locator('#message.error').count() === 0 && x >= 0 && x + width <= 390 && y > 0 && y < 844, JSON.stringify([await tab.innerText(), x, y, await page.innerText('#message')]))
    await page.goBack(); await page.waitForSelector('.tiles a'); await page.waitForTimeout(500); const now = await page.evaluate(() => scrollY); is(`${name}: and back is the same place`, Math.abs(now - at) < 3 && at > 1000, `${at} ${now}`)
  }
  await tiles.first().focus(); await page.keyboard.press('Tab'); is('the keyboard sees where it is', await page.evaluate(() => { const e = document.activeElement, { outlineStyle, outlineWidth } = getComputedStyle(e); return e.matches('.tiles a') && outlineStyle === 'solid' && parseFloat(outlineWidth) >= 2 }), 'no mark'); await page.context().close()
}
if (hasGame) { // The home screen of a phone: one quiet line says how, and each game begins with itself.
  const small = await open('game/?game=board.lua', phone), chosen = () => small.innerText('#tabs [aria-selected=true]'); await small.waitForSelector('#tabs [aria-selected=true]', { timeout: 120000 }); is('the address says which game begins', await chosen() === 'board.lua', await chosen()); is('a phone: one line says how the game comes to the home screen', await small.locator('.look-home').count() === 1 && (await small.innerText('.look-home')).endsWith('Add to Home screen.'), await small.locator('.look-home').allInnerTexts())
  for (const name of await small.locator('#tabs [role=tab]').allInnerTexts()) {
    await small.locator(`#tabs >> text="${name}"`).evaluate(b => b.click()); const href = await small.evaluate(() => document.querySelector('link[rel=manifest]').href), all = await (await fetch(href)).json(), start = new URL(all.start_url, href), icons = await Promise.all(all.icons.map(async i => (await fetch(new URL(i.src, href))).status))
    is(`${name} on the home screen begins with itself`, start.href === `${home}game/index.html?game=${name}` && start.href.startsWith(new URL(all.scope, href).href) && all.display === 'standalone' && icons.every(s => s === 200) && all.icons.some(i => i.sizes === '512x512'), JSON.stringify(all))
  }
  await small.context().close(); const large = await open('game/?game=arena.js'); await large.waitForSelector('#tabs [aria-selected=true]', { timeout: 120000 }); { // Unity opens a window for each error that the page hears of. That of a script of somebody else, as Safari has one for Share, is none of the game.
    const asked = []; large.on('dialog', d => { asked.push(d.message()); d.accept() }); await large.waitForFunction(() => /\d/.test(document.getElementById('time').textContent), null, { timeout: 120000 })
    const hears = async about => { await large.evaluate(about => { window.dispatchEvent(new ErrorEvent('error', about)) }, about); await large.waitForTimeout(300); return asked.length }
    is('an error of Safari for Share opens no window', await hears({ message: 'Script error.' }) === 0, asked); is('and one of the game does', await hears({ message: 'a mistake', filename: home + 'game/Build/game.js', lineno: 1 }) === 1, asked); errors.length = errors.filter(one => !one.includes('a mistake')).length
    is('what Safari shares is the game that is open', await large.evaluate(() => document.querySelector('link[rel=canonical]').href) === large.url(), large.url())
  } is('a computer: no such line', await large.locator('.look-home').count() === 0, 'a line'); await large.goto(home + 'events/'); const at = await large.evaluate(() => document.querySelector('link[rel=manifest]').href), garden = await (await fetch(at)).json(); is('the garden too', new URL(garden.start_url, at).href === home + 'events/index.html' && garden.display === 'standalone', JSON.stringify(garden)); await large.context().close()
  const app = await open('game/?game=board.lua', phone, page => page.addInitScript(() => { navigator.standalone = true })); await app.waitForSelector('#screen.look-full'); is('from the home screen the game has all of it at once, and no line', await app.locator('.look-home').count() === 0, 'a line'); await app.context().close()
}

{ // The guides: search, the menu, light and dark.
  const docs = await open('docs/scripts/'); is('the menu says where one is', await docs.innerText('.side [aria-current=page]') === 'Scripts as text', await docs.innerText('.side [aria-current=page]'))
  await docs.keyboard.press('Control+k'); await docs.fill('dialog input', 'endless loop'); await docs.waitForSelector('dialog .pagefind-ui__result-link'); const to = await docs.locator('dialog .pagefind-ui__result-link').first().getAttribute('href'); is('the search finds something', to.startsWith(base + 'docs/'), to); await docs.keyboard.press('Escape')
  await docs.click('.side a >> text="Your first script"'); await docs.waitForURL('**/docs/first-script/'); is('a name in the menu leads there', (await docs.innerText('h1')) === 'Your first script in Unity', await docs.innerText('h1')); await docs.click('.look-name'); await docs.waitForURL(home); is('and the name of the site leads home', (await docs.innerText('h1')).startsWith(words.top.title[0]), await docs.innerText('h1')); await docs.context().close()
  const small = await open('docs/scripts/', phone); await small.tap('.ways > button'); await small.waitForSelector('.side >> text="If you plan events"'); is('a phone: the menu opens', await small.isVisible('.side >> text="If you plan events"'), 'no'); await small.tap('.shut button'); is('and closes', !await small.isVisible('.side'), 'it is there'); await small.tap('.ways summary'); is('what is on the page', await small.isVisible('.ways .dropdown a >> nth=1'), 'no'); await small.context().close()
  const text = await (await fetch(home + 'docs/scripts.md')).text(); is('a guide as plain Markdown', text.startsWith('# Scripts as text') && text.includes('```csharp'), text.slice(0, 200))
}

if (pictures) { // Of the front page, a guide and the three pages beside it.
  fs.mkdirSync(pictures, { recursive: true })
  for (const [name, options] of [['1280', {}], ['768', { viewport: { width: 768, height: 1024 } }], ['390', phone]]) for (const [what, address, schemes] of [['front', '', ['light', 'dark']], ['lost', '404.html', ['light', 'dark']], ['guide', 'docs/scripts/', ['light', 'dark']], ['play', 'play/index.html', ['light', 'dark']], ['events', 'events/index.html', ['light', 'dark']], ['game', 'game/index.html', ['light', 'dark']]]) for (const colorScheme of schemes) {
    if (!fs.existsSync(path.join(root, address.replace(/\/$|^$/, '/index.html')))) continue
    const p = await open(address, { ...options, colorScheme, deviceScaleFactor: name === '390' ? 2 : 1 }); if (what === 'front' && hasGame && name !== '390') await plays(p)
    if (what === 'front') { for (let y = 0; y < 12000; y += 700) { await p.evaluate(y => scrollTo(0, y), y); await p.waitForTimeout(60) } await p.evaluate(() => scrollTo(0, 0)) }
    await p.waitForTimeout(2500); await p.screenshot({ path: path.join(pictures, `${what}-${name}${schemes.length > 1 ? '-' + colorScheme : ''}.png`), fullPage: what === 'front' }); await p.context().close()
  }
}
await end()
