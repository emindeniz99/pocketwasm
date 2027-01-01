// All words of the site, in one place. In brackets: where the claim stands in the repository.
// [[x]] marks the value that changed: it is drawn on gold.
const repo = 'https://github.com/emindeniz99/pocketwasm';
module.exports = {
  name: 'PocketWasm', repo,
  menu: [['Events', '#events'], ['Games', '#games'], ['Code', '#code'], ['Docs', 'docs/'], ['GitHub', repo]],
  top: {
    kicker: 'A free WebAssembly engine for Unity games',
    title: ['Change your game', 'without an app update'],   // the full stop is the gold square
    lead: 'PocketWasm runs small scripts inside your Unity game. Your server sends a new offer, event or rule, and the game that players already have shows it. On iPhone too.',
    go: ['Install in Unity', '#install'], second: ['The whole demo', 'events/'],
    note: 'Free, MIT licence. No release yet: you install from GitHub.',
    try: 'Try it here: pull the price, or change the rule.',
    steps: ['You change it', 'Your server sends a script', 'The game shows it'],
    price: 'The low price, in coins', who: 'Who pays it? Players with fewer coins than', rules: [[1000, '1,000'], [100, '100']], mine: 500,
    more: 'The full price is 120 coins.',
    // The script of the first screen, as the server sends it: projects design/hero/event.js, run in the demo game that is online on 2027-01-01.
    // [[x]] marks what the form changed. Lines between <fold> and </fold> are sent too; a narrow screen folds them away behind a button.
    script: (under, price, mark = false) => { const m = v => mark ? '[[' + v + ']]' : v; return `let price

function onEvent() {
  // Few coins? Pay less.
  price = garden.coins < ${m(under)} ? ${m(price)} : 120
<fold>
  const offer = windows.open('offer')
  windows.fill(offer,
    ['title', 'picture', 'count',
     'text', 'time', 'buy'],
    ['Spring flowers', 'tulip', '×3',
     '3 tulips for you', 'Today',
     String(price)])
</fold>}
<fold>

function onWindow(window, part) {
  if (part === 'buy' && garden.pay(price))
    garden.give('tulip', 3)
}
</fold>`.replace(mark ? /^\b$/ : /<fold>\n|<\/fold>/g, ''); },
    file: 'event.js', folded: ['7 more lines fill the window', '5 more lines: the buy button'],   // the first fold is closed on every screen, the second only on a narrow one; a tap opens them
    bytes: 'N bytes', differ: 'Remote settings change a number that the app knows. A script brings a new rule.',
    same: 'The app did not change.', has: 'This player has 500 coins:', pays: ['the low price.', 'the full price.'],
    phone: 'The demo game shows the offer for PRICE coins',
  },
  facts: [ // README
    ['12 ms', 'A mistake stays small', 'In our sample an endless loop is stopped after 12 ms, and the game goes on.'],
    ['67 to 73 KB', 'It is small', 'That is what the core adds to the download of your game.'],
    ['8 languages', 'Write in the one you know', 'JavaScript, TypeScript, Lua, Python, Rust, C, Go or Kotlin.'],
    ['64,201 tests', 'It is checked', 'All official tests of WebAssembly 3.0 for the binary format.'],
  ],
  events: {
    who: 'If you plan events', title: 'Players get a new event, and you only fill in a form.',
    lead: 'These are real windows of the demo game. Each one is some lines that a server sent. The app has been the same since its first day.',
    list: [['win-offer-120', 'An offer that runs out', 'You set price, picture and hours.'], ['win-days', 'Rewards for seven days', 'You say what each day gives.'], ['win-wheel', 'A lucky wheel', 'You set how often a prize comes.'], ['win-orchard', 'Another offer for others', 'A big spender sees this one. Both phones got the same file.']],
    notes: [['Some players have an old app', 'When a new plugin needs a function that an old app does not have, that app keeps the version before.'], ['An event goes wrong', 'Turn its plugin off on your server. Games that are running hear of it when they look again, every five minutes.'], ['Only a price changes', 'Then the server sends only the new values, as JSON. The script stays as it is.']], // docs/live-game.md
  },
  today: {
    title: 'Three ways to change a game that is in the store', rows: ['What can be new', 'When players have it', 'What you need'],
    ways: [['An app update', 'Everything, also C# and large pictures', 'After the review, when each player updates', 'A build for each store'], ['Remote settings', 'Only numbers and texts that the app knows already', 'When the game asks your server', 'Each setting built into the app before'], ['PocketWasm', 'New rules too: offers, events, small games', 'When the game asks your server', 'The engine, and functions for scripts, in the app before']],
    note: 'They go together. What the app cannot do on its first day, no script can add later.',
  },
  games: {
    who: 'If you make games', title: 'Change a number, and the game changes while you play.', lead: 'Each of these five games is one script. Your gold, the monsters and the hero stay when you change a line.',
    file: 'arena.js', code: 'const HERO_SPEED = 38\nconst RANGE = 45   // how far the hero shoots\nconst SHOTS_PER_SECOND = [[25]]', said: 'The game has your script.', was: 'It was 2.5 a moment ago.',
    main: ['arena', 'Arena, in JavaScript'],
    list: [['board', 'A garden, in Lua'], ['towers', 'Towers, in JavaScript'], ['weather', 'Three in a row, in Lua'], ['quiz', 'Questions, in JavaScript']], go: ['Play all five', 'game/'],
  },
  code: {
    who: 'If you write the C#', title: 'Scripts get one class of your game, and nothing else.', lead: 'You mark it with [Guest]. Scripts see its public members, and not the rest of your game.',
    cs: ['ShopGame.cs, in your game', '[Guest("shop")]\npublic sealed partial class ShopGame\n{\n  public int Gold { get; private set; } = 100;\n  public void Log(string text) { Debug.Log(text); }\n}'], // unity/first-script.md
    js: ['shop.js, from your server', 'shop.log(`the shop is open, you have ${shop.gold} gold`)'],
    install: 'Install it', command: 'git clone https://github.com/emindeniz99/pocketwasm\nnode pocketwasm/unity/stage.mjs MyGame/Packages/com.emindeniz99.pocketwasm', // unity/README.md
    need: 'For Unity 2022.3, or 6000.0 and later. You need Node 18 or later. Close Unity, and write the path of your project in place of MyGame.',
    go: ['Your first script, step by step', 'docs/first-script/'],
  },
  write: {
    who: 'If you want to try it now', title: 'Write a script here.', lead: 'The engine that runs in the game answers. Run it on a server too, and compare.',
    file: 'JavaScript', code: 'console.log(`${game.player} has level ${game.level}`)\ngame.level < 10 ? 50 : 100', run: 'Run', two: 'Run it on a server too',
    out: [['In your browser', 'Ada has level 7', '50'], ['On a server of Cloudflare', 'Ada has level 7', '50']], same: 'Equal, to the last letter and after the same 205,321 steps.', // ran on the live page on 2027-01-01
    stays: 'Nothing that you write leaves your browser, except when you press “Run it on a server too”.',
  },
  ask: {
    who: 'If you decide', title: 'Before you say yes', // README: the rules of the stores, what it costs
    list: [['Do the stores allow it?', 'As we read Apple’s rules, new events and rules for the same game are allowed, and another game is not. Google Play forbids downloaded machine code, not what runs in an interpreter.', 'We are no lawyers. Ask the stores before you build on it.', ['The rules of the stores', 'docs/app-stores/']],
      ['Can a script break my game?', 'It sees its own memory and the functions that you give it, nothing else. It has limits for time and memory. A script that never ends is an error, and the game goes on.', 'It has had no security check from outside yet.', ['A day for security', 'docs/security-check/']],
      ['What does it cost me?', '67 to 73 KB for the core. The engine for JavaScript adds 300 KB, the one for Lua 108. No money.', 'It interprets, so it is not for heavy work in each frame.', ['Sizes and speed', 'docs/sizes/']]],
  },
  fit: { title: 'Is it for you?', yesTitle: 'Yes', noTitle: 'Not yet, or no', yes: ['Offers, events, rules and small games that change after the release', 'iPhone, Android and the browser, with the same files'], no: ['Heavy work in each frame', 'A game that ships this week: there is no release, and no finished game uses it', 'A server or a PC that may make machine code: take Wasmtime'] },
  made: { title: 'Built with AI, led by Emin Deniz, and checked by 64,201 official tests.', text: 'Those are all the official tests of WebAssembly 3.0 for the binary format. The engine began on 25 December 2026. It ran on one Android phone, one iPad, for two minutes on an iPhone, and in browsers.' },
  more: { title: 'Read on', list: [['Your first script', 'in Unity, without a compiler', 'docs/first-script/'], ['Games made of scripts', 'change them while they play', 'docs/script-games/'], ['Windows from a server', 'new ones after the release', 'docs/windows/'], ['Which language', '19 of them, with sizes', 'docs/languages/'], ['A live game', 'a switch, 1 percent first, reports', 'docs/live-game/'], ['Roadmap', 'what comes next', 'docs/roadmap/']] },
  help: ['Need help?', 'Ask on GitHub Issues', repo + '/issues'],
  end: 'MIT licence. Nobody counts visitors here.',
};
