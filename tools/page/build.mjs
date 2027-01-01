#!/usr/bin/env node
// build.mjs [-o FOLDER] [--game FOLDER] [--server ADDRESS] [--under NAME] [--panel FOLDER] [--engine FOLDER] [--aot]: makes the page on which visitors try PocketWasm, a folder of plain files for any web server, with the event panel in it. FOLDER of --game is a WebGL build with an index.html; without it the page has no link to one. A build of the sample Script games gets the page and the texts of games that are in this repository now, and the editor. ADDRESS is that of the Worker of samples/server/worker, https://NAME: the page then runs a script there too, and may ask this address and no other.
// --under play: the page lies in the folder play and not at the top, where a site has a front page of its own. site/build.mjs does that.
// A build that has the file pages.json with "events" in it, which tools/page/unity writes, has the sample Event demo too, and gets a second page, in the folder events, for the same files of Unity.
// --panel and --engine: what ../scripts/panel/build.mjs and engine.mjs made already. Both are slow, and the workflow page.yml takes them from an earlier run when nothing in them changed.
// Needs `pnpm install --frozen-lockfile` here, in ../scripts and in ../scripts/panel, and the SDK of .NET 10. --aot, for both engines: ../scripts/README.md says what it brings and needs.
import { execFileSync, spawn } from 'node:child_process'
import { once } from 'node:events'
import fs from 'node:fs'
import path from 'node:path'
import { fileURLToPath } from 'node:url'
import { parseArgs } from 'node:util'
import { gzipSync } from 'node:zlib'
import { engine, licences, typescript } from '../scripts/panel/parts.mjs'
import { apps, events, fill, games, look, names, panel as panelPage, sample, withEditor, write } from './template.mjs'

const here = path.dirname(fileURLToPath(import.meta.url)), root = path.join(here, '../..'), panel = path.join(here, '../scripts/panel')
const { values } = parseArgs({ options: { output: { type: 'string', short: 'o', default: path.join(here, 'bin/page') }, game: { type: 'string' }, server: { type: 'string', default: '' }, under: { type: 'string', default: '' }, panel: { type: 'string' }, engine: { type: 'string' }, aot: { type: 'boolean' } } })
const out = path.resolve(values.output), text = (...p) => fs.readFileSync(path.join(...p), 'utf8'), stop = (why) => { console.error(why); process.exit(1) }
if (fs.existsSync(out) && fs.readdirSync(out).length) stop(`${out} is not empty: name a new folder with -o`)
for (const [folder, name] of [['tools/page', 'monaco-editor'], ['tools/scripts/panel', 'esbuild'], ['tools/scripts', 'typescript']]) if (!fs.existsSync(path.join(root, folder, 'node_modules', name))) stop(`run pnpm --dir ${folder} install --frozen-lockfile first`)
for (const [name, file] of [['panel', 'kit.json'], ['engine', 'licences.json']]) if (values[name] && !fs.existsSync(path.join(values[name], file))) stop(`${values[name]} has no ${file}, so it is no ${name}`)
if (values.game && !fs.existsSync(path.join(values.game, 'index.html'))) stop(`${values.game} has no index.html`)
// http only for a try on this computer.
if (values.server && !/^(https:\/\/[a-z0-9.-]+|http:\/\/127\.0\.0\.1:\d+)$/.test(values.server)) stop(`--server is an address such as https://pocketwasm.NAME.workers.dev, with nothing behind it, and not ${values.server}`)
if (!/^[a-z]*$/.test(values.under)) stop('--under is the name of a folder, such as play')
const page = values.under && values.under + '/', up = page && '../'
const { build } = await import(path.join(panel, 'node_modules/esbuild/lib/main.js'))
fs.mkdirSync(path.join(out, 'engines'), { recursive: true })

// Beside all that follows: it has an engine of its own, and each of the two takes more than a minute with --aot.
let beside = null, ended = [0]
if (values.panel) fs.cpSync(path.resolve(values.panel), path.join(out, 'panel'), { recursive: true })
else { beside = spawn('node', [path.join(panel, 'build.mjs'), '-o', path.join(out, 'panel'), ...values.aot ? ['--aot'] : []], { stdio: ['ignore', 'ignore', 'inherit'] }); ended = once(beside, 'exit'); process.on('exit', () => beside.kill()) }
// The folder editor is whole by itself: whoever has another build of the games puts it beside that. page.js and games.js take writer.js from there, which loads the rest when somebody needs it.
const inputs = {}, at = (f) => path.join(here, 'page', f), bundle = async (folder, files) => Object.assign(inputs, (await build({
  entryPoints: files, outdir: path.join(out, folder), external: ['./writer.js', './editor/writer.js'], nodePaths: ['.', panel].map(p => path.resolve(here, p, 'node_modules')), alias: typescript.alias, plugins: [typescript.plugin('esnext')], loader: { '.d.ts': 'text', '.d.lua': 'text', '.ttf': 'file' },
  metafile: true, bundle: true, minify: true, format: 'esm', target: 'es2024', legalComments: 'none', logLevel: 'warning', define: { SERVER: JSON.stringify(values.server) },
})).metafile.inputs)
await bundle('', [at('page.js'), at('engine.js')])
await bundle('editor', { writer: at('writer.js'), games: at('games.js'), events: at('events.js'), frame: at('frame.js'), knows: at('knows.js'), monaco: at('monaco.js'), 'monaco-worker': 'monaco-editor/editor/editor.worker', editor: at('editor.css'), game: at('game.css') })
// Monaco has copies of its packages inside, which esbuild does not name. Their licences come from the packages.
const monaco = fs.realpathSync(path.join(here, 'node_modules/monaco-editor'))
for (const name of Object.keys(JSON.parse(text(monaco, 'package.json')).dependencies)) inputs[path.join(monaco, '..', name, 'package.json')] = {}
// What scripts see, as Unity writes it: of the games, and of engine/Game.cs.
const made = fs.mkdtempSync(path.join(fs.realpathSync(process.env.TMPDIR ?? '/tmp'), 'page-'))
try { execFileSync('dotnet', ['run', '--project', path.join(here, 'types'), '-c', 'Release', '--artifacts-path', path.join(made, 'work'), '--', made], { encoding: 'utf8', stdio: 'pipe' }) }
catch (e) { stop('what scripts see cannot be written:\n' + (e.stdout ?? e.message)) }
for (const f of ['stage.d.ts', 'stage.d.lua', 'world.d.ts', 'world.d.lua', 'game.d.ts', 'game.d.lua', 'windows.d.ts', 'garden.d.ts']) fs.copyFileSync(path.join(made, f), path.join(out, 'editor', f))
fs.rmSync(made, { recursive: true })
for (const f of ['state.d.ts', 'state.d.lua']) fs.copyFileSync(at(f), path.join(out, 'editor', f))

const engines = path.join(root, 'plugins/guests/engines')
for (const f of ['quickjs.wasm', 'lua.wasm']) fs.copyFileSync(path.join(engines, f), path.join(out, 'engines', f))
fs.copyFileSync(path.join(root, 'samples/try/loot.wasm'), path.join(out, 'loot.wasm'))
let hasEvents = false
if (values.game) {
  fs.cpSync(values.game, path.join(out, 'game'), { recursive: true })
  const given = names(text(values.game, 'index.html'))
  // A change of a script or of the page needs no new build.
  if (given) {
    hasEvents = fs.existsSync(path.join(values.game, 'pages.json')) && JSON.parse(text(values.game, 'pages.json')).includes('events')
    const all = await games()
    fs.writeFileSync(path.join(out, 'game/index.html'), withEditor(fill(text(sample, 'WebPage~/index.html'), given), all, { page, events: hasEvents })); apps(out, all, hasEvents)
    if (hasEvents) { fs.mkdirSync(path.join(out, 'events/game'), { recursive: true }); fs.writeFileSync(path.join(out, 'events/index.html'), events(given, { page })); fs.writeFileSync(path.join(out, 'events/game/index.html'), events(given, { alone: true })) }
  } else console.error(`${values.game} is no build with the page of the sample Script games, so its page stays as it is`)
}
const program = () => { if (!values.engine) return engine(path.join(here, 'engine'), out, values.aot); fs.cpSync(path.resolve(values.engine, '_framework'), path.join(out, '_framework'), { recursive: true }); return JSON.parse(text(values.engine, 'licences.json')) }
try { fs.writeFileSync(path.join(out, 'licences.txt'), licences('page', { inputs }, program(), [['the script engines', text(engines, 'LICENSES.md')], ['the letters, in look/fonts', text(root, 'site/public/look/fonts/LICENSES.txt')], ['codicon.ttf, the icons in Monaco', 'By Microsoft, https://github.com/microsoft/vscode-codicons. Creative Commons Attribution 4.0 International, https://creativecommons.org/licenses/by/4.0/legalcode']])) }
catch (e) { stop(e.message) }

const examples = fs.readdirSync(path.join(here, 'examples')).sort().map(f => { const all = text(here, 'examples', f).trimEnd(); return { language: path.extname(f).slice(1), title: all.split('\n')[0].replace(/^(\/\/|--) /, ''), text: all } })
const offered = text(here, 'engine/Game.cs')
fs.writeFileSync(path.join(out, 'kit.json'), JSON.stringify({ steps: 20, examples, offered: offered.slice(offered.indexOf('[Guest')), games: !!values.game, events: hasEvents }))

{ const [code] = await ended; if (code) stop('the panel was not built') }
// The same files zipped are for servers that look for them. Pages of GitHub zips by itself.
for (const f of fs.readdirSync(out, { recursive: true })) if (/\.(br|gz)$/.test(f) && !f.startsWith('game')) fs.rmSync(path.join(out, f))
// What a first visit loads until the first script can run, as a server sends it that zips.
const first = ['page.js', 'editor/writer.js', 'editor/editor.css', 'engine.js', 'kit.json', 'engines/quickjs.wasm', ...fs.readdirSync(path.join(out, '_framework')).map(f => '_framework/' + f)].map(f => fs.readFileSync(path.join(out, f)))
const mb = (n) => (n / 1e6).toFixed(1) + '\u00a0MB', zipped = mb(first.reduce((n, b) => n + gzipSync(b).length, 0)), plain = mb(first.reduce((n, b) => n + b.length, 0))
let html = write({ up, page, size: zipped, games: !!values.game, events: hasEvents })
const change = (from, to) => { if (html.split(from).length !== 2) stop(`page/index.html does not have this once: ${from}`); html = html.replace(from, () => to) }
if (values.server) {
  change("content=\"default-src 'self';", `content="default-src 'self'; connect-src 'self' ${values.server};`)
  change('<!-- Nothing leaves this page. -->', '<!-- A script leaves this page for this one server, when the visitor presses the button for it. Nothing else does. -->')
  change('Nothing that you write leaves it.', 'Nothing that you write leaves it, except when you press <em>Run it on a server too</em>: that server keeps nothing of it.')
}
look(out)
fs.writeFileSync(path.join(out, 'panel/index.html'), panelPage(text(out, 'panel/index.html'), { page, games: !!values.game, events: hasEvents }))
fs.mkdirSync(path.join(out, page), { recursive: true }); fs.writeFileSync(path.join(out, page, 'index.html'), html)
const all = fs.readdirSync(out, { recursive: true }).map(f => fs.statSync(path.join(out, f))).filter(s => s.isFile())
console.log(`${out}: ${all.length} files, ${mb(all.reduce((n, s) => n + s.size, 0))}. A first visit loads ${zipped} zipped, ${plain} if not.`.replaceAll('\u00a0', ' '))
