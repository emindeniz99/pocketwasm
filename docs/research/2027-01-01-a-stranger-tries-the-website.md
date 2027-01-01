# A stranger tries the website for an evening

On 2027-01-01 an AI agent played a Unity developer who knows nothing of WebAssembly. It had the website, the public repository and no Unity. This is its report as it came. What we do about each point is not decided.

## Decision
I would not put it into my live game today, but I would try it in a prototype and I would show a friend the game where you change a line while you play. The one thing that keeps me from using it: it was begun a week ago (25 December 2026), has no release, no finished game, no store review and no outside security look. Right behind that: I could not tell which of its ways of writing an event is meant for me.

## Where I was stuck or wrong, worst first
Minutes are mine as a fast AI agent; a person would need several times longer.

1. **Too new to trust** (home page, /docs/security-check/, /docs/roadmap/; 3 min, read only)
   - Sentences: "The engine began on 25 December 2026. It ran on one Android phone, one iPad, for two minutes on an iPhone, and in browsers." "AI agents wrote it, only AI agents attacked it." "The repairs of the security review of 2027-01-01... Then the whole review is published here."
   - Expected: a release and some games using it. Got: none, 0 stars, and a review from today whose findings I cannot read yet.
2. **Three ways to write an event, and they do not connect** (home page, /docs/idea-to-phone/, /docs/first-script/; 6 min)
   - The front page shows `event.js` with `garden.coins`, `onEvent`, `onWindow`.
   - The event guide teaches TypeScript with `import { coins } from "game"`, compiled by a panel into a .wasm file.
   - "Your first script" uses `[Guest("shop")]` and plain JavaScript text.
   - Expected: one road from "try it on the website" to "in my game". Got: my panel event and my .NET script share no code. For my own game the event guide also asks me to copy about a dozen C# files by hand from three folders (read, not tried).
3. **The endless loop can freeze for much longer than the front page suggests** (home page, /docs/first-script/; 4 min, measured)
   - Front page: "In our sample an endless loop is stopped after 12 ms". Guide: "A script that never ends stops at Million Steps of the component, 500 at first."
   - My loop in the guide's .NET program, on a busy PC: 5 million steps 29 ms, 50 million 139 ms, 500 million 1.6 s (8.0 s in my first Debug run).
   - So with the Unity default I expect seconds of frozen game, more on a cheap phone (not measured). The guide does say "Set it to what a frame can bear", but gives no number to use.
4. **Taking an event back depends on which way I chose** (home page, /docs/programmer/, /docs/after-release/, /docs/first-script/; 4 min)
   - Front page: "Turn its plugin off on your server."
   - Events run by `UnityEvents`: put `{"stop":true}` into `all.json`. The panel saves `weekend.json` and never an `all.json`; a command on a computer (`gather.mjs`) makes it.
   - Scripts as text: "Such a script has no switch... that is C# that no download brings later." This is the simplest way, and it has no off button unless I think of it before the release.
   - Panel "Take an event back" works in one click, but the file box it needs is labelled "With a key:" and I had no key.
5. **The size is not what I read first** (home page, /docs/sizes/; 2 min, read)
   - Front page: "67 to 73 KB... That is what the core adds to the download of your game." "426 bytes".
   - Sizes page: the Unity package is 251 KB (Full) or 181 KB (Tiny), "UnityWebRequest" adds 550 to 620 KB to an APK if the game does not have it, JavaScript adds 300 KB.
   - My own 20-line event became 79,579 bytes (about 31 KB zipped).
6. **My task was not on offer without code** (/events/, panel; 5 min)
   - "Players with little money pay less": the front page slider does exactly this. The Events page form only knows "A new player / A big spender". The panel's offer template filters by level, days, "bought before" and country, not by coins. A designer cannot do it; I had to write TypeScript.
   - The Events page lets me edit the script but gives no button to download it.
7. **The panel let odd things through** (panel built from `tools/scripts`; 3 min)
   - My own script still had the sample's "Settings for start" box (`minutes`, `discount`, `minimumLevel`), with no remark.
   - It saved with Begins and Ends empty, so my "weekend" offer never ends.
   - `weekend.json` says `"game": "com.example.sample"`, and nothing asked me for my game's name.
8. **"Four commands and a minute"** (/docs/idea-to-phone/, /docs/events-tools/; 3 min)
   - The third command took 2 min 36 s, with packages already cached.
   - It needs Node 22, pnpm 12 (I had 10), .NET 10 and Python. A designer needs a programmer to host it. All four commands did work first time.
9. **Stores** (/docs/app-stores/; 1 min, read)
   - "we are no lawyers, and no game with this engine has been through a review." Honest, but it leaves the question I care most about to me. The front page says "On iPhone too".
10. **Small: the code editor on the Games page at phone width** (/game/): line numbers do not line up with wrapped lines, and some almost overlap.

## Words I did not understand
Module, plugin, guest, host, glue, core, "store" (I thought of the App Store; it means something in the engine), component, WASI, fuel and steps, panel, order and serial, signed, JZ, scriptc, ScriptHost, IL2CPP stripping "Minimal/High", Full/Tiny/Lean, Extism, channel. The guides index has about 80 pages, which is a lot to face in one evening.

## What was good
- The front page says in ten seconds what it is and for whom.
- The online editor and games are convincing: errors name the line, and the endless-loop button stops the loop while the game plays on.
- `check.mjs` passed my event first time, and caught it when I put a wrong price into the test ("WRONG poor pays 60, step 3: should call pay(70) and calls pay(60)").
- The panel preview has a "Coins" field, so I saw "50 gems for 60 coins" for a poor player.
- The .NET guide with my own script worked first time, in seconds.
- `stage.mjs` wrote the Unity package in 2 seconds.
- The pages often say what was not tried. Free, MIT licence.

## What I tried, read, and did not try
- **Tried:** website on phone and computer size in a real browser; online editor (run, endless loop, memory, mistake); Games endless loop; cloning; building and using the panel; my own TypeScript event with tests, check, save and take back; `gather.mjs`; `stage.mjs` into an empty folder; my own script and loop in .NET.
- **Only read:** Unity steps after the package, app sizes, store rules, security page, costs, live-game kit, "my reward is gone".
- **Did not try:** the Unity editor (needed to open the project, tick the setting, run a sample, build for a phone, and measure size and freeze time), any phone, WebGL, Lua, Python, Rust or C plugins, signing, `approve.mjs`, a real server upload, server-side reward checks, "Run it on a server too", the AI tools.

## Files
