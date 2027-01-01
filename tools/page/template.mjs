// The template WebPage~ of the sample Script Games, as Unity makes a page of it, and with the editor of this page. build.mjs puts the current one around an older build, and test.mjs and test/ScriptGames/page.mjs try it without Unity.
import { createHash } from 'node:crypto'
import fs from 'node:fs'
import path from 'node:path'
import { fileURLToPath } from 'node:url'
import { logoFile } from '../../site/src/art.mjs'
import { band, foot } from '../../site/src/band.mjs'
import { head } from '../../site/src/head.mjs'
import { address } from '../../site/where.mjs'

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

/** The games that come first on the page, in this order: the first one opens, for it shows the most. The others follow by their names. */
const FIRST = ['topple.js', 'arena.js', 'arena.ts']
/** The texts of the games, those of the sample and those in the folder games in TypeScript, and what an engine runs of the latter. */
export async function games() {
  const { default: blank } = await import('../scripts/panel/node_modules/ts-blank-space/out/index.js')
  const those = (folder) => fs.readdirSync(folder).filter(f => f.endsWith('.txt')).map(f => [f.slice(0, -4), fs.readFileSync(path.join(folder, f), 'utf8')]), typed = those(path.join(here, 'games')), place = name => (FIRST.indexOf(name) + FIRST.length + 1) % (FIRST.length + 1)
  return { texts: Object.fromEntries([...those(path.join(sample, 'Resources')), ...typed].sort(([a], [b]) => place(a) - place(b) || (a < b ? -1 : 1))), made: Object.fromEntries(typed.map(([name, text]) => [name, blank(text)])) }
}

const site = path.join(here, '../../site')
/** The files of the look: colours, letters and the logo, which site/ has. */
export function look(out) {
  fs.cpSync(path.join(site, 'public/look'), path.join(out, 'look'), { recursive: true })
  fs.writeFileSync(path.join(out, 'look/logo.svg'), logoFile)
}
/** For the head of a page. up: the way from it to the folder of all. own: its folder on the website, and nothing for a page that stands elsewhere. */
const styles = (up, own) => `${own ? `<link rel="canonical" href="${address}${own}">\n` : ''}<link rel="icon" href="${up}look/logo.svg">\n<link rel="apple-touch-icon" href="${up}look/logo-180.png">\n<meta name="theme-color" content="#bfe3ff">\n${['look', 'head', 'page'].map(name => `<link rel="stylesheet" href="${up}look/${name}.css">`).join('\n')}\n<script src="${up}look/light.js"></script>`

// What stands above and below the tool of each page. GUIDE(name) is the address of a guide.
const WORDS = {
  events: { sun: '58%', who: 'If you plan events', title: 'Change a game that is already in the store.', lead: 'Players have this game on their phones. Change the offer, and they see the new one at once, without a new version of the app.',
    notes: guide => [['The app did not change', 'From its first day it has the garden, the coins and three empty windows. The script fills them.'], ['No real money', 'The coins are those of the demo. All of it runs in your browser, and nothing that you write goes to a server.'], ['Do it in your game', `<a href="${guide('idea-to-phone')}">From an idea to a phone</a>, step by step.`]] },
  game: { sun: '70%', who: 'If you make games', title: 'Change a number, and the game changes while you play.', lead: 'Each of these games is one script. Change a line, and what you have played so far stays.',
    notes: guide => [['Each file is a whole game', 'In JavaScript, TypeScript or Lua, on the engine that a Unity game has on a phone.'], ['A mistake stays small', 'Write an endless loop: it is stopped, and the game goes on.'], ['Do it in your game', `<a href="${guide('script-games')}">Games made of scripts</a>, step by step.`]] },
  play: { sun: '82%', who: 'If you want to try it now', title: 'Write a script here. The engine of the game answers.', lead: 'All of it runs in your browser, in the same engine that a Unity game gets. Nothing that you write leaves it.',
    notes: (guide, size) => [['Nothing to install', `The first visit loads ${size}: the engine, and JavaScript on top of it.`], ['Limits that you set', 'Too many steps or too much memory is an error, not a frozen game.'], ['Do it in Unity', `<a href="${guide('first-script')}">Your first script</a>, without a compiler.`]] },
  panel: { sun: '58%', who: 'If you write events', title: 'Write an event, and try it beside a shop.', lead: 'A script in TypeScript with its settings and its tests. Here it is checked, compiled and played, all in your browser.',
    notes: guide => [['For who plans', 'Open a saved event, and a form takes the place of the script.'], ['One file goes', 'The event is one plugin. Games load it when they look again.'], ['How to write one', `<a href="${guide('programmer')}">Events in TypeScript</a>, with tests.`]] },
}
/** What all of these pages have around their tool: { top, before, after }. up and page: where the page with scripts lies, "play/" below a front page of its own, and "" when it is the first page itself. Then there is no front page, and the guides are on GitHub. here: which page it is. */
export function around({ up, here, page = '', games = true, events = true, size }) {
  const code = 'https://github.com/emindeniz99/pocketwasm/blob/main/', guides = part => page ? `${up}${part}/` : code + 'docs/README.md#all-pages'
  const places = { '': up + (page ? '' : 'index.html'), events: events ? up + 'events/' : null, game: games ? up + 'game/' : null, play: page ? up + page : null, licence: code + 'LICENSE', licences: up + 'licences.txt' }, to = part => part in places ? places[part] : guides(part)
  const { notes, ...words } = WORDS[here], [before, after] = band({ ...words, notes: notes(name => to('docs/' + name), size) })
  return { top: head(to, here === 'panel' ? 'events' : here), before, after: `${after}\n${foot(to)}` }
}
/** page/index.html for its place. */
export const write = ({ up, ...where }) => fill_(fs.readFileSync(path.join(here, 'page/index.html'), 'utf8'), { up, look: styles(up, where.page), ...around({ up, here: 'play', ...where }) })
const fill_ = (text, all) => text.replace(/\{\{(\w+)\}\}/g, (_, name) => all[name])

/** The page with the folder editor of this page beside its own folder, and with a policy: this server only, no code out of a text but WebAssembly, and the one script that stands in the page. blob: is for Unity, which unpacks its own files that way. Its parts stand in the order of this site, and editor/game.css takes the place of its style.css. */
export function withEditor(page, games, where = {}) {
  const own = createHash('sha256').update(/<script>([^]*?)<\/script>/.exec(page)[1]).digest('base64'), { top, before, after } = around({ up: '../', here: 'game', ...where })
  const part = what => { const m = what.exec(page); if (!m) throw new Error(`WebPage~/index.html does not have ${what} any more`); return m[0] }
  const buttons = ['back', 'again', 'loop'].map(id => part(new RegExp(`<button id="${id}"[^]*?</button>`)).replace('<button', `<button class="btn line slim"`)).join('\n')
  return page.replace(/<body>[^]*<\/footer>/, () => `<body>\n${top}\n${before}
<div class="top">${part(/<div id="tabs"[^]*?<\/div>/).replace('<div', '<div class="chips"')}${part(/<span id="time"><\/span>/)}</div>
<div class="gm">
  <div class="script">${part(/<div id="paper">.*<\/div>/).replace('<div', '<div class="edit"')}<div class="under">${buttons}</div></div>
  <div class="plays">${part(/<div id="screen">.*<\/div>/)}<div class="says">${part(/<span id="message".*?<\/span>/)}</div></div>
</div>
<details class="more"><summary>More to try</summary><p>${page.match(/<label[^]*?<\/label>/g).join('\n')}</p></details>
${after}`).replace('<html lang="en">', '<html lang="en" class="look-game">').replace('<link rel="icon" href="data:,">\n<link rel="stylesheet" href="style.css">\n', '').replace('initial-scale=1"', 'initial-scale=1, viewport-fit=cover"').replace('<meta charset="utf-8">', () => `<meta charset="utf-8">
<meta http-equiv="Content-Security-Policy" content="default-src 'self'; script-src 'self' blob: 'wasm-unsafe-eval' 'sha256-${own}'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; object-src 'none'; form-action 'none'; base-uri 'none'">
<meta name="referrer" content="no-referrer">
<meta name="description" content="Small Unity games that are one script each. Change a number in the script, and the game changes while you play it.">`).replace('</head>', () => `${styles('../', where.page && 'game/')}
<link rel="stylesheet" href="../editor/editor.css">
<link rel="stylesheet" href="../editor/game.css">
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

/** The event panel of tools/scripts as a page of the site. By itself, on the server of a team, it has its own look. */
export function panel(page, where) {
  const { top, before, after } = around({ up: '../', here: 'panel', ...where })
  return page.replace('<link rel="icon" href="data:,">\n', '').replace('</head>', () => `${styles('../', where.page && 'panel/')}
<style>
  :root { font-family: var(--look-words); --line: var(--look-line); --soft: var(--look-soft); --main: var(--look-leaf); --bad: var(--look-bad); --good: var(--look-good); }
  body { max-width: none; padding: 0; } .tool header h2 { margin: 0; } .tool h2 { margin: 20px 0 8px; } .tool label { min-width: 0; } .tool input[type=file] { max-width: 100%; } .tool ul { list-style: none; } .columns { min-width: 0; } small { opacity: 1; color: var(--look-text); }
  .tool :is(button, select, input, textarea) { background: var(--look-card); border-color: var(--look-edge); border-radius: var(--look-round-small); } .tool button { background: var(--look-soft); } .tool textarea, .cm-editor .cm-scroller { font-family: var(--look-code); }
  .tool button.main { background: var(--look-button); color: var(--look-on-button); font-weight: 650; box-shadow: 0 3px 0 var(--look-button-low); } .tok-keyword { color: light-dark(#3a2fc4, #c9c0ff); } .tok-string { color: light-dark(#0f6535, #a9e5a8); } .tok-comment { color: var(--look-text); } .tok-number, .tok-bool { color: light-dark(#9a3d0a, #ffc49a); }
  #script, fieldset, .parts { border-radius: var(--look-round); } #phone, #dialog { border-radius: var(--look-round-large); }
</style>
</head>`).replace('<body>', () => `<body>\n${top}\n${before}`).replace(/<main>([^]*)<\/main>/, (_, inside) => `<div class="columns">${inside}</div>`).replace('<h1>Events</h1>', '<h2>Events</h2>').replaceAll('  main {', '  .columns {').replace('{ main {', '{ .columns {').replace('</body>', () => `${after}\n</body>`)
}

/** The page of the event demo, for the build whose names these are. It lies in a folder beside `game` and `editor`. alone: the game and nothing else, for a frame, one folder below. The script, the values and the pictures are those of the sample. */
export function events(names, { page = '', alone } = {}) {
  const text = (...p) => fs.readFileSync(path.join(...p), 'utf8'), code = text(demo, 'Pictures.cs'), script = text(demo, 'Resources/events.js.txt'), pictures = {}, colours = {}
  for (const [, heads, rows] of code.matchAll(/^((?:[a-z]+ +)+[a-z]+)\n((?:[.a-zA-Z]{12}(?: |\n)){12,})/gm)) heads.split(/ +/).forEach((name, i) => { pictures[name] = rows.trim().split('\n').map(row => row.split(' ')[i]) })
  const letters = /Letters = "(\w+)"/.exec(code)[1], hex = n => '#' + n.map(c => Math.floor(c).toString(16).padStart(2, '0')).join('')
  ;[...code.slice(code.indexOf('int[] colors')).matchAll(/0x([0-9a-f]{6})/g)].slice(0, letters.length).forEach(([, all], i) => { const c = all.match(/../g).map(two => parseInt(two, 16)); colours[letters[i]] = hex(c); colours[letters[i].toUpperCase()] = hex(c.map(one => one * 5 / 8)) })
  const build = { loader: names.LOADER_FILENAME, data: names.DATA_FILENAME, framework: names.FRAMEWORK_FILENAME, code: names.CODE_FILENAME, symbols: names.SYMBOLS_FILENAME, company: names.COMPANY_NAME, product: names.PRODUCT_NAME, version: names.PRODUCT_VERSION }
  const all = { look: styles('../', page && 'events/'), ...around({ up: '../', here: 'events', page }), kit: JSON.stringify({ script, values: JSON.parse(text(demo, 'Resources/events.json.txt')), pictures, colours, build }).replaceAll('<', '\\u003c') }
  return fill_(text(here, alone ? 'page/frame.html' : 'page/events.html'), all)
}
