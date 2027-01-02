# The pages to try PocketWasm

Pages of [the website](../../site/README.md) on which visitors run a script or a plugin in PocketWasm, in their browser, without installing anything. Here is what runs on them, and Astro writes the pages from `site/src/pages`. The engine is the one of this repository, compiled to WebAssembly by .NET, in a worker. Nothing that a visitor writes leaves the browser.

You need Node 22 or newer, pnpm 12 and the SDK of .NET 10, in the root of the repository:

```sh
pnpm --dir tools/scripts install --frozen-lockfile         # once
pnpm --dir tools/scripts/panel install --frozen-lockfile   # once
pnpm --dir tools/page install --frozen-lockfile            # once
pnpm --dir site install --frozen-lockfile                  # once
node site/build.mjs -o out/site/pocketwasm
python3 -m http.server 8080 --bind 127.0.0.1 --directory out/site
```

Open `http://127.0.0.1:8080/pocketwasm/play/`. For a public page add `--aot`, which needs `dotnet workload install wasm-tools` once: the engine then runs [eight to nine times as fast](../scripts/README.md#the-panel).

| In the website | |
|---|---|
| A script | TypeScript, JavaScript or Lua, with what [tools/run](../run/README.md) says of it: the page calls the same program. An error is marked in its line. `engine/Game.cs` is the game that scripts see |
| Your plugin | a `.wasm` file, what it wants and has, and a call. A `.js`, `.ts` or `.lua` file that somebody drops opens as a script |
| Games made of scripts | only with `--game FOLDER`, see below |
| Change a game that is in the store | only with `--game FOLDER`, [see below](#change-a-game-that-is-in-the-store) |
| Events for a game | [the event panel](../scripts/README.md#the-panel), in the folder `panel` |

- **An example** is a file in `examples`. Its first line is its name on the page.
- **A shared script** stands in the address behind the `#`, deflated. Browsers send that part to no server. Who opens such an address sees the script and presses *Run*.
- **Limits:** 20 million steps at first, which the visitor can change, and 64 MB. *Stop* ends a long run and starts the engine anew.
- **Licences** of all parts are in `licences.txt`. Leave it in the folder.

**The look:** the head, the sky, the hill and the foot of each page come from `site/src/head.mjs` and `site/src/band.mjs`, and colours and letters from `site/public/look`. `site/src/parts/Tool.astro` puts them around a tool.

## The editor

The page with scripts and the games have the same one, `page/writer.js`. The build puts all of it into the folder `editor`.

| | JavaScript | TypeScript | Lua |
|---|---|---|---|
| Suggestions with descriptions, and what a call wants | from TypeScript | from TypeScript | by name: it knows no types, so nothing for your own tables |
| Marked while somebody writes | nothing | wrong types and broken lines | nothing |
| Marked by the engine | the line of an error | the same | the same |

- **What scripts can use** comes from the files that Unity writes for guests, `stage.d.ts` and `stage.d.lua`. `types` makes them here without Unity, from the same C#.
- **TypeScript runs without its types.** Each letter stays in its place, so the engine names the right line. A script with a wrong type runs all the same, one with a broken line does not. What is more than types, such as `enum`, is marked and does not run.
- **The switch *Editor of VS Code*** loads [Monaco](https://github.com/microsoft/monaco-editor). It proposes and marks the same, and the browser remembers the choice. It is there on phones too.
- **What loads when,** zipped: some 170 KB with the page, 1.1 MB with the first letter that somebody writes in JavaScript or TypeScript, and 1.3 MB with the switch. All of it is from this folder. The front page of the website runs TypeScript without that: `engine.js` takes the types away with [typescript.wasm](../typescript/README.md), 380 KB, and checks none.

## The same on a server

`--server https://ADDRESS` gives the page a button more, *Run it on a server too*. It sends the script to [the Worker](../../samples/server/worker/README.md) at that address, runs it in the browser with the same limits, clock and seed, and shows both beside each other: equal or not, line by line, and the time of each. The page may ask this address and no other. **Without the option nothing of it is in the page.** All of it is in `page/server.js`, and [the test of the server](../server/README.md#test-it) presses the button. [How to publish the server](../../docs/publish-server.md).

## Games made of scripts

`--game FOLDER` copies a WebGL build into the folder `game`, and the page has a link to its `index.html`. The build of the sample [Script games](../../unity/script-games.md#on-a-web-page) has a page of its own: small games, each with its script beside it.

**Of that build the website takes the folder `Build` alone.** The page around the games, `site/src/pages/game.astro`, its script `WebPage~/page.js`, the games and the editor are those in the repository now. Only a change of C# needs a new one. `games/arena.ts.txt` is the arena with types; a test says when it is no longer the same game as `arena.js`.

*Share* works as on the page with scripts. A script that somebody shared is shown, and the game plays its own until the visitor presses *Play it*.

**The whole screen.** A button beside each game gives it all of the screen, `page/full.js`. Safari on an iPhone has that for videos alone, so there the game fills the window. A bar with *Close* stands beside the game and never over it.

**The home screen of a phone** gets the game that is open, and it begins from there without the bar of the browser. Each game has a file `game/app/NAME.webmanifest`, and `games.js` names that of the open one. **Safari on an iPhone gets none:** it asks for the first manifest that it sees and for no other, so every game came there as the first one. It takes the title and the address that the page says, which change with the game. One line below the game says how. Nothing asks for it. `game/?game=board.lua` begins with that game.

## Change a game that is in the store

The page `events/`: a form, what goes to the players, and a small game in which the windows appear, the sample [Event demo](../../unity/windows.md#a-small-game-that-does-it). A visitor pulls a price, and the window follows.

**What goes to the game is a script,** the text that the page shows, letter for letter. The form writes its first lines, plain constants for the offers, the rewards and the wheel, and below them stands the script of the sample: `page/wire.js`. The sample itself sends the values as data beside its script, and the page has these under *Change the script yourself*. [Who it is for, and what they see when](../../docs/research/2026-12-31-a-demo-of-events.md).

- **One build of Unity has the games and this.** `unity/make.sh` writes the project for it, and `unity/DemoPage.cs` looks at the address of the page to see which of the two begins. A visitor of both loads it once.
- **The game alone** is in `events/game/`, for a page that holds it in a frame and talks to it. The front page of the website does.
- **The script, the values and the pictures** are those of the sample in the repository now. Only a change of C# needs a new build.
- **To try it without Unity:** `node tools/page/test-events.mjs out/site/pocketwasm serve` prints an address. The C# of the sample then runs in .NET on a stand-in for Unity, and the page shows what that draws, ten times a second.

## Test

`node tools/page/test.mjs out/site/pocketwasm` opens the pages in Chromium with [Playwright](https://playwright.dev): each example, stops, marked lines, shared addresses, plugins, the panel, both editors in all three languages, a phone with its keyboard, and that nothing asks another address. The games are played twice: with one that only answers, and with those from Unity when the folder has them. A second folder behind it gets pictures. The numbers in [the report](../../docs/research/2026-12-31-a-page-to-try-it.md) come from there.

`node tools/page/test-events.mjs out/site/pocketwasm` plays [the page with the event demo](#change-a-game-that-is-in-the-store) in the same way: each of its parts, a phone with its keyboard, scripts that fail, and the build from Unity when the folder has one with the demo.

[How to publish it](../../docs/publish-page.md) on GitHub Pages.
