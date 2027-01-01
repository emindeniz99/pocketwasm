// node links.mjs FOLDER [--only]: looks through the finished folder without a browser. Exit 1 when a link or an anchor leads nowhere, a page has no title or sentence of its own, two things in a page have one name, something comes from another server, or a file for AI agents is missing.
// --only: the folder has no page of tools/page in it, so links into play/, game/, events/ and panel/ are taken as good.
import fs from 'node:fs'
import path from 'node:path'
import { guides } from './guides.mjs'
import { named } from './names.mjs'
import { address, base, isTrial, origin } from './where.mjs'

const root = path.resolve(process.argv[2]), isOnly = process.argv.includes('--only'), bad = [], read = f => fs.readFileSync(path.join(root, f), 'utf8'), has = f => fs.existsSync(path.join(root, f)), { at } = named(root)
// The panel has a page and a test of its own, and the search brings files for itself.
const files = fs.readdirSync(root, { recursive: true }).map(f => f.split(path.sep).join('/')).filter(f => !/^(panel|pagefind)[.\w]*\//.test(f) && fs.statSync(path.join(root, f)).isFile())
const pages = new Map(files.filter(f => f.endsWith('.html')).map(f => [f, read(f)])), plain = html => html.replace(/<(script|style)\b[^>]*>[^]*?<\/\1>/g, m => m.slice(0, m.indexOf('>') + 1)).replace(/<!--[^]*?-->/g, '')
const ids = new Map([...pages].map(([f, html]) => [f, [...plain(html).matchAll(/\sid="([^"]+)"/g)].map(m => m[1])])), decode = text => text.replace(/&#(\d+);/g, (_, n) => String.fromCharCode(n)).replace(/&quot;/g, '"').replace(/&#x27;/g, "'").replace(/&amp;/g, '&')
let links = 0

/** Whether an address below base is there, and its anchor too. */
function follow(from, raw, url) {
  links++
  if (!url.pathname.startsWith(base)) return bad.push(`${from}: leads out of ${base}: ${raw}`)
  let to = decodeURIComponent(url.pathname.slice(base.length)); if (to === '' || to.endsWith('/')) to += 'index.html'
  if (isOnly && /^(play|game|events|panel)\//.test(to)) return
  if (!has(to)) return bad.push(`${from}: a link to nothing: ${raw}`)
  const anchor = decodeURIComponent(url.hash.slice(1))
  if (anchor && ids.has(to) && anchor !== '_top' && !ids.get(to).includes(anchor)) bad.push(`${from}: no such place in the page: ${raw}`)
}
const seen = new Map()
for (const [f, html] of pages) {
  const text = plain(html), here = new URL(base + f, origin)
  for (const [, name, , raw] of (f === '404.html' ? text.replace(/<link rel="canonical"[^>]*>/, '') : text).matchAll(/\s(href|src|poster|data-game)=("|')(.*?)\2/g)) {
    const url = new URL(decode(raw), here)
    if (url.origin === origin && url.pathname.startsWith(base)) follow(f, raw, url)
    else if (url.origin === origin && !/^https:/.test(raw)) bad.push(`${f}: leads out of ${base}: ${raw}`)
    else if (name !== 'href' && /^https?:/.test(raw)) bad.push(`${f}: comes from another server: ${raw}`)
  }
  for (const [tag] of text.matchAll(/<link\b[^>]*>/g)) if (/rel="(stylesheet|preload|icon|modulepreload)"/.test(tag) && /href="https?:/.test(tag)) bad.push(`${f}: comes from another server: ${tag}`)
  const twice = ids.get(f).filter((id, i, all) => all.indexOf(id) !== i); if (twice.length) bad.push(`${f}: the name ${twice[0]} is there twice`)
  for (const [tag] of text.matchAll(/<img\b[^>]*>/g)) if (!/\salt(=|\s|>)/.test(tag)) bad.push(`${f}: a picture without words: ${tag.slice(0, 120)}`)
  if (!/<html[^>]*\slang="en"/.test(html)) bad.push(`${f}: no language`)
  // The frame with the game and the page for a wrong address are not for search engines.
  if (f === '404.html' || f === 'events/game/index.html') continue
  const [title, about] = [/<title>([^<]+)</, /<meta name="description" content="([^"]+)"/].map(what => what.exec(html)?.[1])
  if (!title || !about) bad.push(`${f}: no ${title ? 'description' : 'title'}`)
  for (const one of [title, about]) { if (seen.has(one)) bad.push(`${f} says the same as ${seen.get(one)}: ${one}`); seen.set(one, f) }
  if (/^(play|game|events)\//.test(f)) { if (!html.includes(`<link rel="canonical" href="${address}${f.replace('index.html', '')}">`)) bad.push(`${f}: it lacks a canonical address`); continue }
  for (const [what, is] of [['a canonical address', `rel="canonical" href="${address}${f.replace(/index\.html$/, '')}"`], ['a picture for who shares it', `property="og:image" content="${address}pictures/share.png"`], ['the look', `href="${base}${at('look/look.css')}"`]]) if (!html.includes(is)) bad.push(`${f}: it lacks ${what}`)
  if (isTrial !== /<meta name="robots" content="noindex"/.test(html)) bad.push(`${f}: ${isTrial ? 'a trial that search engines may take' : 'search engines are sent away'}`)
}

// For AI agents.
for (const g of guides) { if (!pages.has(`docs/${g.slug}/index.html`)) bad.push(`no page for ${g.source}`); else if (!pages.get(`docs/${g.slug}/index.html`).includes(`rel="alternate" type="text/markdown" href="${address}docs/${g.slug}.md"`)) bad.push(`docs/${g.slug}/ does not name its Markdown`) }
if (!has('pictures/share.png')) bad.push('pictures/share.png is missing, which others have the address of')
for (const f of ['llms.txt', 'llms-full.txt', ...guides.map(g => `docs/${g.slug}.md`)]) {
  if (!has(f)) { bad.push(`${f} is missing`); continue }
  const text = read(f)
  if (!text.startsWith('# ')) bad.push(`${f} has no title in its first line`)
  for (const [, raw] of text.matchAll(/\]\((https:[^)\s]+)\)/g)) if (raw.startsWith(address) && !/^(play|game|events|panel)\//.test(raw.slice(address.length))) { const url = new URL(raw); links++; const to = url.pathname.slice(base.length); if (to && !has(to) && !has(to + 'index.html')) bad.push(`${f}: a link to nothing: ${raw}`) }
}
if (!read('llms.txt').includes(`${address}docs/for-agents.md`)) bad.push('llms.txt does not begin with the page for agents')
if (!/docs\/for-agents\//.test(read('index.html'))) bad.push('the front page does not name the page for agents')
if (!/docs\/for-agents\//.test(read('docs/scripts/index.html'))) bad.push('the guides do not name the page for agents')

for (const b of [...new Set(bad)]) console.log('WRONG ' + b)
console.log(`site: ${links} links in ${pages.size} pages and ${guides.length + 2} files for agents, ${bad.length} wrong`)
process.exit(bad.length ? 1 : 0)
