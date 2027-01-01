// The last step of build.mjs: each file that is no page gets a name that changes with what is in it, look.3f2a9c1b7d/head.css or kit.3f2a9c1b7d.json. GitHub tells browsers to keep each file for ten minutes. Under a name that stays, somebody who was here a moment ago gets the new page with the old look and the old scripts.
// A folder changes its name as one, so what its files say of each other stays right. All else that names it is written anew here, and what this step does not see leads to nothing: each test finds that at once. With ?v= behind a name that stays, nobody would see it.
// Then there is the page that the browser kept, which names files of then. keep() leaves those of the last builds online.
import { createHash } from 'node:crypto'
import fs from 'node:fs'
import path from 'node:path'

const { basename, dirname, extname, join, relative } = path.posix, sum = (...all) => { const h = createHash('sha256'); for (const one of all) h.update(one).update('\0'); return h.digest('hex').slice(0, 10) }
const files = root => fs.readdirSync(root, { recursive: true }).map(f => f.split(path.sep).join('/')).filter(f => fs.statSync(path.join(root, f)).isFile()).sort()
/** What others have the address of: the pages, the texts for agents and for search engines, the picture for who shares a link, and what a phone keeps for its home screen. And the list for the next build. */
export const stays = f => /(^|\/)(index|404)\.html$|\.(md|xml|webmanifest)$|^[^/]+\.txt$|^(\.nojekyll|builds\.json|pictures\/share\.png|game\/pages\.json)$/.test(f)
/** Unity names the files of a build by what is in them. */
const byUnity = f => f.startsWith('game/Build/')
/** The part of the site that gets one name: a folder, or a file at the top. */
const part = f => f.split('/').slice(0, /^(docs|game|events|play)\//.test(f) ? 2 : 1).join('/')
const isText = f => /\.(html|css|js|webmanifest|md|txt)$/.test(f), escape = text => text.replace(/[.*+?^${}()|[\]\\]/g, '\\$&')

/** Writes the new names into a text. file: where it stands, for what it says from there. parts: [old name, its files] of each part, a folder or a file at the top, and get(old name) is the new one. */
function point(text, file, parts, get, { base, origin = '' }) {
  const all = new Map()
  for (const [from, inside] of parts) {
    const end = inside.length === 1 && inside[0] === from ? '' : '/', near = relative(dirname(file), from) || `../${from}`, add = (front, name = from) => all.set(front + name + end, () => front + join(dirname(name), basename(get(from))) + end)
    // From where the text stands, and from the top of the site.
    const up = /^(\.\.\/)*/.exec(near)[0]; add(up, near.slice(up.length)); if (!up) add('./')
    for (const top of ['/', base, origin + base]) add(top)
    // The page of a folder whose other files move away from it.
    if (from === dirname(file)) for (const f of inside) all.set(f.slice(from.length + 1), () => `../${basename(get(from))}/${f.slice(from.length + 1)}`)
  }
  if (!all.size) return text
  // Only where an address begins: behind a quote, a bracket or =, or behind the comma of a srcset.
  const said = [...all.keys()].sort((a, b) => b.length - a.length).map(one => escape(one) + (one.endsWith('/') ? '(?!share\\.png)' : '(?=["\'`)?#\\s])'))
  return text.replace(new RegExp(`(?<=["'\`(=]|\\d[wx], )(?:${said.join('|')})`, 'g'), one => all.get(one)())
}

/** Gives the files of a finished folder their names, and writes down in builds.json which they are. where: { base, origin } of the site. */
export function give(root, where) {
  const parts = new Map(), now = new Map(), open = new Set(), texts = new Map(), all = files(root), read = f => fs.readFileSync(path.join(root, f))
  for (const f of all) if (byUnity(f)) { if (!/\/[0-9a-f]{32}\.[^/]+$/.test(f)) throw new Error(`${f} keeps its name when its content changes: "Name Files As Hashes" of Unity is off`) } else if (!stays(f)) parts.set(part(f), [...parts.get(part(f)) ?? [], f])
  const pointed = (f, others) => { const was = read(f); if (!isText(f)) return was; const is = point(was.toString(), f, others, get, where); if (is === was.toString()) return was; texts.set(f, is); return is }
  // A part that names another one has the new name of that in its files, so the other one comes first.
  function get(name) {
    if (now.has(name)) return now.get(name)
    if (open.has(name)) throw new Error(`${[...open, name].join(' > ')}: each names the next one, and so none can have its name first`)
    open.add(name); const others = [...parts].filter(([one]) => one !== name), is = sum(...parts.get(name).flatMap(f => [f, pointed(f, others)])), end = parts.get(name)[0] === name ? extname(name) : ''
    open.delete(name); now.set(name, `${name.slice(0, name.length - end.length)}.${is}${end}`); return now.get(name)
  }
  for (const name of parts.keys()) get(name)
  for (const f of all) if (stays(f)) pointed(f, [...parts])
  for (const [f, text] of texts) fs.writeFileSync(path.join(root, f), text)
  // The files move and not the folder, for what others have the address of stays in it.
  const folders = new Set()
  for (const [name, inside] of parts) for (const f of inside) { const to = path.join(root, now.get(name) + f.slice(name.length)); fs.mkdirSync(path.dirname(to), { recursive: true }); fs.renameSync(path.join(root, f), to); for (let d = dirname(f); d !== '.'; d = dirname(d)) folders.add(d) }
  for (const d of [...folders].sort((a, b) => b.length - a.length)) if (!fs.readdirSync(path.join(root, d)).length) fs.rmdirSync(path.join(root, d))
  fs.writeFileSync(path.join(root, 'builds.json'), JSON.stringify([{ names: Object.fromEntries(now), files: Object.fromEntries(files(root).filter(f => !stays(f)).map(f => [f, sum(read(f))])) }]))
}

/** The names in a finished folder, for tests. at(FILE): where it is now. point(TEXT, FILE): a page that was made without them. In a folder without names all stays as it is. */
export function named(root, where = { base: '/' }) {
  const list = path.join(root, 'builds.json'), [{ names, files: own }] = fs.existsSync(list) ? JSON.parse(fs.readFileSync(list, 'utf8')) : [{ names: {}, files: {} }]
  const parts = Object.entries(names).map(([old, now]) => [old, Object.keys(own).filter(f => f === now || f.startsWith(now + '/')).map(f => old + f.slice(now.length))])
  return { names, files: own, at: f => stays(f) || !names[part(f)] ? f : names[part(f)] + f.slice(part(f).length), point: (text, file) => point(text, file, parts, name => names[name], where) }
}

// They go online one after the other, some minutes each. So three are more than the ten minutes of a browser and the ten of GitHub.
const BEFORE = 3
/** Puts the files of the last builds beside those of this one, from the site that is online. Somebody has a page of then: from a few minutes ago, or open since this morning, and presses Run only now. It asks for the files of its own build. */
export async function keep(root, from) {
  const list = path.join(root, 'builds.json'), [own] = JSON.parse(fs.readFileSync(list, 'utf8')), kept = [], not = []; let count = 0
  const get = async f => { const r = await fetch(new URL(f, from)); if (!r.ok) throw new Error(`${r.status} for ${f}`); return Buffer.from(await r.arrayBuffer()) }
  const builds = await get('builds.json').then(JSON.parse, e => { not.push(e.message); return [] })
  // The version of 2027-01-01 had no such list and plain names, so its files stay under those, once. .NET and Astro have names of their own, which dotnet.js and the pages say. From the next version on this does nothing, and can go.
  if (!builds.length) {
    const plain = async f => { const all = await get(f).catch(() => null); if (!all) return; fs.mkdirSync(path.dirname(path.join(root, f)), { recursive: true }); fs.writeFileSync(path.join(root, f), all); count++; if (basename(f) === 'dotnet.js') await Promise.all([...new Set(all.toString().match(/[\w.]+\.[a-z0-9]{10}\.(?:js|wasm)(?=")/g))].map(one => join(dirname(f), one)).filter(one => !fs.existsSync(path.join(root, one))).map(plain)) }
    for (const f of ['index.html', 'docs/scripts/index.html']) await Promise.all([...new Set((await get(f).catch(() => '')).toString().match(/_astro\/[\w.-]+\.(?:js|css)/g))].map(plain))
    await Promise.all(Object.entries(own.names).flatMap(([was, now]) => Object.keys(own.files).filter(f => f === now || f.startsWith(now + '/')).map(f => plain(was + f.slice(now.length)))))
  }
  for (const build of builds.slice(0, BEFORE)) try {
    const all = Object.entries(build.files), got = [], wanted = all.filter(([f]) => !fs.existsSync(path.join(root, f)))
    for (const [f] of all) if (stays(f) || join('/', f) !== '/' + f) throw new Error(`no name for such a file: ${f}`)
    for (let i = 0; i < wanted.length; i += 8) got.push(...await Promise.all(wanted.slice(i, i + 8).map(async ([f, is]) => { const all = await get(f); if (sum(all) !== is) throw new Error(`${f} is not what it was`); return [f, all] })))
    for (const [f, all] of got) { fs.mkdirSync(path.dirname(path.join(root, f)), { recursive: true }); fs.writeFileSync(path.join(root, f), all); count++ }
    kept.push(build)
  } catch (e) { not.push(e.message) }
  fs.writeFileSync(list, JSON.stringify([own, ...kept]))
  return [`${kept.length} builds from before stay, with ${count} files of their own`, ...not.map(why => `NOT KEPT, a build from before: ${why}`)].join('\n')
}
