// The template WebPage~ of the sample Script Games, as Unity makes a page of it, and with the editor of this page. build.mjs puts the current one around an older build, and test.mjs and test/ScriptGames/page.mjs try it without Unity.
import { createHash } from 'node:crypto'
import fs from 'node:fs'
import path from 'node:path'
import { fileURLToPath } from 'node:url'

const here = path.dirname(fileURLToPath(import.meta.url))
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
<meta http-equiv="Content-Security-Policy" content="default-src 'self'; script-src 'self' blob: 'wasm-unsafe-eval' 'sha256-${own}'; worker-src 'self' blob:; connect-src 'self' blob: data:; style-src 'self' 'unsafe-inline'; img-src 'self' data: blob:; object-src 'none'; form-action 'none'; base-uri 'none'">
<meta name="referrer" content="no-referrer">`).replace('</head>', () => `<link rel="stylesheet" href="../editor/editor.css">
<script type="application/json" id="texts">${JSON.stringify(games).replaceAll('<', '\\u003c')}</script>
<script type="module" src="../editor/games.js"></script>
</head>`)
}
