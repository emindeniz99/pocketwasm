// The template WebPage~ of the sample Script Games, as Unity makes a page of it, and with the editor of this page. build.mjs puts the current one around an older build, and test.mjs and test/ScriptGames/page.mjs try it without Unity.
import { createHash } from 'node:crypto'
import fs from 'node:fs'
import path from 'node:path'
import { fileURLToPath } from 'node:url'

const here = path.dirname(fileURLToPath(import.meta.url)), demo = path.join(here, '../../unity/Samples/EventDemo')
export const sample = path.join(here, '../../unity/Samples/ScriptGames')

/** What Unity does with a template, as far as this one needs it. */
export function fill(template, names) {
  const on = [true]
  return template.split('\n').filter(line => {
    const how = line.match(/^#(if|endif)\s*(\w*)/)
    if (how?.[1] === 'if') on.push(on.at(-1) && !!names[how[2]])
    if (how?.[1] === 'endif') on.pop()
    return !how && on.at(-1)
  }).join('\n').replace(/\{\{\{ (.*?) \}\}\}/g, (_, code) => new Function(...Object.keys(names), `return ${code}`)(...Object.values(names)))
}

/** The names that Unity put into a page of this template, and null for another page. */
export function names(page) {
  if (!page.includes('window.scriptGames =')) return null
  const given = (what) => { const [, text] = new RegExp(`^\\s*(?:${what}): (".*"),$`, 'm').exec(page) ?? []; return text === undefined ? '' : JSON.parse(text) }, file = (what) => given(what).replace(/^Build\//, '')
  const r = { LOADER_FILENAME: /loader\.src = "Build\/(.*?)"/.exec(page)?.[1] ?? '', DATA_FILENAME: file('dataUrl'), FRAMEWORK_FILENAME: file('frameworkUrl'), CODE_FILENAME: file('codeUrl'), SYMBOLS_FILENAME: file('symbolsUrl'), COMPANY_NAME: given('companyName'), PRODUCT_NAME: given('productName'), PRODUCT_VERSION: given('productVersion') }
  const none = ['LOADER_FILENAME', 'DATA_FILENAME', 'FRAMEWORK_FILENAME', 'PRODUCT_NAME'].filter(n => !r[n])
  if (none.length) throw new Error(`the page of the build does not say ${none.join(', ')}`)
  return { ...r, USE_WASM: r.CODE_FILENAME !== '' }
}

/** The texts of the games, those of the sample and those in the folder games in TypeScript, and what an engine runs of the latter. */
export async function games() {
  const { default: blank } = await import('../scripts/panel/node_modules/ts-blank-space/out/index.js')
  const those = (folder) => fs.readdirSync(folder).filter(f => f.endsWith('.txt')).map(f => [f.slice(0, -4), fs.readFileSync(path.join(folder, f), 'utf8')]), typed = those(path.join(here, 'games'))
  return { texts: Object.fromEntries([...those(path.join(sample, 'Resources')), ...typed].sort(([a], [b]) => a < b ? -1 : 1)), made: Object.fromEntries(typed.map(([name, text]) => [name, blank(text)])) }
}

const site = path.join(here, '../../site')
/** The files of the look: colours, letters and the logo, which site/ has. */
export async function look(out) {
  const { logoFile } = await import(path.join(site, 'src/art.mjs'))
  fs.cpSync(path.join(site, 'public/look'), path.join(out, 'look'), { recursive: true })
  fs.writeFileSync(path.join(out, 'look/logo.svg'), logoFile)
}
/** For the head of a page. up: the way from it to the folder of all. */
const styles = up => `<link rel="icon" href="${up}look/logo.svg">\n<link rel="apple-touch-icon" href="${up}look/logo-180.png">\n<link rel="stylesheet" href="${up}look/look.css">\n<link rel="stylesheet" href="${up}look/head.css">`
/** The bar at its top, with the way home. page: where the page with scripts lies, "play/" below a front page of its own, and "" when it is the first page itself. */
export function top({ up, here, page = '', games = true, events = true }) {
  const link = (name, to, text) => `<a href="${to}"${name === here ? ' aria-current="page"' : ''}>${text}</a>`
  return `<div class="look-head"><a class="look-name" href="${up}${page ? '' : 'index.html'}"><img src="${up}look/logo.svg" alt="">PocketWasm</a><nav aria-label="PocketWasm">${events ? link('events', up + 'events/index.html', 'Events') : ''}${games ? link('game', up + 'game/index.html', 'Games') : ''}${link('play', `${up}${page}index.html`, 'Write')}${link('docs', page ? up + 'docs/' : 'https://github.com/emindeniz99/pocketwasm#all-pages', 'Docs')}${link('', 'https://github.com/emindeniz99/pocketwasm', 'GitHub')}</nav></div>`
}
/** page/index.html for its place. */
export const write = ({ up, page, size, ...has }) => fill_(fs.readFileSync(path.join(here, 'page/index.html'), 'utf8'), { up, size, look: styles(up), top: top({ up, page, here: 'play', ...has }) })
const fill_ = (text, all) => text.replace(/\{\{(\w+)\}\}/g, (_, name) => all[name])

/** The page with the folder editor of this page beside its own folder, and with a policy: this server only, no code out of a text but WebAssembly, and the one script that stands in the page. blob: is for Unity, which unpacks its own files that way. */
export function withEditor(page, games, where = {}) {
  const own = createHash('sha256').update(/<script>([^]*?)<\/script>/.exec(page)[1]).digest('base64')
  const line = '<p><span class="wide">Change a number on the left. The game on the right changes while it runs.</span><span class="narrow">Change a number in the script below the game. The game changes while it runs.</span></p>'
  return page.replace('<html lang="en">', '<html lang="en" class="look-game">').replace('<link rel="icon" href="data:,">\n', '').replace('initial-scale=1"', 'initial-scale=1, viewport-fit=cover"').replace('<body>', () => `<body>\n<div class="look-top">${top({ up: '../', here: 'game', ...where })}${line}</div>`).replace('<meta charset="utf-8">', () => `<meta charset="utf-8">
<meta http-equiv="Content-Security-Policy" content="default-src 'self'; script-src 'self' blob: 'wasm-unsafe-eval' 'sha256-${own}'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; object-src 'none'; form-action 'none'; base-uri 'none'">
<meta name="referrer" content="no-referrer">
<meta name="description" content="Small Unity games that are one script each. Change a number in the script, and the game changes while you play it.">`).replace('</head>', () => `${styles('../')}
<link rel="stylesheet" href="../editor/editor.css">
<link rel="manifest" href="app/${Object.keys(games.texts)[0]}.webmanifest">
<script type="application/json" id="texts">${JSON.stringify(games).replaceAll('<', '\\u003c')}</script>
<script type="module" src="../editor/games.js"></script>
</head>`)
}

/** What a phone needs to put a game on its home screen: one file for each game, which begins with that game, and one for the event demo. */
export function apps(out, { texts }, hasEvents) {
  const write = (file, name, start_url, colour) => {
    const up = '../'.repeat(file.split('/').length - 1), icons = [192, 512].map(size => ({ src: `${up}look/logo-${size}.png`, sizes: `${size}x${size}`, type: 'image/png', purpose: 'any' }))
    fs.mkdirSync(path.dirname(path.join(out, file)), { recursive: true }); fs.writeFileSync(path.join(out, file), JSON.stringify({ name: `${name}, a game of PocketWasm`, short_name: name, start_url, scope: path.posix.join(path.posix.dirname(start_url), '/'), display: 'standalone', background_color: colour, theme_color: colour, icons: [...icons, ...icons.map(one => ({ ...one, purpose: 'maskable' }))] }))
  }
  for (const file of Object.keys(texts)) { const [name, kind] = file.split('.'); write(`game/app/${file}.webmanifest`, name[0].toUpperCase() + name.slice(1) + (kind === 'ts' ? ' in TypeScript' : ''), `../index.html?game=${file}`, '#0d1914') }
  if (hasEvents) write('events/app.webmanifest', 'Garden', './index.html', '#0d1914')
}

/** The event panel of tools/scripts in the look of the site. By itself, on the server of a team, it has its own. */
export const panel = (page, where) => page.replace('<link rel="icon" href="data:,">\n', '').replace('</head>', () => `${styles('../')}
<style>
  :root { font-family: var(--look-words); --line: var(--look-line); --soft: var(--look-soft); --main: var(--look-leaf); --bad: var(--look-bad); --good: var(--look-good); }
  body { background: var(--look-page); color: var(--look-ink); padding-top: 0; } h1 { font: var(--look-title-weight) 1.6rem/1.15 var(--look-words); letter-spacing: var(--look-title-gap); } h2 { font-weight: 650; } small { opacity: 1; color: var(--look-text); }
  button, select, input, textarea { background: var(--look-card); border-color: var(--look-edge); border-radius: var(--look-round-small); } button { background: var(--look-soft); } textarea, .cm-editor .cm-scroller { font-family: var(--look-code); }
  button.main { background: var(--look-button); color: var(--look-on-button); font-weight: 650; box-shadow: 0 3px 0 var(--look-button-low); } #script, fieldset, .parts { border-radius: var(--look-round); } #phone, #dialog { border-radius: var(--look-round-large); }
</style>
</head>`).replace('<body>', () => `<body>\n${top({ up: '../', ...where })}`)

/** The page of the event demo, for the build whose names these are. It lies in a folder beside `game` and `editor`. alone: the game and nothing else, for a frame, one folder below. The script, the values and the pictures are those of the sample. */
export function events(names, { page = '', alone } = {}) {
  const text = (...p) => fs.readFileSync(path.join(...p), 'utf8'), code = text(demo, 'Pictures.cs'), script = text(demo, 'Resources/events.js.txt'), pictures = {}, colours = {}
  for (const [, heads, rows] of code.matchAll(/^((?:[a-z]+ +)+[a-z]+)\n((?:[.a-zA-Z]{12}(?: |\n)){12,})/gm)) heads.split(/ +/).forEach((name, i) => { pictures[name] = rows.trim().split('\n').map(row => row.split(' ')[i]) })
  const letters = /Letters = "(\w+)"/.exec(code)[1], hex = n => '#' + n.map(c => Math.floor(c).toString(16).padStart(2, '0')).join('')
  ;[...code.slice(code.indexOf('int[] colors')).matchAll(/0x([0-9a-f]{6})/g)].slice(0, letters.length).forEach(([, all], i) => { const c = all.match(/../g).map(two => parseInt(two, 16)); colours[letters[i]] = hex(c); colours[letters[i].toUpperCase()] = hex(c.map(one => one * 5 / 8)) })
  const build = { loader: names.LOADER_FILENAME, data: names.DATA_FILENAME, framework: names.FRAMEWORK_FILENAME, code: names.CODE_FILENAME, symbols: names.SYMBOLS_FILENAME, company: names.COMPANY_NAME, product: names.PRODUCT_NAME, version: names.PRODUCT_VERSION }
  const all = { look: styles('../'), top: top({ up: '../', here: 'events', page }), page: `../${page}index.html`, kit: JSON.stringify({ script, values: JSON.parse(text(demo, 'Resources/events.json.txt')), pictures, colours, build }).replaceAll('<', '\\u003c'), lines: script.trim().split('\n').length }
  return fill_(text(here, alone ? 'page/frame.html' : 'page/events.html'), all)
}
