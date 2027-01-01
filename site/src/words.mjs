// What the front page says. Each number and each piece of code comes from the place in the repository that has it, and a place that is gone stops the build. sync.mjs writes all of it into words.json, which the page reads.
import fs from 'node:fs'
import path from 'node:path'
import { fileURLToPath } from 'node:url'

const root = path.join(path.dirname(fileURLToPath(import.meta.url)), '../..'), read = file => fs.readFileSync(path.join(root, file), 'utf8')
const find = (file, what, text = read(file)) => { const m = what.exec(text); if (!m) throw new Error(`${file} does not have ${what} any more, and site/src/words.mjs wants it`); return m[1] }
/** The block of code behind ```language name. */
const block = (file, name) => find(file, new RegExp('```\\w+ ' + name.replace(/[.]/g, '\\.') + '\\n([^]*?)```')).trimEnd()

// ---- numbers

const readme = read('README.md')
export const numbers = {
  core: find('README.md', /adds (\d+ to \d+ KB) to a game's download with its validator/, readme),
  js: find('README.md', /zipped (\d+) KB for JavaScript/, readme), lua: find('README.md', /KB for JavaScript and (\d+) for Lua/, readme),
  tests: find('README.md', /about the binary format, ([\d,]+) of them/, readme),
  loop: find('README.md', /The game goes on after (\d+ ms)/, readme),
  often: find('docs/live-game.md', /asks for it at the start, when the player comes back, and every (\w+ minutes)/),
  unity: find('unity/README.md', /For Unity ([\d., and]+ and later)/),
}

// ---- code, with its colours

const plain = text => text.replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;')
/** HTML of a piece of code. [[25]] is a value with a mark. */
export const coloured = code => code.split('\n').map(line => {
  let out = '', from = 0
  for (const m of line.matchAll(/(\/\/.*$)|(`[^`]*`|"[^"]*"|'[^']*')|\b(using|public|sealed|partial|class|int|void|string|get|private|set|if|throw|new|const|function|return|try|catch|let|while|true)\b|\b(\d+(?:\.\d+)?)\b|(\[\[.*?\]\])/g)) {
    const [all, note, text, word, , mark] = m
    out += plain(line.slice(from, m.index)) + (mark ? `<mark>${plain(mark.slice(2, -2))}</mark>` : `<i class="${note ? 'note' : text ? 'text' : word ? 'word' : 'number'}">${plain(all)}</i>`); from = m.index + all.length
  }
  return out + plain(line.slice(from))
}).join('\n')

const arena = ['RANGE', 'SHOTS_PER_SECOND'].map(name => find('unity/Samples/ScriptGames/Resources/arena.js.txt', new RegExp(`^(const ${name} = [\\d.]+)`, 'm')))
const shop = block('unity/first-script.md', 'Assets/ShopGame.cs').split('\n').filter(l => !/^using|^$|Log\(/.test(l)).join('\n').replace(/\t/g, '  ').replace(') throw new', ')\n      throw new')
const buy = block('unity/first-script.md', 'Assets/shop.js.txt').split('\n').filter(l => l && !/^shop\.log/.test(l)).join('\n')
const install = find('unity/README.md', /```sh\n(node unity\/stage\.mjs [^\n]+)/)
const answer = find('unity/first-script.md', /(one sword, \d+ gold left\n[^\n]+)/)

// ---- the event demo, and what the page begins with

const values = JSON.parse(read('unity/Samples/EventDemo/Resources/events.json.txt')), before = structuredClone(values.offers.new)
Object.assign(values.offers.new, { title: 'Winter is over', price: 60 })                  // as in pictures/offer.webp
const sent = Object.entries(values.offers.new).map(([key, value], i, all) => `<span class="unit">"${key}":${value === before[key] ? plain(JSON.stringify(value)) : `<mark>${plain(JSON.stringify(value))}</mark>`}${i < all.length - 1 ? ',' : '},'}</span>`).join('')

export const words = {
  numbers,
  title: 'Change your game without an app update.',
  lead: 'PocketWasm is a free engine that runs small scripts inside your Unity game. Your server sends a new offer, event or rule, and the game that players already have shows it. On iPhone too.',
  note: 'Free, MIT licence. No release yet: you install from GitHub.',
  live: { values, sent: `<div>{"offers":{</div><div style="--deep:1">"new":{${sent} …</div>`, bytes: Buffer.byteLength(JSON.stringify(values)) },
  facts: [['A mistake stays small', `A script that never ends is stopped, after ${numbers.loop} in our sample, and the game goes on.`], [`${numbers.core} in your app`, 'That is what the engine adds to the download of your game.'], ['8 languages', 'JavaScript, TypeScript, Lua, Python, Rust, C, Go and Kotlin.']],
  how: { title: 'How it works', steps: [['You write it', 'Fill in a form, or write a small script.'], ['Your server sends it', 'The game asks your server and gets a small file.'], ['The same app shows it', 'Players install nothing.']] },
  events: {
    who: 'If you plan events', title: 'Players get a new event, and you only fill in a form.', lead: 'These are real windows of the demo game. The app has been the same since its first day.',
    list: [['offer-window', 'An offer that runs out', 'You set price, picture and hours.', 'A window with three tulips for 120 coins'], ['days', 'Rewards for seven days', 'You say what each day gives.', 'A window with a reward for each of seven days'], ['wheel', 'A lucky wheel', 'You set how often a prize comes.', 'A wheel with six prizes and the chance of each'], ['orchard', 'Another offer for others', 'A big spender sees this one.', 'A window with ten apple trees for 9,000 coins']],
    notes: [['Some players have an old app', 'When a new plugin needs a function that an old app does not have, that app keeps the version before.'], ['An event goes wrong', `Turn its plugin off on your server. Games that are running hear of it when they look again, every ${numbers.often}.`]],
    go: ['From an idea to a phone', 'docs/idea-to-phone/'],
  },
  today: {
    title: 'Today, and with PocketWasm', rows: ['What can be new', 'When players have it', 'What you need'],
    ways: [['An app update', 'Everything, also C# and large pictures', 'After the review, when each player updates', 'A build for each store'], ['Remote settings', 'Only numbers and texts that the app knows already', 'When the game asks your server', 'Each setting built into the app before'], ['PocketWasm', 'New rules too: offers, events, small games', 'When the game asks your server', 'The engine, and functions for scripts, in the app before']],
    note: 'They go together. What the app cannot do on its first day, no script can add later.',
  },
  games: {
    who: 'If you make games', title: 'Change a number, and the game changes while you play.', lead: 'Each of these five games is one script. Your gold, the monsters and the hero stay when you change a line.',
    file: 'arena.js', code: coloured(arena.join('\n').replace(/SECOND = ([\d.]+)/, 'SECOND = [[25]]')), was: /SECOND = ([\d.]+)/.exec(arena.join())[1],
    list: [['board', 'A garden, in Lua', 'Plants on a board'], ['towers', 'Towers, in JavaScript', 'Beetles on a way between towers'], ['weather', 'Three in a row, in Lua', 'Suns, drops and leaves in rows'], ['quiz', 'Questions, in JavaScript', 'An owl asks who has three hearts']], go: ['Play all five', 'game/'],
  },
  code: {
    who: 'If you write the C#', title: 'Scripts get one class of your game, and nothing else.', lead: 'You mark it with [Guest]. Scripts see its public members, and not the rest of your game.',
    shop: coloured(shop), buy: coloured(buy), answer, install: `git clone https://github.com/emindeniz99/pocketwasm\n${install.replace('node unity/', 'node pocketwasm/unity/')}`,
    need: `For Unity ${numbers.unity}. You need Node 18 or later. Close Unity, and write the path of your project in place of MyGame.`, go: ['Your first script, step by step', 'docs/first-script/'],
  },
  write: {
    who: 'If you want to try it now', title: 'Write a script here.', lead: 'The engine that runs in the game answers.', compare: 'Run it on a server too, and compare.',
    script: 'console.log(`${game.player} has level ${game.level}`)\ngame.level < 10 ? 50 : 100', says: ['Ada has level 7', '50'],                       // the test of the site runs it
    stays: 'Nothing that you write leaves your browser.', except: 'Nothing that you write leaves your browser, except when you press “Run it on a server too”.',
  },
  ask: {
    title: 'Before you say yes',
    list: [
      ['Do the stores allow it?', 'As we read Apple’s rules, new events and rules for the same game are allowed, and another game is not. Google Play forbids downloaded machine code, not what runs in an interpreter.', 'We are no lawyers. Ask the stores before you build on it.', ['The rules of the stores', 'docs/start/#the-rules-of-the-stores']],
      ['Can a script break my game?', 'It sees its own memory and the functions that you give it, nothing else. It has limits for time and memory. A script that never ends is an error, and the game goes on.', 'It has had no security check from outside yet.', ['A day for security', 'docs/security-check/']],
      ['What does it cost me?', `${numbers.core} for the core. The engine for JavaScript adds ${numbers.js} KB, the one for Lua ${numbers.lua}. No money.`, 'It interprets, so it is not for heavy work in each frame.', ['What each part adds', 'docs/sizes/']],
    ],
  },
  fit: { title: 'Is it for you?', yes: ['Offers, events, rules and small games that change after the release', 'iPhone, Android and the browser, with the same files'], no: ['Heavy work in each frame', 'A game that ships this week: there is no release, and no finished game uses it', 'A server or a PC that may make machine code: take Wasmtime'] },
  made: { title: `Built with AI, led by Emin Deniz, and checked by ${numbers.tests} official tests.`, text: 'Those are all the official tests of WebAssembly 3.0 for the binary format. The engine began on 25 December 2026. It ran on one Android phone, one iPad, for two minutes on an iPhone, and in browsers.' },
  more: { title: 'Read on', list: [['Your first script', 'docs/first-script/'], ['Games made of scripts', 'docs/script-games/'], ['Windows from a server', 'docs/windows/'], ['Which language', 'docs/languages/'], ['A live game', 'docs/live-game/'], ['What comes next', 'docs/roadmap/']] },
}
