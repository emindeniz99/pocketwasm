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

/** The page with the folder editor of this page beside its own folder, and with a policy: this server only, no code out of a text but WebAssembly, and the one script that stands in the page. blob: is for Unity, which unpacks its own files that way. */
export function withEditor(page, games) {
  const own = createHash('sha256').update(/<script>([^]*?)<\/script>/.exec(page)[1]).digest('base64')
  return page.replace('<meta charset="utf-8">', () => `<meta charset="utf-8">
<meta http-equiv="Content-Security-Policy" content="default-src 'self'; script-src 'self' blob: 'wasm-unsafe-eval' 'sha256-${own}'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; object-src 'none'; form-action 'none'; base-uri 'none'">
<meta name="referrer" content="no-referrer">`).replace('</head>', () => `<link rel="stylesheet" href="../editor/editor.css">
<script type="application/json" id="texts">${JSON.stringify(games).replaceAll('<', '\\u003c')}</script>
<script type="module" src="../editor/games.js"></script>
</head>`)
}

/** The page of the event demo, for the build whose names these are. It lies in a folder beside `game` and `editor`. The script, the values and the pictures are those of the sample. */
export function events(names) {
  const text = (...p) => fs.readFileSync(path.join(...p), 'utf8'), code = text(demo, 'Pictures.cs'), script = text(demo, 'Resources/events.js.txt'), pictures = {}, colours = {}
  for (const [, heads, rows] of code.matchAll(/^((?:[a-z]+ +)+[a-z]+)\n((?:[.a-zA-Z]{12}(?: |\n)){12,})/gm)) heads.split(/ +/).forEach((name, i) => { pictures[name] = rows.trim().split('\n').map(row => row.split(' ')[i]) })
  const letters = /Letters = "(\w+)"/.exec(code)[1], hex = n => '#' + n.map(c => Math.floor(c).toString(16).padStart(2, '0')).join('')
  ;[...code.slice(code.indexOf('int[] colors')).matchAll(/0x([0-9a-f]{6})/g)].slice(0, letters.length).forEach(([, all], i) => { const c = all.match(/../g).map(two => parseInt(two, 16)); colours[letters[i]] = hex(c); colours[letters[i].toUpperCase()] = hex(c.map(one => one * 5 / 8)) })
  const build = { loader: names.LOADER_FILENAME, data: names.DATA_FILENAME, framework: names.FRAMEWORK_FILENAME, code: names.CODE_FILENAME, symbols: names.SYMBOLS_FILENAME, company: names.COMPANY_NAME, product: names.PRODUCT_NAME, version: names.PRODUCT_VERSION }
  const all = { kit: JSON.stringify({ script, values: JSON.parse(text(demo, 'Resources/events.json.txt')), pictures, colours, build }).replaceAll('<', '\\u003c'), lines: script.trim().split('\n').length }
  return text(here, 'page/events.html').replace(/\{\{(\w+)\}\}/g, (_, name) => all[name])
}
