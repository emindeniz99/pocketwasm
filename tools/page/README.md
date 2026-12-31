# The page to try PocketWasm

A page on which visitors run a script or a plugin in PocketWasm, in their browser, without installing anything. It is a folder of plain files for any web server. The engine is the one of this repository, compiled to WebAssembly by .NET, in a worker. Nothing that a visitor writes leaves the browser.

You need Node 22 or newer, pnpm 12 and the SDK of .NET 10, in the root of the repository:

```sh
pnpm --dir tools/scripts install --frozen-lockfile         # once
pnpm --dir tools/scripts/panel install --frozen-lockfile   # once
node tools/page/build.mjs -o out/page
python3 -m http.server 8080 --bind 127.0.0.1 --directory out/page
```

Open `http://127.0.0.1:8080`. For a public page add `--aot`, which needs `dotnet workload install wasm-tools` once: the engine then runs [eight to nine times as fast](../scripts/README.md#the-panel).

| On the page | |
|---|---|
| A script | JavaScript or Lua, with what [tools/run](../run/README.md) says of it: the page calls the same program. An error is marked in its line. `engine/Game.cs` is the game that scripts see |
| Your plugin | a `.wasm` file, what it wants and has, and a call. A `.js` or `.lua` file that somebody drops opens as a script |
| A game | only with `--game FOLDER`, see below |
| Events for a game | [the event panel](../scripts/README.md#the-panel), in the folder `panel` |

- **An example** is a file in `examples`. Its first line is its name on the page.
- **A shared script** stands in the address behind the `#`, deflated. Browsers send that part to no server. Who opens such an address sees the script and presses *Run*.
- **Limits:** 20 million steps at first, which the visitor can change, and 64 MB. *Stop* ends a long run and starts the engine anew.
- **Licences** of all parts are in `licences.txt`. Leave it in the folder.

## A game beside it

`--game FOLDER` copies a WebGL build into the folder `game` and shows a tab for it, with an editor beside the frame. The folder needs two files:

- `index.html`, the game.
- `script.js`, the script with which the editor begins.

*Send to the game* gives the text to the frame, and the game answers nothing:

```js
addEventListener('message', (e) => {
  if (e.origin !== location.origin || e.data?.pocketwasm !== 'script') return
  run(e.data.text) // e.data.language is 'js'
})
```

## Test

`node tools/page/test.mjs out/page` opens the page in Chromium with [Playwright](https://playwright.dev): each example, stops, marked lines, shared addresses, plugins, the panel, the game's frame, a phone, and that nothing asks another address. A second folder behind it gets pictures. The numbers in [the report](../../docs/research/2026-12-31-a-page-to-try-it.md) come from there.

[How to publish it](../../docs/publish-page.md) on GitHub Pages.
