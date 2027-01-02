#!/usr/bin/env node
// build.mjs -o FOLDER [--game FOLDER] [--server ADDRESS] [--panel FOLDER] [--engine FOLDER] [--aot] [--page FOLDER] [--before ADDRESS]: the whole website, a folder of plain files for GitHub Pages: the pages that Astro writes, and what tools/page/build.mjs makes for them. The options are those of tools/page/build.mjs.
// BASE=/some/folder/ builds it for another place than /pocketwasm/, and asks search engines to leave it alone.
// --page: a folder that tools/page/build.mjs made. It is copied and not built again, which saves minutes while somebody works on the site.
// --before: the site that is online, https://NAME/FOLDER/. The files of the last builds there stay beside the new ones, for pages that somebody still has: names.mjs.
// Without --game and without the engine, `node site/build.mjs -o FOLDER --only` makes the front page and the guides alone, in seconds: the live parts are then left out.
import { execFileSync } from 'node:child_process'
import fs from 'node:fs'
import path from 'node:path'
import { fileURLToPath } from 'node:url'
import { parseArgs } from 'node:util'
import { gzipSync } from 'node:zlib'
import { give, keep } from './names.mjs'
import { address, base, origin } from './where.mjs'

const here = path.dirname(fileURLToPath(import.meta.url)), stop = why => { console.error(why); process.exit(1) }, run = (file, args, env, says = 'inherit') => execFileSync('node', [file, ...args], { cwd: here, stdio: ['ignore', says, 'inherit'], env: { ...process.env, ...env } })
const { values } = parseArgs({ options: { output: { type: 'string', short: 'o' }, game: { type: 'string' }, server: { type: 'string', default: '' }, aot: { type: 'boolean' }, panel: { type: 'string' }, engine: { type: 'string' }, page: { type: 'string' }, before: { type: 'string' }, only: { type: 'boolean' } } })
if (!values.output) stop('-o names a new folder')
const out = path.resolve(values.output), files = folder => fs.readdirSync(folder, { recursive: true }).map(f => path.join(folder, f)).filter(f => fs.statSync(f).isFile())
if (fs.existsSync(out) && fs.readdirSync(out).length) stop(`${out} is not empty: name a new folder with -o`)
const astro = path.join(here, 'node_modules/astro/bin/astro.mjs')
if (!fs.existsSync(astro)) stop('run pnpm --dir site install --frozen-lockfile first')

// The page with its engine first: the site says how large the parts are.
if (values.page) fs.cpSync(path.resolve(values.page), out, { recursive: true })
else if (!values.only) run(path.join(here, '../tools/page/build.mjs'), ['-o', out, ...values.game ? ['--game', path.resolve(values.game)] : [], ...values.server ? ['--server', values.server] : [], ...['panel', 'engine'].flatMap(one => values[one] ? ['--' + one, path.resolve(values[one])] : []), ...values.aot ? ['--aot'] : []])
const mb = list => (list.reduce((n, f) => n + (f.endsWith('.unityweb') ? fs.statSync(f).size : gzipSync(fs.readFileSync(f)).length), 0) / 1e6).toFixed(1) + '\u00a0MB', has = f => fs.existsSync(path.join(out, f))
const made = path.join(here, 'dist'), engine = has('_framework') ? ['engine.js', 'engines/quickjs.wasm'].map(f => path.join(out, f)).concat(files(path.join(out, '_framework'))) : []
run('sync.mjs', [])
// What the pages have from the samples of the package. Without the page there is none, and its pages are empty.
fs.writeFileSync(path.join(here, 'src/samples.json'), has('samples.json') ? fs.readFileSync(path.join(out, 'samples.json')) : '{}'); fs.rmSync(path.join(out, 'samples.json'), { force: true })
// --force: Astro keeps pages, and does not see that the colours of code changed.
run(astro, ['build', '--force'], { ASTRO_TELEMETRY_DISABLED: '1', OUT: made, SERVER: values.server, GAME_SIZE: has('game/Build') ? mb(files(path.join(out, 'game/Build'))) : '', ENGINE_SIZE: engine.length ? mb([...engine, path.join(out, 'engines/typescript.wasm')]) : '', TYPES_SIZE: has('editor/knows.js') ? mb([path.join(out, 'editor/knows.js')]) : '', FIRST_SIZE: engine.length ? mb([...engine, ...['page.js', 'kit.json', 'editor/writer.js', 'editor/editor.css'].map(f => path.join(out, f))]) : '' }, 'ignore')
for (const f of files(made)) {
  const to = path.join(out, path.relative(made, f))
  if (fs.existsSync(to) && !fs.readFileSync(to).equals(fs.readFileSync(f))) stop(`both the site and the page have ${path.relative(made, f)}, and not the same`)
}
fs.cpSync(made, out, { recursive: true }); fs.rmSync(made, { recursive: true })
// What the guides carry of others.
const packs = path.join(here, 'node_modules/.pnpm'), licence = ([name, file]) => { const folder = fs.readdirSync(packs).find(f => f.startsWith(name.replace('/', '+') + '@')); if (!folder) stop(`${name} is not there, and the site passes on its licence`); return `\n${'='.repeat(80)}\n${name}, in the guides\n\n${fs.readFileSync(path.join(packs, folder, 'node_modules', name, file), 'utf8').trim()}\n` }
const letters = values.only ? '\n' + fs.readFileSync(path.join(here, 'public/look/fonts/LICENSES.txt'), 'utf8') : ''
fs.appendFileSync(path.join(out, 'licences.txt'), (has('licences.txt') ? '' : 'This website holds code of others, and each part keeps its licence.\n') + [['astro', 'LICENSE'], ['@astrojs/starlight', 'LICENSE'], ['astro-expressive-code', 'LICENSE'], ['pagefind', 'LICENSE/LICENSE']].map(licence).join('') + letters)
// Pages of GitHub gives folders with a _ in front only when this file is there.
fs.writeFileSync(path.join(out, '.nojekyll'), '')
give(out, { base, origin })
if (values.before) console.log(await keep(out, values.before))
const all = files(out)
console.log(`${out}: ${all.length} files, ${(all.reduce((n, f) => n + fs.statSync(f).size, 0) / 1e6).toFixed(1)} MB, for ${address}`)
