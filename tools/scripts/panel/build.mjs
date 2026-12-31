#!/usr/bin/env node
// build.mjs [-o FOLDER] [--game FOLDER] [--aot]: makes the panel, a folder of plain files for any web server. FOLDER of --game has game.d.ts, preview.mjs, rules.mjs, offer.ts with its tests as the first example, templates/, and, when there are some, languages/ for the texts of its templates and pictures/ with NAME.png.
// Needs `pnpm install --frozen-lockfile` here and in the folder above, and the SDK of .NET 10. --aot: the engine runs eight to nine times as fast and has 0.9 MB more; needs `dotnet workload install wasm-tools`.
import { execFileSync } from 'node:child_process'
import fs from 'node:fs'
import path from 'node:path'
import { fileURLToPath, pathToFileURL } from 'node:url'
import { parseArgs } from 'node:util'
import { build as esbuild } from 'esbuild'
import { build, bundle, show } from '../disk.mjs'
import { check, player } from '../check.mjs'
import { defaults, limited, mistakes } from '../settings.mjs'
import { languages, untranslated } from './languages.mjs'

const here = path.dirname(fileURLToPath(import.meta.url)), { values } = parseArgs({ options: { output: { type: 'string', short: 'o', default: path.join(here, 'bin/panel') }, game: { type: 'string', default: path.join(here, '../../../samples/scripts') }, aot: { type: 'boolean' } } })
const out = path.resolve(values.output), from = path.resolve(values.game), text = (...p) => fs.readFileSync(path.join(...p), 'utf8'), stop = (why) => { console.error(why); process.exit(1) }
if (fs.existsSync(out) && fs.readdirSync(out).length) stop(`${out} is not empty: name a new folder with -o`)
fs.mkdirSync(path.join(out, 'templates'), { recursive: true })

// The templates come tested: a designer changes only the settings.
player()
const { from: table, read, over } = await import(pathToFileURL(path.join(from, 'rules.mjs')).href), rules = read(text(from, table))
const templates = {}
await Promise.all(fs.readdirSync(path.join(from, 'templates')).filter(f => f.endsWith('.ts')).map(async f => {
  const name = f.slice(0, -3), schema = limited(JSON.parse(text(from, 'templates', name + '.schema.json')), rules), tests = JSON.parse(text(from, 'templates', name + '.test.json')), got = bundle(path.join(from, 'templates', f), path.join(from, 'game.d.ts'))
  show(got.messages)
  const made = got.modules && build(got), wrong = mistakes(schema, defaults(schema))
  if (wrong.length) stop(`${name}: the settings that it begins with: ${wrong.join('; ')}`)
  if (!made?.wasm || made.messages.some(m => m.level === 'error')) stop(`${name} does not compile`)
  const r = await check(got, made.wasm, tests, { own: made.own })
  r.wrong.push(...over(tests, r.all?.['JZ on PocketWasm'] ?? [], rules))
  if (r.wrong.length || r.differences.length) stop(`${name} does not pass its tests, and node check.mjs says more: ${r.wrong.join('; ')}`)
  fs.writeFileSync(path.join(out, 'templates', name + '.wasm'), made.wasm)
  templates[name] = { schema, functions: got.functions, text: text(from, 'templates', f) }
}))
const compiler = 'jz ' + JSON.parse(text(here, '../node_modules/jz/package.json')).version
const example = { script: text(from, 'offer.ts'), tests: text(from, 'offer.test.json'), settings: '{ "minutes": 60, "discount": 25, "minimumLevel": 5 }' }
const drawn = path.join(from, 'pictures'), pictures = fs.existsSync(drawn) ? fs.readdirSync(drawn).filter(f => f.endsWith('.png')) : []
if (pictures.length) fs.mkdirSync(path.join(out, 'pictures'))
for (const f of pictures) fs.copyFileSync(path.join(drawn, f), path.join(out, 'pictures', f))
const apps = fs.existsSync(path.join(from, 'apps.json')) ? JSON.parse(text(from, 'apps.json')) : {}
fs.writeFileSync(path.join(out, 'kit.json'), JSON.stringify({ oldest: apps.oldest, id: apps.game ?? '', game: text(from, 'game.d.ts'), example, compiler, rules, pictures: pictures.map(f => f.slice(0, -4)), languages: languages(from), templates: Object.fromEntries(Object.entries(templates).sort(([a], [b]) => a < b ? -1 : 1)) }))

for (const [name, texts] of Object.entries(untranslated(from))) if (texts.length) console.error(`languages/${name}.json has nothing for: ${texts.map(t => JSON.stringify(t)).join(', ')}`)

const types = path.join(here, '../node_modules/typescript/lib')
const { metafile } = await esbuild({
  metafile: true, entryPoints: ['tools.js', 'engine.js', 'browser.js', 'page.js'].map(f => path.join(here, 'page', f)), outdir: out, bundle: true, minify: true, format: 'esm', target: 'es2024', legalComments: 'none', logLevel: 'warning',
  alias: { typescript: path.join(types, 'typescript.js'), preview: path.join(from, 'preview.mjs'), rules: path.join(from, 'rules.mjs'), jz: path.join(here, '../node_modules/jz/index.js'), 'jz/interop': path.join(here, '../node_modules/jz/instantiate.js') },
  loader: { '.d.ts': 'text' },
  plugins: [{ name: 'text of types', setup(b) {
    b.onLoad({ filter: /globals\.d\.ts$/ }, () => ({ contents: text(here, '../globals.d.ts'), loader: 'text' }))
    b.onResolve({ filter: /^typescript-libs$/ }, () => ({ path: 'typescript-libs', namespace: 'made' }))
    b.onLoad({ filter: /.*/, namespace: 'made' }, () => {
      const libs = {}, add = (name) => { const file = `lib.${name}.d.ts`; if (libs['/lib/' + file] !== undefined) return; libs['/lib/' + file] = text(types, file); for (const [, more] of libs['/lib/' + file].matchAll(/reference lib="([^"]+)"/g)) add(more) }
      add('es2023')
      return { contents: JSON.stringify(libs), loader: 'json' }
    })
  } }],
})
fs.copyFileSync(path.join(here, '../lower.wasm'), path.join(out, 'lower.wasm'))
for (const f of ['index.html', 'frame.html']) fs.copyFileSync(path.join(here, 'page', f), path.join(out, f))
// A folder of its own for each build: one that compiles ahead takes the code out of the files that the next one would find.
const made = fs.mkdtempSync(path.join(fs.realpathSync(process.env.TMPDIR ?? '/tmp'), 'panel-'))
try { execFileSync('dotnet', ['publish', path.join(here, 'engine'), '-c', 'Release', '-v', 'q', '-nologo', '-clp:NoSummary', `-p:Aot=${!!values.aot}`, '--artifacts-path', path.join(made, 'work'), '-o', path.join(made, 'out')], { encoding: 'utf8', stdio: 'pipe' }) }
catch (e) { stop('the engine does not build:\n' + [...new Set((e.stdout ?? e.message).split('\n').filter(l => /error/.test(l)))].slice(0, 5).join('\n')) }
fs.cpSync(path.join(made, 'out/wwwroot/_framework'), path.join(out, '_framework'), { recursive: true })
// Asked while the folder of the build stands: a fresh copy of the repository has no other one that knows the packages.
const { Items } = JSON.parse(execFileSync('dotnet', ['msbuild', path.join(here, 'engine'), '-nologo', '-p:Configuration=Release', `-p:ArtifactsPath=${path.join(made, 'work')}`, '-t:ResolveFrameworkReferences', '-getItem:ResolvedRuntimePack'], { encoding: 'utf8' }))
fs.rmSync(made, { recursive: true })

// Whoever puts this folder on a public page passes on the code of others: their licences go with it.
const root = path.join(here, '../../..'), licences = [['pocketwasm', text(root, 'LICENSE'), text(root, 'THIRD-PARTY-NOTICES.md')]], those = (folder) => fs.readdirSync(folder).filter(f => /^(licen[cs]e|third-?party-?notice)/i.test(f)).sort().map(f => text(folder, f))
for (const folder of [...new Set(Object.keys(metafile.inputs).map(f => /^(.*node_modules\/(?:@[^/]+\/)?[^/]+)\//.exec(path.resolve(f).split(path.sep).join('/'))?.[1]).filter(Boolean))].sort()) { const { name, version } = JSON.parse(text(folder, 'package.json')); if (!licences.some(l => l[0] === name + ' ' + version)) licences.push([name + ' ' + version, ...those(folder)]) }
for (const pack of Items.ResolvedRuntimePack) licences.push([`.NET, ${pack.NuGetPackageId} ${pack.NuGetPackageVersion}`, ...those(pack.PackageDirectory)])
const none = licences.filter(l => l.length < 2).map(l => l[0])
if (none.length) stop(`no licence found for ${none.join(', ')}`)
fs.writeFileSync(path.join(out, 'licences.txt'), 'This panel holds code of others, and each part keeps its licence.\n\n' + licences.map(l => l[0]).join('\n') + '\n' + licences.map(([name, ...all]) => `\n${'='.repeat(80)}\n${name}\n\n${all.join('\n\n').trim()}\n`).join(''))
console.log(out)
