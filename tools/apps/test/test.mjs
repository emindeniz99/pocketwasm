// test.mjs: tools/apps with four apps of different ages, against what those apps do with each line. run.sh builds them.
// OUT: the folder with bin/apps.dll and apps/VERSION/game.dll. ENGINES: quickjs.wasm, lua.wasm, python.wasm. TSC, LUALS, PYRIGHT: the programs that know types. UPDATE=1 writes expected anew.
import { spawnSync } from 'node:child_process'
import fs from 'node:fs'
import path from 'node:path'
import { fileURLToPath } from 'node:url'

const here = path.dirname(fileURLToPath(import.meta.url)), out = process.env.OUT, versions = ['1.9', '2.0', '2.1', '3.0']
let good = 0, bad = 0
const is = (name, got, wanted) => { if (got === wanted) good++; else { bad++; console.log(`WRONG ${name}\n  got    ${got}\n  wanted ${wanted}`) } }
const has = (name, got, wanted) => { if (got.includes(wanted)) good++; else { bad++; console.log(`WRONG ${name}\n  got    ${got}\n  wanted ${wanted}`) } }
const dotnet = (...a) => { const r = spawnSync('dotnet', a, { encoding: 'utf8' }); return { said: r.stdout + r.stderr, status: r.status } }
const apps = (...a) => dotnet(path.join(out, 'bin/apps.dll'), ...a)
const fresh = (name) => { const at = path.join(out, name); fs.rmSync(at, { recursive: true, force: true }); fs.mkdirSync(at, { recursive: true }); return at }
const read = (...at) => fs.readFileSync(path.join(...at), 'utf8')
const all = (folder) => fs.readdirSync(folder, { recursive: true, withFileTypes: true }).filter(f => f.isFile()).map(f => path.relative(folder, path.join(f.parentPath, f.name))).sort()

// ---- each app leaves what it offers, one after the other

const folder = fresh('scripts'), kept = []
for (const v of versions) {
  for (const old of fs.readdirSync(folder).filter(f => /\.scripts\.txt$|\.wit$/.test(f))) fs.rmSync(path.join(folder, old))
  is(`app ${v} writes its files`, dotnet(path.join(out, 'apps', v, 'game.dll'), 'files', folder).status, 0)
  const { said, status } = apps('keep', folder, v, '--out')
  kept.push(`${v} (${status})\n${said.replaceAll(folder, 'scripts')}`)
}
const expected = path.join(here, 'expected'), joined = ['game.d.ts', 'game.d.lua', 'game.pyi', 'shop.d.ts', 'shop.d.lua', 'shop.pyi', '__builtins__.pyi']
if (process.env.UPDATE) { fs.mkdirSync(expected, { recursive: true }); for (const f of joined) fs.copyFileSync(path.join(folder, f), path.join(expected, f)); fs.writeFileSync(path.join(expected, 'keep.txt'), kept.join('')) }
for (const f of joined) is(`the types of four apps, ${f}`, read(folder, f), read(expected, f))
is('what each app breaks', kept.join(''), read(expected, 'keep.txt'))
is('all are out', JSON.parse(read(folder, 'apps.json')).open, null)
// An app that players have does not change any more.
fs.appendFileSync(path.join(folder, 'game.scripts.txt'), 'object New\n    get gold: s32\n')
{ const { said, status } = apps('keep', folder, '3.0'); is('another offer with the number of an app that is out', status, 2); has('it says what to do', said, 'Give this one a new number') }
dotnet(path.join(out, 'apps/3.0/game.dll'), 'files', folder); apps('keep', folder, '3.0')

// ---- the marks in the scripts are true: each line alone, in each app

fs.cpSync(path.join(here, 'scripts'), folder, { recursive: true })
const scripts = all(path.join(here, 'scripts')), mark = /(?:\/\/|--|#) (lacks|types) ([\d. ]+)$/
const plain = (f) => f.replace(/\.txt$/, ''), marks = new Map()
const cases = fresh('cases'), wanted = new Map()
for (const f of scripts) {
  const lines = read(folder, f).split('\n'), ending = path.extname(plain(f))
  marks.set(f, lines.map(l => { const m = mark.exec(l); return m ? { kind: m[1], apps: m[2].trim().split(' ') } : undefined }))
  const write = (name, text, not) => { fs.writeFileSync(path.join(cases, name), text); wanted.set(name.replace(/\.ts$/, '.js'), not) }
  // What a compiler says of a type that is wrong everywhere, no app says.
  if (f === 'wrong.ts') continue
  const name = plain(f).replaceAll('/', '-').replace(/\.[^.]*$/, '')
  if (marks.get(f).every(m => !m)) write(`${name}${ending}`, lines.join('\n'), [])
  marks.get(f).forEach((m, i) => { if (m) write(`${name}-${i + 1}${ending}`, lines[i], m.apps) })
}
// TypeScript as the check turns it into JavaScript: the apps get that.
fs.mkdirSync(path.join(cases, 'apps')); fs.cpSync(path.join(folder, 'apps/1.9'), path.join(cases, 'apps/1.9'), { recursive: true })
fs.writeFileSync(path.join(cases, 'apps.json'), '{ "olderApps": "warn" }')
apps('check', cases, '--to', path.join(cases, 'made'), '--tsc', 'none', '--luals', 'none', '--pyright', 'none')
const runs = fresh('runs')
for (const f of wanted.keys()) { const made = path.join(cases, 'made/1.9', f); fs.copyFileSync(fs.existsSync(made) ? made : path.join(cases, f), path.join(runs, f)) }
let ran = 0
for (const v of versions) {
  const { said } = dotnet(path.join(out, 'apps', v, 'game.dll'), 'run', runs), lines = said.trim().split('\n')
  for (const [f, not] of wanted) {
    const line = lines.find(l => new RegExp(`^(good|bad) ${f.replaceAll('.', '\\.')}(:|$)`).test(l))
    if (!line) { if (f.endsWith('.py') && !fs.existsSync(path.join(process.env.ENGINES, 'python.wasm'))) continue; is(`${f} in app ${v}`, said, 'a line'); continue }
    ran++; is(`${f} in app ${v}: ${line}`, line.startsWith('good'), !not.includes(v))
  }
}

// ---- the check says the same, with the simple search and with the programs that know types

const programs = ['--tsc', process.env.TSC, '--luals', process.env.LUALS, '--pyright', process.env.PYRIGHT], none = ['--tsc', 'none', '--luals', 'none', '--pyright', 'none']
const says = {}
for (const [who, options] of [['search', none], ['programs', programs]]) {
  const { said, status } = says[who] = apps('check', folder, ...options)
  for (const f of scripts) marks.get(f).forEach((m, i) => {
    const line = said.split('\n').filter(l => l.startsWith(`${f}:${i + 1}:`)), found = [...new Set(line.flatMap(l => /: apps? ((?:[\d.]*\d(?:, | and )?)+)/.exec(l)?.[1].match(/[\d.]*\d/g) ?? versions))].sort()
    is(`${who}, ${f}:${i + 1}: ${line[0] ?? 'nothing'}`, found.join(' '), m && (m.kind === 'lacks' || who === 'programs') ? m.apps.join(' ') : '')
  })
  is(`${who}, the end`, status, who === 'programs' ? 1 : 1)
}
// An editor for TypeScript with the types of all four, and the settings that the first app wrote: a red line at each place, and no other one.
{
  is('settings for an editor', kept[0].includes('tsconfig.json: new'), true); is('only once', kept.slice(1).join('').includes('tsconfig.json'), false)
  const at = fresh('editor'); for (const f of [...all(folder).filter(f => !f.startsWith('apps'))]) { fs.mkdirSync(path.dirname(path.join(at, f)), { recursive: true }); fs.copyFileSync(path.join(folder, f), path.join(at, f)) }
  const lines = spawnSync('node', [process.env.TSC, '-p', at, '--pretty', 'false'], { encoding: 'utf8', cwd: at }).stdout.split('\n')
  for (const f of scripts.filter(f => /\.(ts|js)$/.test(f))) marks.get(f).forEach((m, i) => {
    const line = lines.find(l => l.startsWith(`${f}(${i + 1},`))
    // No type says that a word of an enum is newer. The text above the enum does.
    is(`an editor, ${f}:${i + 1}: ${line ?? 'nothing'}`, Boolean(line), Boolean(m) && f !== 'word.ts')
  })
  // The language server of Lua looks only at local names. That is why Unity looks too.
  const lua = fresh('editor-lua'); for (const f of ['game.d.lua', 'shop.d.lua']) fs.copyFileSync(path.join(folder, f), path.join(lua, f))
  fs.writeFileSync(path.join(lua, 'a.lua'), 'local gift = game.gift\ngift(5)\nif gift then gift(5) end\ngame.gift(5)\n')
  spawnSync(process.env.LUALS, [`--check=${lua}`, '--checklevel=Hint', '--check_format=json', `--logpath=${lua}.log`])
  const said = Object.values(JSON.parse(read(`${lua}.log`, 'check.json'))).flat().map(x => `${x.range.start.line + 1} ${x.code}`)
  is('an editor for Lua', said.join(', '), '2 need-check-nil')
  spawnSync(process.env.LUALS, [`--doc=${lua}`, `--doc_out_path=${lua}.log`, `--logpath=${lua}.log`])
  const shown = JSON.parse(read(`${lua}.log`, 'doc.json')).find(x => x.name === 'gamelib').fields.find(x => x.name === 'ask').desc
  is('what it shows at a name', shown, 'Not every app has it. Ask first: if game.ask then\nSince app 3.0.')
}
has('the simple search says that it is one', says.search.said, 'a simple search that knows no types, for tsc is not there')
has('a script for all apps', says.programs.said, 'good.ts: fits apps 1.9, 2.0, 2.1 and 3.0')
has('a script for the newest one', says.programs.said, 'new.js: is for app 3.0. Apps 1.9, 2.0 and 2.1 go on with what they have')
has('how to ask', says.programs.said, 'app 2.0 does not have game.offers()[0].left. Ask first: if (game.offers()[0].left)')

// ---- what a program did not look at does not fit

// A folder with these files, and apps 2.0, 2.1 and 3.0. wanted: lines that it has to say. A script that is named there does not fit app 2.0, and one that is not fits all.
const look = (name, files, wanted, options = programs) => {
  const at = fresh('look'); fs.cpSync(path.join(folder, 'apps'), path.join(at, 'apps'), { recursive: true })
  for (const [f, text] of Object.entries({ 'apps.json': '{ "oldest": "2.0" }', ...files })) fs.writeFileSync(path.join(at, f), text)
  const { said, status } = apps('check', at, ...options)
  for (const line of wanted) has(name, said, line)
  for (const f of Object.keys(files).filter(f => /(?<!\.d)\.(js|ts|lua|py)$/.test(f))) is(`${name}: ${f} ${said}`, said.includes(`${f}: fits apps 2.0, 2.1 and 3.0`), !wanted.some(line => line.startsWith(f)))
  return { said, status }
}
const left = 'if (game.offers) game.offers()[0].left.trim()\n', leftLua = 'if game.offers then print(game.offers()[1].left:upper()) end\n', leftPy = 'if hasattr(game, "offers"): print(game.offers()[0].left.upper())\n'
const lacks = 'app 2.0 does not have game.offers()', settings = (o, more = {}) => JSON.stringify({ compilerOptions: o, ...more })
for (const [name, text] of Object.entries({
  'an old option': settings({ moduleResolution: 'node', target: 'es5', baseUrl: '.' }), 'noCheck': settings({ strict: true, noCheck: true }), 'a word that is none': settings({ strict: true, nonsense: 1 }),
  'files left out': settings({ strict: true }, { include: ['other/**/*'] }), 'no script': settings({ strict: true }, { files: [] }), 'no JSON': '{',
})) look(`tsconfig.json, ${name}`, { 'tsconfig.json': text, 'a.ts': left, 'b.js': left }, [`a.ts:1:18: ${lacks}`, `b.js:1:18: ${lacks}`])
look('a mistake in the text of one script', { 'a.ts': left, 'b.js': 'if (game.gold {\n', 'c.js': 'game.pay(1)\n' }, [`a.ts:1:18: ${lacks}`, "b.js:1:15: could not be checked: ')' expected.", 'b.js: fits no app'])
look('a mistake in types of somebody else', { 'more.d.ts': 'interface {', 'a.ts': 'game.pay(1)\n' }, ['a.ts: could not be checked: tsc: more.d.ts(1,11)', 'a.ts: fits no app'])
look('types that take all', { 'more.d.ts': 'declare var game: any;', 'more.d.lua': '---@meta\n---@class gamelib\n---@field [string] any\n', 'a.ts': left, 'b.lua': 'game.pay(1)\n' }, [`a.ts:1:18: ${lacks}`, 'b.lua: could not be checked: lua-language-server: it did not find the mistakes', 'b.lua: fits no app'])
look('what is no matter of an app', { 'a.ts': 'console.log(game.gold)\nconst all = []\nall.push(1)\nfunction twice(x) { return x * 2 }\ntwice(all[0])\n' }, [])
for (const program of ['/no/such/program', '/bin/false', '/bin/true', '/no/such/program.js']) {
  const { said, status } = look(`${program}`, { 'a.ts': 'game.pay(1)\n', 'b.lua': 'game.pay(1)\n', 'c.py': 'game.pay(1)\n' }, ['a.ts: could not be checked: tsc', 'b.lua: could not be checked: lua-language-server', 'c.py: could not be checked: pyright'], ['--tsc', program, '--luals', program, '--pyright', program])
  is(`${program}, the end`, status, 1); is(`${program}: nothing fits`, / fits apps/.test(said), false)
}
look('.luarc.json', { '.luarc.json': '{ "diagnostics": { "disable": ["undefined-field", "undefined-global"] }, "workspace": { "ignoreDir": ["a.lua"] } }', 'a.lua': leftLua }, [`a.lua:1:44: ${lacks}`])
look('a mistake in the text, Lua', { 'a.lua': leftLua, 'b.lua': 'if game.gold then\n', 'c.lua': 'game.pay(1)\n' }, [`a.lua:1:44: ${lacks}`, 'b.lua:1:1: could not be checked: ', 'b.lua: fits no app'])
look('a large script, and one that says it has types only', { 'a.lua': leftLua + '-- as large as a library\n'.repeat(30000), 'b.lua': `---@meta\n${leftLua}`, 'c.lua': '#!/usr/bin/lua\ngame.pay(1)\nreturn 1\n' }, [`a.lua:1:44: ${lacks}`, `b.lua:2:44: ${lacks}`])
for (const [name, text] of Object.entries({ off: '{ "typeCheckingMode": "off" }', warning: '{ "reportAttributeAccessIssue": "warning" }', ignore: '{ "ignore": ["**"] }', exclude: '{ "exclude": ["**"] }', 'no JSON': '{' }))
  look(`pyrightconfig.json, ${name}`, { 'pyrightconfig.json': text, 'a.py': leftPy }, [`a.py:1:52: ${lacks}`])
look('a mistake in the text, Python', { 'a.py': leftPy, 'b.py': 'if (:\n', 'c.py': 'import asyncio\nasync def later(): pass\nawait later()\ngame.pay(1)\n' }, [`a.py:1:52: ${lacks}`, 'b.py:1:4: could not be checked: ', 'b.py: fits no app'])

// ---- what goes to the server

fresh('upload')

const names = ['good.ts', 'new.js', 'good.lua.txt'].map(f => path.join(folder, f)), upload = (olderApps, ...more) => {
  const to = path.join(out, 'upload'); fs.writeFileSync(path.join(folder, 'apps.json'), JSON.stringify({ oldest: '2.0', olderApps }))
  const r = apps('check', folder, ...names, '--to', to, ...none, ...more); return { ...r, files: all(to).join(' ') }
}
fresh('upload/2.1'); fs.writeFileSync(path.join(out, 'upload/2.1/new.js'), 'the one of before')
{
  const { said, status, files } = upload('stop')
  is('stop writes nothing', `${status} ${files}`, '1 2.1/new.js'); has('stop says so', said, 'stopped: nothing is written, for apps.json says "olderApps": "stop"')
}
{
  const { said, status, files } = upload('keep')
  is('keep: each app gets what fits it', `${status} ${files}`, '0 2.0/good.js 2.0/good.lua 2.1/good.js 2.1/good.lua 2.1/new.js 3.0/good.js 3.0/good.lua 3.0/new.js')
  is('keep: an app goes on with what it has', read(out, 'upload/2.1/new.js'), 'the one of before')
  is('the newest gets the new one', read(out, 'upload/3.0/new.js'), read(folder, 'new.js'))
  has('keep: an app that has none', said, 'app 2.0 has no new.js so far, and gets none')
  is('TypeScript goes as JavaScript', /: string|\$\{game.gold\}/.exec(read(out, 'upload/2.0/good.js'))[0], '${game.gold}')
  is('an app that does not count', said.includes('1.9'), false)
}
{ const { status, files } = upload('warn'); is('warn: each app gets all', `${status} ${files} ${read(out, 'upload/2.0/new.js') === read(folder, 'new.js')}`, '0 2.0/good.js 2.0/good.lua 2.0/new.js 2.1/good.js 2.1/good.lua 2.1/new.js 3.0/good.js 3.0/good.lua 3.0/new.js true') }
{ const { said, status } = upload('kep'); is('a word that is none', status, 2); has('it names those that are', said, 'it can be keep, stop or warn') }
is('a wrong question', apps('check', folder, path.join(folder, 'apps.json')).status, 2)
is('no folder', apps('check', path.join(out, 'nowhere')).status, 2)
{ const { said, status } = apps('check', fresh('empty')); is('no app is written down', status, 2); has('it says how', said, 'apps keep FOLDER VERSION') }

// ---- one offer twice gives the types that the generator writes

const same = fresh('same'), guests = path.join(here, '../../../test/Guests/expected')
// Its [Since] says 1.10, so it is no app before that.
for (const v of ['1.10', '1.11']) { for (const f of ['kinds', 'scene']) fs.copyFileSync(path.join(guests, `${f}.scripts.txt`), path.join(same, `${f}.scripts.txt`)); is(`the same offer, ${v}`, apps('keep', same, v).status, 0) }
for (const f of ['kinds.d.ts', 'kinds.d.lua', 'kinds.pyi', 'scene.d.ts', 'scene.d.lua', 'scene.pyi', '__builtins__.pyi']) is(`types from the file, ${f}`, read(same, f), read(guests, f))

// ---- the order of versions

const order = fresh('order'), list = ['0.9', '1.0-beta', '1.0-beta.2', '1.0', '1.0.1', '1.2', '1.9', '1.10', '2.0', '2.0.1', '10.0']
for (const v of [...list].reverse()) { fs.mkdirSync(path.join(order, 'apps', v), { recursive: true }); fs.writeFileSync(path.join(order, 'apps', v, 'game.scripts.txt'), 'game game: Game\n    get gold: s32\n') }
fs.writeFileSync(path.join(order, 'a.js'), 'game.gold')
has('the order of versions', apps('check', order, ...none).said, `a.js: fits apps ${list.slice(0, -1).join(', ')} and 10.0`)

// ---- [Since] for apps of before the first folder

const since = fresh('since'), offer = 'game game: Game\n    get gold: s32\n    get gems: s32; since 1.3\nobject Hero; since 1.3\n    call fly(); since 1.4\n'
fs.writeFileSync(path.join(since, 'game.scripts.txt'), offer); fs.writeFileSync(path.join(since, 'apps.json'), '{\n  "oldest": "1.2",\n  "game": "com.example.mygame"\n}\n'); apps('keep', since, '1.4', '--out')
has('[Since] is newer than the oldest app', read(since, 'game.d.ts'), 'readonly gems?: number'); has('and says when it came', read(since, 'game.d.ts'), '@since 1.3')
is('apps.json keeps the rest', read(since, 'apps.json'), '{\n  "open": null,\n  "oldest": "1.2",\n  "game": "com.example.mygame"\n}\n')
fs.writeFileSync(path.join(since, 'game.scripts.txt'), offer.replace('since 1.3', 'since 1.5'))
has('[Since] against what an app left', apps('keep', since, '1.5').said, 'game.gems has [Since("1.5")] in C#, and app 1.4 has it already')
fs.writeFileSync(path.join(since, 'game.scripts.txt'), offer.replace('since 1.3', 'since 1.7'))
has('[Since] of an app that is not there yet', apps('keep', since, '1.5').said, 'and this app is 1.5. Raise the version')

// ---- what breaks scripts that are out: one change after the other

const before = `game game: Game
    both gold: s32
    get name: string
    call pay(price: s32, why?: string): bool
    call move(x: s32, y: s32)
    call load(name: string): string; later
    call sell(offer: @Offer)
    call last(): @Offer
    call rare(): @Rarity
    call find(name: string): option<s32>
    call want(what: @Wish)
enum Rarity
    case common
    case rare
struct Offer
    field name: string
    field price: s32
struct Wish
    field text: string
`
const changes = [
  ['', '', ''],
  ['    get name: string\n', '', 'game.name is gone'],
  ['call move(x: s32, y: s32)', 'get move: s32', 'game.move is a property now and was a method'],
  ['both gold', 'get gold', 'game.gold cannot be set any more'],
  ['get name: string', 'get name: s32', 'game.name is a whole number now and was a text'],
  ['get name: string', 'get name: option<string>', 'game.name is a text or null now and was a text'],
  ['price: s32, why?: string', 'price: s32', 'takes fewer arguments now'],
  ['price: s32, why?: string', 'price: s32, why: string', 'needs why now'],
  ['price: s32, why?: string', 'price: s32, why?: string, to: string', 'needs to now'],
  ['price: s32, why?: string', 'price: string, why?: string', 'takes something else for price'],
  ['price: s32, why?: string', 'price: s32, why?: string, to?: string', ''],
  ['price: s32, why?: string', 'price: f64, why?: string', ''],
  ['price: s32, why?: string', 'price: option<s32>, why?: string', ''],
  ['x: s32, y: s32', 'y: s32, x: s32', 'has y in another place now'],
  ['x: s32, y: s32', 'left: s32, top: s32', ''],
  ['call move(x: s32, y: s32)', 'call move(x: s32, y: s32): bool', ''],
  ['why?: string): bool', 'why?: string)', 'game.pay gives nothing now and gave true or false'],
  ['why?: string): bool', 'why?: string): bool; later', 'game.pay answers later now'],
  ['string; later', 'string', 'game.load answers at once now'],
  ['call find(name: string): option<s32>', 'call find(name: string): s32', 'game.find gives a whole number now and gave a whole number or null'],
  ['    case rare\n', '', 'Rarity has no "rare" any more'],
  ['    case rare\n', '    case rare\n    case epic\n', ''],
  ['    field price: s32\n', '    field price: s32\n    field left: s32\n', 'Offer has a new field, left'],
  ['    field price: s32\n', '    field price: s32\n    field left: option<s32>\n', ''],
  ['    field price: s32\n', '', 'Offer.price is gone'],
  ['    field price: s32\n', '    field price: f64\n', 'Offer.price is a number now and was a whole number'],
  // Scripts give this one and never read it.
  ['    field text: string\n', '    field words: option<string>\n', 'Wish.text is gone. Scripts that are out give it'],
  ['enum Rarity\n    case common\n    case rare\n', 'struct Rarity\n    field how: s32\n', 'Rarity is a struct now and was an enum'],
  ['game game: Game', 'game world: Game', 'game is gone'],
]
const break_ = fresh('break')
for (const [from, to, says] of changes) {
  fs.rmSync(break_, { recursive: true }); fs.mkdirSync(break_)
  fs.writeFileSync(path.join(break_, 'game.scripts.txt'), before); apps('keep', break_, '1.0', '--out')
  const now = before.replace(from, to); if (from && now === before) throw new Error(from)
  if (now.startsWith('game world')) { fs.rmSync(path.join(break_, 'game.scripts.txt')); fs.writeFileSync(path.join(break_, 'world.scripts.txt'), now) } else fs.writeFileSync(path.join(break_, 'game.scripts.txt'), now)
  const { said, status } = apps('keep', break_, '1.1'), name = `${from.trim()} becomes ${to.trim() || 'nothing'}`
  if (says) { has(name, said, says); is(`${name}: the end`, status, 1) } else is(name, `${status} ${said.replaceAll(break_, 'break')}`, '0 app 1.1: what it offers is in break/apps/1.1\n')
}

console.log(`${good} right, ${bad} wrong. The apps ran ${ran} scripts${fs.existsSync(path.join(process.env.ENGINES, 'python.wasm')) ? '' : '; LEFT OUT Python, for there is no python.wasm (test/Guests/python.sh)'}`)
process.exitCode = bad ? 1 : 0
