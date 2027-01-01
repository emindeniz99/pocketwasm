#!/usr/bin/env node
// again.mjs FOLDER: somebody who was here a few minutes ago comes back after a new version went online. The browser still has the files of then, for GitHub says max-age=600 with each one. Exit 1 when a page gets one of them, or one that is missing, or looks another way than for a new visitor.
// And the other way round: the browser kept the page, and its files are gone, or stand there still from the build before.
// The version of before is made of FOLDER: the same pages with other styles, scripts and data. test.mjs tries all else.
import { createHash } from 'node:crypto'
import fs from 'node:fs'
import http from 'node:http'
import { createRequire } from 'node:module'
import os from 'node:os'
import path from 'node:path'
import { give, keep, named } from './names.mjs'
import { base } from './where.mjs'

const { chromium } = createRequire(import.meta.url)('playwright'), root = path.resolve(process.argv[2]), work = fs.mkdtempSync(path.join(fs.realpathSync(os.tmpdir()), 'again-')), before = path.join(work, 'before'), both = path.join(work, 'both'), files = folder => fs.readdirSync(folder, { recursive: true }).filter(f => fs.statSync(path.join(folder, f)).isFile())
process.on('exit', () => fs.rmSync(work, { recursive: true, force: true })); for (const end of ['SIGINT', 'SIGTERM']) process.on(end, () => process.exit(1))
let right = 0, wrong = 0
const is = (what, good, got) => { if (good) right++; else { wrong++; console.log(`WRONG ${what}: ${String(got).slice(0, 900)}`) } }

// The version of before. Its names go back to what they were, each file that can be another one without breaking is, and then they get names again. .NET and Unity look at theirs, so those stay as they are, and again.js has one name for ever.
{
  const { names } = named(root), old = text => Object.entries(names).reduce((t, [was, now]) => t.replaceAll(now, was).replaceAll(path.posix.basename(now), path.posix.basename(was)), text), isText = f => /\.(html|css|js|webmanifest)$/.test(f)
  for (const f of files(root).filter(f => f !== 'builds.json')) { const to = path.join(before, old(f)), all = fs.readFileSync(path.join(root, f)); fs.mkdirSync(path.dirname(to), { recursive: true }); fs.writeFileSync(to, isText(f) && Object.keys(names).length ? old(all.toString()) : all) }
  for (const f of files(before)) {
    if (/_framework\/(?!dotnet\.js$)|^game\/Build\/|^pagefind\/|^again\.js$/.test(f)) continue
    const more = { '.css': '\nh1 { font-size: 9px !important; }', '.js': '\n;(globalThis.old ??= []).push(1);', '.ts': '\n// old', '.lua': '\n-- old', '.wasm': Buffer.from([0, 4, 3, 111, 108, 100]), '.avif': 'old', '.png': 'old' }[path.extname(f)]
    if (more) fs.appendFileSync(path.join(before, f), more); else if (path.basename(f) === 'kit.json') fs.writeFileSync(path.join(before, f), JSON.stringify({ ...JSON.parse(fs.readFileSync(path.join(before, f), 'utf8')), old: true }))
  }
  if (Object.keys(names).length) give(before, { base })
}

// As GitHub sends it.
const types = { '.html': 'text/html', '.js': 'text/javascript', '.css': 'text/css', '.wasm': 'application/wasm', '.json': 'application/json', '.svg': 'image/svg+xml', '.avif': 'image/avif', '.mp4': 'video/mp4', '.webm': 'video/webm', '.png': 'image/png', '.woff2': 'font/woff2', '.webmanifest': 'application/manifest+json' }
let online = before, oldPages = 0, pages = 0, none = null, dead = null, wait = 0
const fileOf = (folder, address) => { const f = path.join(folder, decodeURIComponent(new URL(address, 'http://x').pathname).slice(base.length)); return fs.existsSync(f) && fs.statSync(f).isDirectory() ? path.join(f, 'index.html') : f }, sum = all => createHash('sha256').update(all).digest('hex').slice(0, 16)
const server = http.createServer(async (q, r) => {
  if (/\/(\?|$)/.test(q.url)) pages++; if (wait && q.method === 'HEAD') await new Promise(then => setTimeout(then, wait))
  if (dead?.test(q.url)) return q.socket.destroy(); if (none?.test(q.url)) return r.writeHead(404).end()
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
  const name = one || 'the front page', visit = async () => { const page = await (await browser.newContext({ viewport: { width: 390, height: 844 }, isMobile: true, hasTouch: true, reducedMotion: 'reduce' })).newPage(); page.setDefaultTimeout(30000); return { page, tells: listen(page) } }, tried = async (page, what) => { try { await use(page) } catch (e) { is(what, false, e.message.split('\n')[0]) } }
  online = root; const fresh = await visit(); await fresh.page.goto(home + one); await tried(fresh.page, `${name}, a new visitor`); const should = await look(fresh.page); { const { old, errors } = await fresh.tells(root); is(`${name}, a new visitor`, !old.length && !errors.length, [...old, ...errors].join('\n')) } await fresh.page.context().close()
  // Here before, and here again. A reload asks for the page alone, and so does a browser that has lost only the page.
  online = before; const again = await visit(); await again.page.goto(home + one); await tried(again.page, `${name}, before`); await again.tells(before)
  online = root; await again.page.reload(); await tried(again.page, `${name}, somebody who was here before`); const { old, errors } = await again.tells(root)
  is(`${name}, somebody who was here before gets no old file`, !old.length && !await again.page.evaluate(() => globalThis.old), old.join(', ')); is(`${name}, and no error`, !errors.length, errors.join('\n')); const now = await look(again.page); is(`${name}, and it looks as it should`, now === should, `${now}\n${should}`)
  await again.page.context().close()
  // The page of then from somewhere, and not one of its files. It loads itself again, and the server has the new one.
  online = root; oldPages = 1; const late = await visit(); await late.page.goto(home + one); await late.page.waitForFunction(() => performance.getEntriesByType('navigation')[0].type === 'reload', null, { timeout: 15000 }).catch(() => { }); await late.page.waitForLoadState(); { const now = await look(late.page); is(`${name}, a page of then without its files is loaded again`, now === should, `${now}\n${should}`) } await late.page.context().close()
}
{ // When a page is loaded again, and when not.
  online = root; const { at } = named(root), type = page => page.evaluate(() => performance.getEntriesByType('navigation')[0].type), exact = f => new RegExp(at(f).replaceAll('.', '\\.') + '$'), says = page => page.locator('.look-again').count()
  const visit = async (address, options = {}) => { const page = await (await browser.newContext({ viewport: { width: 1280, height: 900 }, reducedMotion: 'reduce', ...options })).newPage(); page.setDefaultTimeout(30000); pages = 0; await page.goto(home + address); return page }, rest = async page => { await page.waitForTimeout(2500); return [pages, await says(page)].join() }
  none = exact('look/head.css'); let page = await visit(''); is('a style that is missing on the server too: once, and then it rests', await rest(page) === '2,0', await rest(page)); await page.context().close()
  none = exact('pictures/offer.avif'); page = await visit(''); is('a picture that is missing is no reason', await rest(page) === '1,0', await rest(page)); await page.context().close()
  none = null; dead = exact('look/head.css'); page = await visit(''); is('no network is no reason', await rest(page) === '1,0', await rest(page)); await page.context().close(); dead = null
  if (has('play/index.html')) {
    const text = 'console.log("from a friend")', first = await visit('play/'); await first.waitForSelector('#script .cm-content'); await first.fill('#script .cm-content', text); await first.click('#share'); await first.waitForFunction(() => location.hash.length > 5); const { hash } = new URL(first.url())
    oldPages = 1; await first.goto('about:blank'); await first.goto(home + 'play/?from=mail' + hash); await first.waitForSelector('#script .cm-content'); is('the address stays whole, with the script that somebody shared', first.url() === home + 'play/?from=mail' + hash && await type(first) === 'reload' && (await first.innerText('#script .cm-content')).includes('from a friend'), first.url())
    await first.fill('#script .cm-content', 'console.log("mine")'); pages = 0; none = exact('editor/monaco.js'); await first.locator('.choice input').click() /* it goes back by itself when nothing comes */; await first.waitForSelector('.look-again'); is('an editor that comes later and is gone: a line, and what somebody wrote is there', pages === 0 && (await first.innerText('#script')).includes('mine'), pages); none = null; await first.context().close()
  }
  if (has('events/index.html')) {
    none = exact('look/head.css'); wait = 1500; page = await visit('events/'); await page.fill('#title', 'Mine'); await page.waitForSelector('.look-again'); is('somebody who writes already keeps it', pages === 1 && await page.inputValue('#title') === 'Mine', pages); none = null; wait = 0; await page.context().close()
    page = await visit('events/'); await page.waitForFunction(() => /on the screen/.test(document.getElementById('took').textContent), null, { timeout: 120000 }); none = exact('editor/writer.js'); await page.evaluate(() => { document.getElementById('made').open = true }); await page.waitForSelector('.look-again'); is('a game that runs is not taken away', pages === 1 && await type(page) === 'navigate', pages); none = null; await page.context().close()
  }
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
console.log(`again: ${right} right, ${wrong} wrong${unread ? `, and ${unread} answers that nobody could read` : ''}`); process.exit(wrong ? 1 : 0)
