# A page to try PocketWasm in the browser

2026-12-31. [tools/page](../../tools/page/README.md) makes a folder in which a visitor runs scripts and plugins without installing anything. This page says how large and how fast it is, and what was not tried.

## Numbers

Chromium on Linux x64 with 4 cores, a server on the same machine, no cache. **Other work ran at the same time, with a load of 4 to 8,** so the times are upper ends and not a comparison with other pages.

| | usual | `--aot` |
|---|---:|---:|
| the folder, of it the event panel | 27.2 MB | 36.9 MB |
| a first visit until a script can run, zipped with gzip | 1.7 MB | 3.1 MB |
| the same without zip | 4.6 MB | 9.3 MB |
| from the address to the first result | 1.0 s | 0.6 to 1.2 s |
| the example with a price, five runs | 188 to 507 ms | 22 to 91 ms |
| an endless loop until 20 million steps are over | 804 to 928 ms | 75 to 118 ms |

The first result comes from [test.mjs](../../tools/page/test.mjs), the runs from [speed.mjs](2026-12-31-a-page-to-try-it/speed.mjs). Each run starts a new script engine, so a price costs more time than in a game that starts it once.

**For the public page `--aot`:** 1.4 MB more once, and each run takes a fifth to a tenth of the time. A phone, which is slower than this machine, gains most from it.

## How it is made

- **The page calls [tools/run](../../tools/run/README.md)** with its files in the memory of the browser, and shows its lines. So page and terminal say the same. `tools/run` wrote `System.Object[]` for a list that a script gave. It now writes the list.
- **The parts of [the event panel](../../tools/scripts/README.md#the-panel)** are shared: its editor, its worker, the build of the engine and the list of licences.
- **A script never meets the browser's own engine.** It runs in QuickJS or Lua inside PocketWasm, in a worker. So the frame without rights is not needed, in which the panel runs scripts to compare. The Content Security Policy is that of the panel.
- **A shared script does not run by itself.** The visitor reads it and presses *Run*.

## What the test found

- A broken address on a first visit lost its message, for the first example took its place. Repaired.
- The test for "the result is in sight on a phone" passed without the line that does it, because the mark in the editor had moved the page already. It takes an example without a mark now, and fails without the line.
- A picture from another address, planted into the page, was noticed.

## Not tried

- **A real phone.** Chromium with the width and the touch of a phone was tried, no iPhone and no Android phone.
- **Firefox and WebKit.** `BROWSER=firefox` is there in the test, and the browsers were not on this machine.
- **The games from Unity.** The page links to them, and the test has a small page in their place.

## Later the same day: on GitHub Pages

The workflow ran without a change, in four minutes. **Pages does zip `.wasm` files,** so a first visit loads 3.1 MB. From a machine in a data centre the engine was ready after 0.5 to 1.4 s, and a game after 1.2 to 1.7 s more, in Chromium with the size of a computer and of a phone. No error, and nothing asked another address.
