// All words of the front page. In brackets: where the claim stands in the repository.
module.exports = {
  name: 'PocketWasm',
  menu: [['Events', '#events'], ['Games', '#games'], ['Code', '#code'], ['Docs', 'docs/'], ['GitHub', 'https://github.com/emindeniz99/pocketwasm']],
  jumps: [['Events', '#events'], ['Code', '#code']],
  top: {
    title: 'Change your game without an app update.',
    lead: 'PocketWasm is a free engine that runs small scripts inside your Unity game. Your server sends a new offer, event or rule, and the game that players already have shows it. On iPhone too.',
    go: ['See it work', 'events/'], second: ['Install in Unity', '#install'],
    note: 'Free, MIT licence. No release yet: you install from GitHub.',
    form: 'Pull the price', price: 'Price, in coins of the game', priceValue: 60, label: 'Title', titleValue: 'Winter is over',
    sent: 'What your server sends', json: '{"offers":{"new":{\n "title":"Winter is over",\n "picture":"tulip","count":3,\n "price":[[60]],"seconds":3600}, …', // tools/page/page/events.html
    size: '433 bytes, on the screen after 2 ms.', same: 'The app did not change.',   // both numbers come live from the page
    phone: 'The game shows the offer for 60 coins',
  },
  facts: [['A mistake stays small', 'A script that never ends is stopped, and the game goes on.'], ['67 to 73 KB in your app', 'The engine is smaller than one photo of your phone.'], ['8 languages', 'JavaScript, TypeScript, Lua, Python, Rust, C, Go and Kotlin.']], // README
  how: { title: 'How it works', steps: [['You write it', 'Fill in a form, or write a small script.'], ['Your server sends it', 'The game asks your server and gets a small file.'], ['The same app shows it', 'Players install nothing.']] },
  events: {
    who: 'If you plan events', title: 'Players get a new event, and you only fill in a form.', lead: 'These are real windows of the demo game. The app has been the same since its first day.',
    list: [['offer-120', 'An offer that runs out', 'You set price, picture and hours.'], ['days', 'Rewards for seven days', 'You say what each day gives.'], ['wheel', 'A lucky wheel', 'You set how often a prize comes.'], ['orchard', 'Another offer for others', 'A big spender sees this one.']],
    notes: [['Some players have an old app', 'When a new plugin needs a function that an old app does not have, that app keeps the version before.'], ['An event goes wrong', 'Turn its plugin off on your server. Games that are running hear of it when they look again, every five minutes.']], // docs/live-game.md
  },
  today: {
    title: 'Today, and with PocketWasm', rows: ['What can be new', 'When players have it', 'What you need'], short: ['New', 'When', 'Needs'],
    ways: [['An app update', 'Everything, also C# and large pictures', 'After the review, when each player updates', 'A build for each store'], ['Remote settings', 'Only numbers and texts that the app knows already', 'When the game asks your server', 'Each setting built into the app before'], ['PocketWasm', 'New rules too: offers, events, small games', 'When the game asks your server', 'The engine, and functions for scripts, in the app before']],
    note: 'They go together. What the app cannot do on its first day, no script can add later.',
  },
  games: {
    who: 'If you make games', title: 'Change a number, and the game changes while you play.', lead: 'Each of these five games is one script. Your gold, the monsters and the hero stay when you change a line.',
    file: 'arena.js', code: 'const RANGE = 45\nconst SHOTS_PER_SECOND = [[25]]', said: 'The game has your script.', was: 'It was 2.5 a moment ago.',
    list: [['board', 'A garden, in Lua'], ['towers', 'Towers, in JavaScript'], ['weather', 'Three in a row, in Lua'], ['quiz', 'Questions, in JavaScript']], go: ['Play all five', 'game/'],
  },
  code: {
    who: 'If you write the C#', title: 'Scripts get one class of your game, and nothing else.', lead: 'You mark it with [Guest]. Scripts see its public members, and not the rest of your game.',
    code: '// In your game, in C#\n[Guest("shop")]\npublic sealed partial class ShopGame\n{\n  public int Gold { get; private set; } = 100;\n  public void Log(string text) { Debug.Log(text); }\n}\n\n// From your server, in JavaScript\nshop.log(`the shop is open, you have ${shop.gold} gold`)', // unity/first-script.md
    need: 'For Unity 2022.3, or 6000.0 and later.', go: ['Your first script, step by step', 'docs/first-script/'],
    install: 'Install it', command: 'git clone https://github.com/emindeniz99/pocketwasm\nnode pocketwasm/unity/stage.mjs MyGame/Packages/com.emindeniz99.pocketwasm', // unity/README.md
    close: 'You need Node 18 or later. Close Unity, and write the path of your project in place of MyGame.',
  },
  write: {
    who: 'If you want to try it now', title: 'Write a script here.', lead: 'The engine that runs in the game answers. Run it on a server too, and compare.',
    code: 'console.log(`${game.player} has level ${game.level}`)\ngame.level < 10 ? 50 : 100', run: 'Run', two: 'Run it on a server too',
    out: [['In your browser', 'Ada has level 7', '50'], ['On a server of Cloudflare', 'Ada has level 7', '50']], same: 'Equal, to the last letter and after the same 205,321 steps.', // ran on the live page on 2027-01-01
    stays: 'Nothing that you write leaves your browser, except when you press “Run it on a server too”.',
  },
  ask: {
    title: 'Before you say yes', // README: the rules of the stores, what it costs
    list: [['Do the stores allow it?', 'As we read Apple’s rules, new events and rules for the same game are allowed, and another game is not. Google Play forbids downloaded machine code, not what runs in an interpreter.', 'We are no lawyers. Ask the stores before you build on it.', ['The rules of the stores', 'docs/app-stores/']],
      ['Can a script break my game?', 'It sees its own memory and the functions that you give it, nothing else. It has limits for time and memory. A script that never ends is an error, and the game goes on.', 'It has had no security check from outside yet.', ['A day for security', 'docs/security-check/']],
      ['What does it cost me?', '67 to 73 KB for the core. The engine for JavaScript adds 300 KB, the one for Lua 108. No money.', 'It interprets, so it is not for heavy work in each frame.', ['Sizes and speed', 'docs/sizes/']]],
  },
  fit: { title: 'Is it for you?', yes: ['Offers, events, rules and small games that change after the release', 'iPhone, Android and the browser, with the same files'], no: ['Heavy work in each frame', 'A game that ships this week: there is no release, and no finished game uses it', 'A server or a PC that may make machine code: take Wasmtime'] },
  made: { title: 'Built with AI, led by Emin Deniz, and checked by 64,201 official tests.', text: 'Those are all the official tests of WebAssembly 3.0 for the binary format. The engine began on 25 December 2026. It ran on one Android phone, one iPad, for two minutes on an iPhone, and in browsers.' },
  more: { title: 'Read on', list: [['Your first script', 'docs/first-script/'], ['Games made of scripts', 'docs/script-games/'], ['Windows from a server', 'docs/windows/'], ['Which language', 'docs/languages/'], ['A live game', 'docs/live-game/'], ['Roadmap', 'docs/roadmap/']] },
  help: ['Need help?', 'Ask on GitHub Issues', 'https://github.com/emindeniz99/pocketwasm/issues'],
  end: 'MIT licence',
};
