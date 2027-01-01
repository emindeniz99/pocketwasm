// What the pages of the website have of the samples of the package, and the page around the event panel.
import fs from 'node:fs'
import path from 'node:path'
import { fileURLToPath } from 'node:url'
import { logoFile } from '../../site/src/art.mjs'
import { band, foot } from '../../site/src/band.mjs'
import { head } from '../../site/src/head.mjs'
import { address, to } from '../../site/where.mjs'

const here = path.dirname(fileURLToPath(import.meta.url)), sampleOfEvents = path.join(here, '../../unity/Samples/EventDemo')
export const sample = path.join(here, '../../unity/Samples/ScriptGames')

/** The files of a build of the games, by what they are, and what Unity calls the game: the saved games of a visitor lie under these names, and unity/Editor/DemoBuild.cs has the same. */
export function build(folder) {
  const all = fs.readdirSync(folder), one = what => all.find(f => new RegExp(`\\.${what}(\\.\\w+)?$`).test(f))
  return { loader: one('loader\\.js'), data: one('data'), framework: one('framework\\.js'), code: one('wasm'), company: 'PocketWasm', product: 'Games made of scripts', version: '1.0' }
}

/** What a game is called on the home screen of a phone, as a manifest has it. The page says the same. */
const home = name => ({ name: `${name}, a game of PocketWasm`, short_name: name })
/** The games that come first on the page, in this order: the first one opens, for it shows the most. The others follow by their names. */
const FIRST = ['topple.js', 'arena.js', 'arena.ts']
/** The texts of the games, those of the sample and those in the folder games in TypeScript, what an engine runs of the latter, and the names of all. */
export async function games() {
  const { default: blank } = await import('../scripts/panel/node_modules/ts-blank-space/out/index.js')
  const those = (folder) => fs.readdirSync(folder).filter(f => f.endsWith('.txt')).map(f => [f.slice(0, -4), fs.readFileSync(path.join(folder, f), 'utf8')]), typed = those(path.join(here, 'games')), place = name => (FIRST.indexOf(name) + FIRST.length + 1) % (FIRST.length + 1)
  const texts = Object.fromEntries([...those(path.join(sample, 'Resources')), ...typed].sort(([a], [b]) => place(a) - place(b) || (a < b ? -1 : 1)))
  const named = (name, kind) => name[0].toUpperCase() + name.slice(1) + (kind === 'ts' ? ' in TypeScript' : '')
  return { texts, made: Object.fromEntries(typed.map(([name, text]) => [name, blank(text)])), names: Object.fromEntries(Object.keys(texts).map(file => [file, home(named(...file.split('.')))])) }
}

const site = path.join(here, '../../site')
/** The files of the look: colours, letters and the logo, which site/ has. */
export function look(out) {
  fs.cpSync(path.join(site, 'public/look'), path.join(out, 'look'), { recursive: true })
  fs.writeFileSync(path.join(out, 'look/logo.svg'), logoFile)
}
/** For the head of a page. up: the way from it to the folder of all. own: its folder on the website. */
const styles = (up, own) => `<link rel="canonical" href="${address}${own}">\n<link rel="icon" href="${up}look/logo.svg">\n<link rel="apple-touch-icon" href="${up}look/logo-180.png">\n<meta name="theme-color" content="#bfe3ff">\n${['look', 'head', 'page'].map(name => `<link rel="stylesheet" href="${up}look/${name}.css">`).join('\n')}\n<script src="${up}look/light.js"></script>`

// What stands above and below the tool of each page. GUIDE(name) is the address of a guide.
const WORDS = {
  panel: { sun: '58%', who: 'If you write events', title: 'Write an event, and try it beside a shop.', lead: 'A script in TypeScript with its settings and its tests. Here it is checked, compiled and played, all in your browser.',
    notes: guide => [['For who plans', 'Open a saved event, and a form takes the place of the script.'], ['One file goes', 'The event is one plugin. Games load it when they look again.'], ['How to write one', `<a href="${guide('programmer')}">Events in TypeScript</a>, with tests.`]] },
}
/** What these pages have around their tool: { top, before, after }. here: which page it is. */
export function around(here) {
  const { notes, ...words } = WORDS[here], [before, after] = band({ ...words, notes: notes(name => to('docs/' + name)) })
  return { top: head(to, here === 'panel' ? 'events' : here), before, after: `${after}\n${foot(to)}` }
}
/** The event panel of tools/scripts as a page of the site. By itself, on the server of a team, it has its own look. */
export function panel(page) {
  const { top, before, after } = around('panel')
  return page.replace('<link rel="icon" href="data:,">\n', '').replace('</head>', () => `${styles('../', 'panel/')}
<style>
  :root { font-family: var(--look-words); --line: var(--look-line); --soft: var(--look-soft); --main: var(--look-leaf); --bad: var(--look-bad); --good: var(--look-good); }
  body { max-width: none; padding: 0; } .tool header h2 { margin: 0; } .tool h2 { margin: 20px 0 8px; } .tool label { min-width: 0; } .tool input[type=file] { max-width: 100%; } .tool ul { list-style: none; } .columns { min-width: 0; } small { opacity: 1; color: var(--look-text); }
  .tool :is(button, select, input, textarea) { background: var(--look-card); border-color: var(--look-edge); border-radius: var(--look-round-small); } .tool button { background: var(--look-soft); } .tool textarea, .cm-editor .cm-scroller { font-family: var(--look-code); }
  .tool button.main { background: var(--look-button); color: var(--look-on-button); font-weight: 650; box-shadow: 0 3px 0 var(--look-button-low); } .tok-keyword { color: light-dark(#3a2fc4, #c9c0ff); } .tok-string { color: light-dark(#0f6535, #a9e5a8); } .tok-comment { color: var(--look-text); } .tok-number, .tok-bool { color: light-dark(#9a3d0a, #ffc49a); }
  #script, fieldset, .parts { border-radius: var(--look-round); } #phone, #dialog { border-radius: var(--look-round-large); }
</style>
</head>`).replace('<body>', () => `<body>\n${top}\n${before}`).replace(/<main>([^]*)<\/main>/, (_, inside) => `<div class="columns">${inside}</div>`).replace('<h1>Events</h1>', '<h2>Events</h2>').replaceAll('  main {', '  .columns {').replace('{ main {', '{ .columns {').replace('</body>', () => `${after}\n</body>`)
}

/** What the pages with the event demo have of the sample: its script, its values, its pictures and their colours. */
export function demo() {
  const text = (...p) => fs.readFileSync(path.join(...p), 'utf8'), code = text(sampleOfEvents, 'Pictures.cs'), script = text(sampleOfEvents, 'Resources/events.js.txt'), pictures = {}, colours = {}
  for (const [, heads, rows] of code.matchAll(/^((?:[a-z]+ +)+[a-z]+)\n((?:[.a-zA-Z]{12}(?: |\n)){12,})/gm)) heads.split(/ +/).forEach((name, i) => { pictures[name] = rows.trim().split('\n').map(row => row.split(' ')[i]) })
  const letters = /Letters = "(\w+)"/.exec(code)[1], hex = n => '#' + n.map(c => Math.floor(c).toString(16).padStart(2, '0')).join('')
  ;[...code.slice(code.indexOf('int[] colors')).matchAll(/0x([0-9a-f]{6})/g)].slice(0, letters.length).forEach(([, all], i) => { const c = all.match(/../g).map(two => parseInt(two, 16)); colours[letters[i]] = hex(c); colours[letters[i].toUpperCase()] = hex(c.map(one => one * 5 / 8)) })
  return { script, name: home('Garden'), values: JSON.parse(text(sampleOfEvents, 'Resources/events.json.txt')), pictures, colours }
}
