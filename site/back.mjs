#!/usr/bin/env node
// back.mjs FOLDER: somebody who was here a few minutes ago comes back after a new version went online. The browser still has the files of then, for GitHub says max-age=600 with each one. Exit 1 when a page gets one of them, or one that is missing, or looks another way than for a new visitor.
// And the other way round: the browser kept the page, and its files stand there still from the build before. In a page that is older than those, what comes late is gone, and the page has to say so.
// The version of before is made of FOLDER: the same pages with other styles, scripts and data. test.mjs tries all else.
import { createHash } from 'node:crypto'
import fs from 'node:fs'
import http from 'node:http'
import { createRequire } from 'node:module'
import os from 'node:os'
import path from 'node:path'
import { give, keep, named, stays } from './names.mjs'
import { base } from './where.mjs'

const { chromium } = createRequire(import.meta.url)('playwright'), root = path.resolve(process.argv[2]), work = fs.mkdtempSync(path.join(fs.realpathSync(os.tmpdir()), 'back-')), before = path.join(work, 'before'), both = path.join(work, 'both'), files = folder => fs.readdirSync(folder, { recursive: true }).filter(f => fs.statSync(path.join(folder, f)).isFile())
process.on('exit', () => fs.rmSync(work, { recursive: true, force: true })); for (const end of ['SIGINT', 'SIGTERM']) process.on(end, () => process.exit(1))
let right = 0, wrong = 0
const is = (what, good, got) => { if (good) right++; else { wrong++; console.log(`WRONG ${what}: ${String(got).slice(0, 900)}`) } }

// The version of before, out of what belongs to this build alone: beside it stand the files of others. Its names go back to what they were, each file that can be another one without breaking is, and then they get names again. .NET and Unity look at theirs, so those stay as they are.
{
  const { names, files: own } = named(root), old = text => Object.entries(names).reduce((t, [was, now]) => t.replaceAll(now, was).replaceAll(path.posix.basename(now), path.posix.basename(was)), text), isText = f => /\.(html|css|js|webmanifest)$/.test(f)
  for (const f of Object.keys(names).length ? [...Object.keys(own), ...files(root).filter(stays)] : files(root)) { if (f === 'builds.json') continue; const to = path.join(before, old(f)), all = fs.readFileSync(path.join(root, f)); fs.mkdirSync(path.dirname(to), { recursive: true }); fs.writeFileSync(to, isText(f) && Object.keys(names).length ? old(all.toString()) : all) }
  for (const f of files(before)) {
    if (/_framework\/(?!dotnet\.js$)|^game\/Build\/|^pagefind\//.test(f)) continue
    const more = { '.css': '\nh1 { font-size: 9px !important; }', '.js': '\n;(globalThis.old ??= []).push(1);', '.ts': '\n// old', '.lua': '\n-- old', '.wasm': Buffer.from([0, 4, 3, 111, 108, 100]), '.avif': 'old', '.png': 'old' }[path.extname(f)]
    if (more) fs.appendFileSync(path.join(before, f), more); else if (path.basename(f) === 'kit.json') fs.writeFileSync(path.join(before, f), JSON.stringify({ ...JSON.parse(fs.readFileSync(path.join(before, f), 'utf8')), old: true }))
  }
  if (Object.keys(names).length) give(before, { base })
}

// As GitHub sends it.
const types = { '.html': 'text/html', '.js': 'text/javascript', '.css': 'text/css', '.wasm': 'application/wasm', '.json': 'application/json', '.svg': 'image/svg+xml', '.avif': 'image/avif', '.mp4': 'video/mp4', '.webm': 'video/webm', '.png': 'image/png', '.woff2': 'font/woff2', '.webmanifest': 'application/manifest+json' }
let online = before, oldPages = 0, none = null
const fileOf = (folder, address) => { const f = path.join(folder, decodeURIComponent(new URL(address, 'http://x').pathname).slice(base.length)); return fs.existsSync(f) && fs.statSync(f).isDirectory() ? path.join(f, 'index.html') : f }, sum = all => createHash('sha256').update(all).digest('hex').slice(0, 16)
const server = http.createServer((q, r) => {
  if (none?.test(q.url)) return r.writeHead(404).end()
  const file = fileOf(oldPages > 0 && /\/(\?|$)/.test(q.url) && oldPages-- ? before : online, q.url); if (!q.url.startsWith(base) || !fs.existsSync(file)) return r.writeHead(404).end()
  const all = fs.readFileSync(file), heads = { 'cache-control': 'max-age=600', etag: `"${sum(all)}"`, 'content-type': types[path.extname(file)] ?? 'application/octet-stream' }
  if (q.headers['if-none-match'] === heads.etag) r.writeHead(304, heads).end(); else r.writeHead(200, { ...heads, 'content-length': all.length }).end(all)
})
await new Promise(yes => server.listen(0, '127.0.0.1', yes))
const home = `http://127.0.0.1:${server.address().port}${base}`, browser = await chromium.launch({ args: ['--use-gl=angle', '--use-angle=swiftshader', '--enable-unsafe-swiftshader'] })

/** Each page, and what somebody does there, so that it loads what it has for later too. */
const has = f => fs.existsSync(path.join(root, f)), monaco = async page => { await page.locator('.choice input').check(); await page.waitForSelector('.monaco-editor .view-line', { timeout: 60000 }) }
const PAGES = Object.fromEntries(Object.entries({
  '': has('play/index.html') ? async page => { await page.click('[data-try="run"]'); await page.waitForSelector('[data-try="here"][data-ended=yes]', { timeout: 60000 }) } : async () => { },
  'play/': async page => { await page.click('#run'); await page.waitForSelector('#said[data-ended=yes]', { timeout: 60000 }); await page.locator('#script .cm-content, #script .monaco-editor .view-lines').first().click(); await page.keyboard.type('a'); await page.waitForFunction(() => performance.getEntriesByType('resource').some(r => /knows[.\w]*\.js/.test(r.name)), null, { timeout: 60000 }); await monaco(page) },
  'events/': async page => { await page.click('#made > summary'); await page.waitForSelector('#script .cm-line'); await page.waitForFunction(() => /on the screen/.test(document.getElementById('took').textContent), null, { timeout: 120000 }) },
  'game/': async page => { await page.waitForSelector('#tabs [role=tab]', { timeout: 120000 }); await monaco(page) },
  'panel/': page => page.waitForSelector('html[data-ready=yes]', { timeout: 120000 }),
  'docs/scripts/': async page => { await page.keyboard.press('Control+k'); await page.fill('dialog input', 'endless loop'); await page.waitForSelector('dialog .pagefind-ui__result-link'); await page.keyboard.press('Escape') },
}).filter(([one]) => has(one + 'index.html')))
/** Where things stand, and in which colour and letters. */
const look = page => page.evaluate(() => { scrollTo(0, 0); return JSON.stringify(['body', '.look-name', '.look-tabs', '.look-light', 'h1', 'main', 'footer'].map(one => { const e = document.querySelector(one); if (!e) return one; const b = e.getBoundingClientRect(), s = getComputedStyle(e); return [one, s.display, s.color, s.fontFamily.slice(0, 20), one === 'h1' ? s.fontSize : '', Math.round(b.x), one === 'footer' || one === 'main' ? '' : Math.round(b.y), Math.round(b.width)] })) })
/** What came with an answer. Chromium sometimes never gives the one of a page that went away, so there is an end to the wait, and the last line says how many were not read. */
let unread = 0
const read = r => { let late; return Promise.race([r.body().catch(() => null), new Promise(then => { late = setTimeout(() => { unread++; then(null) }, 10000) })]).finally(() => clearTimeout(late)) }
/** Tells what a page got and said, until the next call. */
function listen(page) {
  let got = [], said = []
  page.on('response', r => got.push(r)); page.on('pageerror', e => said.push(String(e))); page.on('console', m => { if (m.type() === 'error') said.push(`${m.text()} ${m.location().url}`) })
  return async folder => { const all = got, errors = said, old = []; got = []; said = []; for (const r of all) if (r.url().startsWith(home) && r.status() !== 304) { const body = await read(r), file = fileOf(folder, r.url()); if (body?.length && (!fs.existsSync(file) || sum(body) !== sum(fs.readFileSync(file)))) old.push(r.url().slice(home.length)) } return { old: [...new Set(old)], errors, count: all.length } }
}

for (const [one, use] of Object.entries(PAGES)) {
  const name = one || 'the front page', visit = async () => { const page = await (await browser.newContext({ viewport: { width: 390, height: 844 }, isMobile: true, hasTouch: true, reducedMotion: 'reduce' })).newPage(); page.setDefaultTimeout(30000); return { page, tells: listen(page) } }, tried = async ({ page, tells }, what, folder) => { try { await use(page) } catch (e) { const { errors } = await tells(folder); is(what, false, [e.message.split('\n')[0], ...errors].join('\n')) } }
  online = root; const fresh = await visit(); await fresh.page.goto(home + one); await tried(fresh, `${name}, a new visitor`, root); const should = await look(fresh.page); { const { old, errors } = await fresh.tells(root); is(`${name}, a new visitor`, !old.length && !errors.length, [...old, ...errors].join('\n')) } await fresh.page.context().close()
  // Here before, and here again. A reload asks for the page alone, and so does a browser that has lost only the page.
  online = before; const again = await visit(); await again.page.goto(home + one); await tried(again, `${name}, before`, before); await again.tells(before)
  online = root; await again.page.reload(); await tried(again, `${name}, somebody who was here before`, root); const { old, errors } = await again.tells(root)
  is(`${name}, somebody who was here before gets no old file`, !old.length && !await again.page.evaluate(() => globalThis.old), old.join(', ')); is(`${name}, and no error`, !errors.length, errors.join('\n')); const now = await look(again.page); is(`${name}, and it looks as it should`, now === should, `${now}\n${should}`)
  await again.page.context().close()
}
if (has('play/index.html')) { // An address that somebody shared has the script in it, and belongs to no version.
  online = before; const page = await (await browser.newContext()).newPage(), script = 'console.log("from a friend")', read = async () => { await page.waitForSelector('#script .cm-content'); return page.innerText('#script .cm-content') }; page.setDefaultTimeout(30000)
  await page.goto(home + 'play/'); await read(); await page.fill('#script .cm-content', script); await page.click('#share'); await page.waitForFunction(() => location.hash.length > 5); const shared = home + 'play/?from=mail' + new URL(page.url()).hash
  await page.goto('about:blank'); await page.goto(shared); const then = await read(); online = root; await page.reload(); is('a shared address stays whole, and has its script in the old page and in the new one', page.url() === shared && then.includes('from a friend') && (await read()).includes('from a friend'), page.url()); await page.context().close()
}
{ // A page that is open since before the builds that stay: nothing of it is there any more, and somebody uses it now.
  online = root; const AGAIN = /Load the page again|load the page again/, late = async (address, ready, use, where, options = {}) => {
    const page = await (await browser.newContext({ viewport: { width: 1280, height: 900 }, reducedMotion: 'reduce', ...options })).newPage(); page.setDefaultTimeout(60000); await page.goto(home + address); await ready(page); await page.waitForLoadState('networkidle'); none = /\.(js|css|wasm|json|ts|lua)$/
    await use(page); const said = await page.waitForFunction(([where, again]) => { const e = document.querySelector(where); return e?.checkVisibility() && new RegExp(again).test(e.textContent) && e.textContent }, [where, AGAIN.source], { timeout: 20000 }).then(r => r.jsonValue(), async () => ''); is(`${address || 'the front page'}, ${where}: a file that is gone says to load the page again`, said, await page.locator(where).innerText().catch(() => 'nothing')); none = null; await page.context().close()
  }, there = page => page.waitForSelector('#script .cm-content')
  if (has('play/index.html')) {
    await late('', page => page.waitForSelector('[data-try="run"]:not([hidden])'), page => page.click('[data-try="run"]'), '[data-try="state"]')
    const ready = async page => { await there(page); await page.waitForSelector('html[data-ready=yes]') }
    await late('play/', ready, async page => { await page.selectOption('#language', 'lua'); await page.click('#run') }, '#said'); await late('play/', ready, page => page.locator('.choice input').click(), '.choice'); await late('play/', ready, async page => { await page.click('#script .cm-content'); await page.keyboard.type('a') }, '.choice')
  }
  if (has('events/index.html')) await late('events/', page => page.waitForFunction(() => /on the screen/.test(document.getElementById('took').textContent), null, { timeout: 120000 }), page => page.click('#made > summary'), '#wrong')
  if (has('panel/index.html')) await late('panel/', PAGES['panel/'], page => page.selectOption('#template', { index: 1 }), '#state')
}
{ // The files of the build before stay beside the new ones, and a page of then runs on with them.
  online = before; fs.cpSync(root, both, { recursive: true }); console.log(await keep(both, home)); online = both
  for (const [one, use] of Object.entries(PAGES).filter(([one]) => /^(play\/|docs\/scripts\/|)$/.test(one))) {
    oldPages = 1; const page = await (await browser.newContext({ viewport: { width: 1280, height: 900 }, reducedMotion: 'reduce' })).newPage(), tells = listen(page); page.setDefaultTimeout(30000); let why = ''; await page.goto(home + one); try { await use(page) } catch (e) { why = e.message.split('\n')[0] }
    const { old, errors } = await tells(before); is(`${one || 'the front page'}, a page of then with the files of then`, !why && !old.length && !errors.length && await page.evaluate(() => performance.getEntriesByType('navigation')[0].type) === 'navigate', [why, ...old, ...errors].join('\n')); await page.context().close()
  }
  // And three builds on: the list does not grow for ever, and a file that is not what it was is not taken.
  const builds = JSON.parse(fs.readFileSync(path.join(both, 'builds.json'), 'utf8')); is('both builds are in the list', builds.length === 2, builds.length)
  const list = path.join(before, 'builds.json'), [own] = JSON.parse(fs.readFileSync(list, 'utf8')), target = path.join(work, 'third'), other = { ...own, files: { ...own.files, 'look.0000000000/look.css': '0000000000' } }; fs.writeFileSync(list, JSON.stringify([own, own, own, own, own])); online = before
  fs.mkdirSync(target); fs.writeFileSync(path.join(target, 'builds.json'), JSON.stringify([own])); for (const f of Object.keys(own.files)) { fs.mkdirSync(path.dirname(path.join(target, f)), { recursive: true }); fs.writeFileSync(path.join(target, f), '') }
  await keep(target, home); is('three builds of before stay, and no more', JSON.parse(fs.readFileSync(path.join(target, 'builds.json'), 'utf8')).length === 4, 'another number')
  fs.writeFileSync(list, JSON.stringify([other, { files: { '../out.js': '0' } }, { files: { 'index.html': '0' } }])); const says = await keep(target, home); is('a file that is not what it was is not taken, nor one outside or a page', says.startsWith('0 builds') && says.split('\n').length === 4, says)
}
await browser.close(); server.close()
console.log(`back: ${right} right, ${wrong} wrong${unread ? `, and ${unread} answers that nobody could read` : ''}`); process.exit(wrong ? 1 : 0)
