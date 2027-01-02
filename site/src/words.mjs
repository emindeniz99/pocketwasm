// What the front page says. Each number and each piece of code comes from the place in the repository that has it, and a place that is gone stops the build. sync.mjs writes all of it into words.json, which the page reads.
import fs from 'node:fs'
import path from 'node:path'
import { fileURLToPath } from 'node:url'
import { stripper } from '../../tools/typescript/typescript.mjs'
import { coloured } from './coloured.mjs'

const root = path.join(path.dirname(fileURLToPath(import.meta.url)), '../..'), read = file => fs.readFileSync(path.join(root, file), 'utf8')
const find = (file, what, text = read(file)) => { const m = what.exec(text); if (!m) throw new Error(`${file} does not have ${what} any more, and site/src/words.mjs wants it`); return m[1] }
/** The block of code behind ```language name. */
const block = (file, name) => find(file, new RegExp('```\\w+ ' + name.replace(/[.]/g, '\\.') + '\\n([^]*?)```')).trimEnd()

// ---- numbers

const readme = read('docs/README.md')
export const numbers = {
  core: find('docs/README.md', /adds (\d+ to \d+ KB) to a game's download with its validator/, readme),
  js: find('docs/README.md', /zipped (\d+) KB for JavaScript/, readme), lua: find('docs/README.md', /KB for JavaScript and (\d+) for Lua/, readme), python: (find('docs/scripts.md', /\| ([\d,]+) KB \|\n\| \| \[ready/).replace(',', '') / 1000).toFixed(1).replace('.0', ''),
  tests: find('docs/README.md', /about the binary format, ([\d,]+) of them/, readme),
  loop: find('docs/README.md', /The game goes on after (\d+ ms)/, readme),
  often: find('docs/live-game.md', /asks for it at the start, when the player comes back, and every (\w+ minutes)/),
  unity: find('unity/README.md', /latest version of each line: Unity ([\d., ]+ and later)/),
}

// ---- code

// The games of the sample, each with its picture public/pictures/NAME.avif. A new one in the folder wants a line here.
const GAMES = { arena: [], topple: ['A tower to topple', 'A tower of wood and stone falls beside a little tree'], sand: ['Sand to sort', 'Blue sand runs from one jar into another'], board: ['A garden', 'Plants on a board'], towers: ['Towers', 'Beetles on a way between towers'], weather: ['Three in a row', 'Suns, drops and leaves in rows'], quiz: ['Questions', 'An owl asks who has three hearts'] }
const made = fs.readdirSync(path.join(root, 'unity/Samples/ScriptGames/Resources')).map(f => /^(\w+)\.(js|lua)\.txt$/.exec(f)).filter(Boolean).map(([, name, kind]) => ({ name, kind }))
for (const { name } of made) if (!GAMES[name] || !fs.existsSync(path.join(root, `site/public/pictures/${name}.avif`))) throw new Error(`the game ${name} has no words in site/src/words.mjs, or no picture site/public/pictures/${name}.avif of 540 by 540`)
const tiles = made.filter(({ name }) => GAMES[name].length).sort((a, b) => Object.keys(GAMES).indexOf(a.name) - Object.keys(GAMES).indexOf(b.name)).map(({ name, kind }) => [name, `${GAMES[name][0]}, in ${kind === 'js' ? 'JavaScript' : 'Lua'}`, GAMES[name][1], `${name}.${kind}`])
const many = ['no', 'one', 'two', 'three', 'four', 'five', 'six', 'seven', 'eight', 'nine'][made.length] ?? made.length
const arena = ['RANGE', 'SHOTS_PER_SECOND'].map(name => find('tools/page/games/arena.ts.txt', new RegExp(`^(const ${name}: number = [\\d.]+)`, 'm')))
const shop = block('unity/first-script.md', 'Assets/ShopGame.cs').replace(/^using.*\n|\n\tpublic void Pay[^]*?\n\t\}\n/gm, '').trim().replace(/\n\n/g, '\n').replace(/\t/g, '  ')
const greets = find('unity/first-script.md', /```ts Assets\/shop\.ts\n(shop\.log.*)/)
const install = find('unity/README.md', /```sh\n(node unity\/stage\.mjs [^\n]+)/)

// ---- the script of the first screen, in each language of the folder rule: what the form changes has a mark, and the demo game gets exactly the first one. test/Rule plays all of them

const coins = find('unity/Samples/EventDemo/Garden.cs', /isNew \? "(\d+) /), full = '120', sizes = JSON.parse(read('site/src/rule/sizes.json')), zipped = kind => `${Math.round(sizes[kind].zipped / 1000)} KB`
/** One text in parts, [fold, text] each. All but the rule and the line above it is folded on a phone, and the lines behind it that fill the window everywhere. */
function folded(text, file) {
  const lines = text.trimEnd().split('\n'), rule = lines.findIndex(l => l.includes('Few coins?')), fills = lines.findIndex((l, i) => i > rule && l.includes(full)) + 1, filled = lines.findIndex((l, i) => i >= fills && /price/.test(l)) + 1, join = (from, to) => lines.slice(from, to).join('\n') + '\n'
  if (rule < 1 || !fills || !filled) throw new Error(`site/src/rule/${file} has no rule, or nothing that fills the window`)
  return { parts: [['narrow', join(0, rule)], ['', join(rule, fills)], ['wide', join(fills, filled)], ['narrow', join(filled)]], folds: { wide: `${filled - fills} more lines fill the window`, narrow: `${lines.length - (fills - rule)} more lines fill the window and sell the tulips` } }
}
// What else a player downloads for it, and how large. Of C# the server sends what its compiler made.
const languages = [['ts', 'TypeScript', `plus its engine, once: ${numbers.js}\u00a0KB`], ['lua', 'Lua', `plus its engine, once: ${numbers.lua}\u00a0KB`], ['py', 'Python', `plus its engine, once: ${numbers.python}\u00a0MB`], ['cs', 'C#', 'compiled and zipped, without an engine']].map(([id, name, more]) => {
  const text = read(`site/src/rule/event.${id}`), { parts, folds } = folded(text, 'event.' + id), marked = part => part.replace(/\b1000\b/, '[[1000]]').replace(/\b60\b/, '[[60]]')
  return { id, name, more, folds, size: id === 'cs' ? zipped(id).split(' ') : [Buffer.byteLength(text), 'bytes'], parts: parts.map(([fold, part]) => ({ fold, html: coloured(marked(part), undefined, id).replace('<mark>1000', '<mark data-live="under">1000').replace('<mark>60', '<mark data-live="low">60') })) }
})
// The page of the languages says the same sizes.
const page = read('docs/languages.md')
for (const [id, name, size] of [...languages.map(l => [l.id, l.name, l.size.join(' ')]), ...['rs', 'c', 'cpp', 'go', 'kt'].map(id => [id, '', zipped(id)])]) if (!new RegExp(`/event\\.${id}\\)[^|]*\\| ${size} \\|`).test(page)) throw new Error(`docs/languages.md does not say ${size} for ${name || id}`)
// What a server sends of the first one: JavaScript, as long as the text on the page, with a word for each of the two numbers.
const sent = stripper(fs.readFileSync(path.join(root, 'tools/typescript/typescript.wasm')))(read('site/src/rule/event.ts')).replace(/\b1000\b/, 'UNDER').replace(/\b60\b/, 'LOW')

// The two ways, in the words of the README: [for whom, what, link]
const waysOf = (file, begin) => [...read(file).matchAll(/^- \*\*(If you [^*:]+):\*\* (.+?) \[([^\]]+)\]\((.+)\)$/gm)].map(([, who, what, name, link]) => [who, what, name, link.slice(begin)]), twoWays = waysOf('README.md', 0), places = { 'unity/first-script.md': 'docs/first-script/', 'tools/scripts/docs/idea-to-phone.md': 'docs/idea-to-phone/' }
if (twoWays.length !== 2 || JSON.stringify(twoWays) !== JSON.stringify(waysOf('docs/README.md', 3))) throw new Error('README.md and docs/README.md do not say the same two ways to write one, in the same order')

export const words = {
  numbers,
  title: 'Change your game without an app update.', share: 'PocketWasm: change your game without an app update',
  top: {
    kicker: 'A free WebAssembly engine for Unity games', title: ['Change your game', 'without an app update'],
    lead: 'PocketWasm runs small scripts inside your Unity game. Your server sends a new offer, event or rule, and the game that players already have shows it. On iPhone too.',
    note: 'Free, MIT licence. No release yet: you install from GitHub.',
    steps: ['You change it', 'Your server sends a script', 'The game shows it'], try: 'Try it here: pull the price, or change the rule.',
    price: 'The low price, in coins', who: 'Who pays it? Players with fewer coins than', rules: [[1000, '1,000'], [100, '100']], more: `The full price is ${full} coins.`,
    languages, sent, differ: 'Remote settings change a number that the app knows. A script brings a new rule.', plays: 'The rule is the same in each language. The game on this page plays the TypeScript.',
    same: 'The app did not change.', has: `This player has ${coins} coins:`, pays: ['the low price.', 'the full price.'], phone: 'The demo game shows the offer: three tulips for PRICE coins', coins, full,
  },
  facts: [
    [numbers.loop, 'A mistake stays small', `In our sample an endless loop is stopped after ${numbers.loop}, and the game goes on.`], [numbers.core, 'It is small', 'That is what the core adds to the download of your game.'],
    ['10 languages', 'Write in the one you know', 'TypeScript, JavaScript, Lua, Python, C#, Rust, C, C++, Go or Kotlin.'], [`${numbers.tests} tests`, 'It is checked', 'All official tests of WebAssembly 3.0 for the binary format.'],
  ],
  // The same two sentences stand in README.md and docs/README.md.
  two: { title: 'Two ways to write an event or a rule', ways: twoWays.map(([who, what, name, link]) => [who, what, name, places[link]]) },
  events: {
    who: 'If you plan events', title: 'Players get a new event, and you only fill in a form.', lead: 'These are real windows of the demo game, and each one came from some lines that a server sent. The app has been the same since its first day.',
    list: [['offer-window', 'An offer that runs out', 'You set price, picture and hours.', 'A window with three tulips for 120 coins'], ['days', 'Rewards for seven days', 'You say what each day gives.', 'A window with a reward for each of seven days'], ['wheel', 'A lucky wheel', 'You set how often a prize comes.', 'A wheel with six prizes and the chance of each'], ['orchard', 'Another offer for others', 'A big spender sees this one.', 'A window with ten apple trees for 9,000 coins']],
    notes: [['Some players have an old app', 'When a new plugin needs a function that an old app does not have, that app keeps the version before.'], ['An event goes wrong', `Turn its plugin off on your server. Games that are running hear of it when they look again, every ${numbers.often}.`], ['Only a price changes', 'Then the server can send only the new values, as JSON. The script stays as it is.']],
    go: ['From an idea to a phone', 'docs/idea-to-phone/'],
  },
  today: {
    title: 'Three ways to change a game that is in the store', rows: ['What can be new', 'When players have it', 'What you need'],
    ways: [['An app update', 'Everything, also C# and large pictures', 'After the review, when each player updates', 'A build for each store'], ['Remote settings', 'Only numbers and texts that the app knows already', 'When the game asks your server', 'Each setting built into the app before'], ['PocketWasm', 'New rules too: offers, events, small games', 'When the game asks your server', 'The engine, and functions for scripts, in the app before']],
    note: 'They go together. What the app cannot do on its first day, no script can add later.',
  },
  games: {
    who: 'If you make games', title: 'Change a number, and the game changes while you play.', lead: `Each of these ${many} games is one script. Your gold, the monsters and the hero stay when you change a line.`,
    file: 'arena.ts', code: coloured(arena.join('\n').replace(/SECOND: number = ([\d.]+)/, 'SECOND: number = [[25]]')), was: /SECOND: number = ([\d.]+)/.exec(arena.join())[1],
    list: tiles, go: [`Play all ${many}`, 'game/'],
  },
  code: {
    who: 'If you write the C#', title: 'Scripts get one class of your game, and nothing else.', lead: 'You mark it with [Guest]. Scripts see its public members, and not the rest of your game.',
    shop: coloured(shop), greets: coloured(greets), install: `git clone https://github.com/emindeniz99/pocketwasm\n${install.replace('node unity/', 'node pocketwasm/unity/')}`,
    need: `For the latest version of each line: Unity ${numbers.unity}. You need Node 18 or later. Close Unity, and write the path of your project in place of MyGame.`, go: ['Your first script, step by step', 'docs/first-script/'],
  },
  write: {
    who: 'If you want to try it now', title: 'Write a script here.', lead: 'The engine that runs in the game answers.', compare: 'Run it on a server too, and compare.',
    languages: [
      ['ts', 'TypeScript', 'console.log(`${game.player} has level ${game.level}`)\nconst price: number = game.level < 10 ? 50 : 100\nprice'],
      ['lua', 'Lua', 'print(game.player .. " has level " .. game.level)\nlocal price = game.level < 10 and 50 or 100\nreturn price'],
    ], says: ['Ada has level 7', '50'],                       // the test of the site runs both
    stays: 'Nothing that you write leaves your browser.', except: 'Nothing that you write leaves your browser, except when you press “Run it on a server too”.',
  },
  ask: {
    title: 'Before you say yes',
    list: [
      ['Do the stores allow it?', 'As we read Apple’s rules, new events and rules for the same game are allowed, and another game is not. Google Play forbids downloaded machine code, not what runs in an interpreter.', 'We are no lawyers. Ask the stores before you build on it.', ['The rules of the stores', 'docs/app-stores/']],
      ['Can a script break my game?', 'It sees its own memory and the functions that you give it, nothing else. It has limits for time and memory. A script that never ends is an error, and the game goes on.', 'It has had no security check from outside yet.', ['A day for security', 'docs/security-check/']],
      ['What does it cost me?', `${numbers.core} for the core. The engine for JavaScript adds ${numbers.js} KB, the one for Lua ${numbers.lua}. No money.`, 'It interprets, so it is not for heavy work in each frame.', ['What each part adds', 'docs/sizes/']],
    ],
  },
  fit: { title: 'Is it for you?', yes: ['Offers, events, rules and small games that change after the release', 'iPhone, Android and the browser, with the same files'], no: ['Heavy work in each frame', 'A game that ships this week: there is no release, and no finished game uses it', 'A server or a PC that may make machine code: take Wasmtime'] },
  made: { title: `Built with AI, led by Emin Deniz, and checked by ${numbers.tests} official tests.`, text: 'Those are all the official tests of WebAssembly 3.0 for the binary format. The engine began on 25 December 2026. It ran on one Android phone, one iPad, for two minutes on an iPhone, and in browsers.' },
  more: { title: 'Read on', list: [['Your first script', 'in Unity, without a compiler', 'docs/first-script/'], ['Games made of scripts', 'change them while they play', 'docs/script-games/'], ['Windows from a server', 'new ones after the release', 'docs/windows/'], ['Your language', 'the same rule in ten', 'docs/languages/'], ['A live game', 'a switch, 1 percent first, reports', 'docs/live-game/'], ['Roadmap', 'what comes next', 'docs/roadmap/']] },
}
