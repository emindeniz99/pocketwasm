#!/usr/bin/env node
// build.mjs [-o FOLDER] [--game FOLDER] [--server ADDRESS] [--aot]: makes the page on which visitors try PocketWasm, a folder of plain files for any web server, with the event panel in it. FOLDER of --game is a WebGL build with an index.html, such as that of the sample Script games; without it the page has no link to one. ADDRESS is that of the Worker of samples/server/worker, https://NAME: the page then runs a script there too, and may ask this address and no other.
// Needs `pnpm install --frozen-lockfile` in ../scripts and in ../scripts/panel, and the SDK of .NET 10. --aot, for both engines: ../scripts/README.md says what it brings and needs.
import { execFileSync } from 'node:child_process'
import fs from 'node:fs'
import path from 'node:path'
import { fileURLToPath } from 'node:url'
import { parseArgs } from 'node:util'
import { gzipSync } from 'node:zlib'
import { engine, licences } from '../scripts/panel/parts.mjs'

const here = path.dirname(fileURLToPath(import.meta.url)), root = path.join(here, '../..'), panel = path.join(here, '../scripts/panel')
const { values } = parseArgs({ options: { output: { type: 'string', short: 'o', default: path.join(here, 'bin/page') }, game: { type: 'string' }, server: { type: 'string', default: '' }, aot: { type: 'boolean' } } })
const out = path.resolve(values.output), text = (...p) => fs.readFileSync(path.join(...p), 'utf8'), stop = (why) => { console.error(why); process.exit(1) }
if (fs.existsSync(out) && fs.readdirSync(out).length) stop(`${out} is not empty: name a new folder with -o`)
if (values.game && !fs.existsSync(path.join(values.game, 'index.html'))) stop(`${values.game} has no index.html`)
// http only for a try on this computer.
if (values.server && !/^(https:\/\/[a-z0-9.-]+|http:\/\/127\.0\.0\.1:\d+)$/.test(values.server)) stop(`--server is an address such as https://pocketwasm.NAME.workers.dev, with nothing behind it, and not ${values.server}`)
const { build } = await import(path.join(panel, 'node_modules/esbuild/lib/main.js'))
fs.mkdirSync(path.join(out, 'engines'), { recursive: true })

execFileSync('node', [path.join(panel, 'build.mjs'), '-o', path.join(out, 'panel'), ...values.aot ? ['--aot'] : []], { stdio: ['ignore', 'ignore', 'inherit'] })
const { metafile } = await build({ metafile: true, entryPoints: ['page.js', 'engine.js'].map(f => path.join(here, 'page', f)), outdir: out, nodePaths: [path.join(panel, 'node_modules')], bundle: true, minify: true, format: 'esm', target: 'es2024', legalComments: 'none', logLevel: 'warning', define: { SERVER: JSON.stringify(values.server) } })
const engines = path.join(root, 'plugins/guests/engines')
for (const f of ['quickjs.wasm', 'lua.wasm']) fs.copyFileSync(path.join(engines, f), path.join(out, 'engines', f))
fs.copyFileSync(path.join(root, 'samples/try/loot.wasm'), path.join(out, 'loot.wasm'))
if (values.game) fs.cpSync(values.game, path.join(out, 'game'), { recursive: true })
try { fs.writeFileSync(path.join(out, 'licences.txt'), licences('page', metafile, engine(path.join(here, 'engine'), out, values.aot), [['the script engines', text(engines, 'LICENSES.md')]])) }
catch (e) { stop(e.message) }

const examples = fs.readdirSync(path.join(here, 'examples')).sort().map(f => { const all = text(here, 'examples', f).trimEnd(); return { language: path.extname(f).slice(1), title: all.split('\n')[0].replace(/^(\/\/|--) /, ''), text: all } })
const offered = text(here, 'engine/Game.cs')
fs.writeFileSync(path.join(out, 'kit.json'), JSON.stringify({ steps: 20, examples, offered: offered.slice(offered.indexOf('[Guest')), games: !!values.game }))

// The same files zipped are for servers that look for them. Pages of GitHub zips by itself.
for (const f of fs.readdirSync(out, { recursive: true })) if (/\.(br|gz)$/.test(f) && !f.startsWith('game')) fs.rmSync(path.join(out, f))
// What a first visit loads until the first script can run, as a server sends it that zips.
const first = ['page.js', 'engine.js', 'kit.json', 'engines/quickjs.wasm', ...fs.readdirSync(path.join(out, '_framework')).map(f => '_framework/' + f)].map(f => fs.readFileSync(path.join(out, f)))
const mb = (n) => (n / 1e6).toFixed(1) + '\u00a0MB', zipped = mb(first.reduce((n, b) => n + gzipSync(b).length, 0)), plain = mb(first.reduce((n, b) => n + b.length, 0))
let html = text(here, 'page/index.html')
const change = (from, to) => { if (html.split(from).length !== 2) stop(`page/index.html does not have this once: ${from}`); html = html.replace(from, () => to) }
change('{{size}}', zipped)
if (values.server) {
  change("content=\"default-src 'self';", `content="default-src 'self'; connect-src 'self' ${values.server};`)
  change('<!-- Nothing leaves this page. -->', '<!-- A script leaves this page for this one server, when the visitor presses the button for it. Nothing else does. -->')
  change('All of it runs in your browser, and nothing that you write goes to a server.', 'All of it runs in your browser. Only <em>Run it on a server too</em> sends your script to a server, which keeps nothing of it.')
}
fs.writeFileSync(path.join(out, 'index.html'), html)
const all = fs.readdirSync(out, { recursive: true }).map(f => fs.statSync(path.join(out, f))).filter(s => s.isFile())
console.log(`${out}: ${all.length} files, ${mb(all.reduce((n, s) => n + s.size, 0))}. A first visit loads ${zipped} zipped, ${plain} if not.`.replaceAll('\u00a0', ' '))
