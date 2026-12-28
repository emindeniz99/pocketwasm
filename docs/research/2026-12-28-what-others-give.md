# What other platforms give a module, and what we leave out

2026-12-28. Asked: an app never gets a new engine, so is there something of the phone that has to be in it from the first day? What do Cloudflare Workers, Deno and Bun give? Can a module use several cores of the processor?

## Answers

1. **Nothing of WebAssembly 3.0 is missing.** What we lack is outside of it: threads that run at the same time in one module, sockets, and a few drafts.
2. **What only C# can reach has to be in the app.** A module gets the phone through functions of the game, and no server can bring those later.
3. **A sample with functions of the phone is worth it, a camera is not.** No tick and no part of the engine: a game that does not copy the file has 0 KB of it.
4. **No real threads.** Two plugins already run on two cores, each in a store of its own.

## The phone

| | For an event or an offer | Proposal of WASI | Our answer |
|---|---|---|---|
| language, battery, kind of network, open a link, copy a text, vibrate | yes | none | [Phone.cs](../../unity/Samples/JavaScript/Phone.cs), a file to copy. Unity has them in C# |
| a window to share, reminders, a rating, ads, a finer vibration | yes | none | interfaces of the host for events; the game puts its own packages behind them. On an iPhone they need code in Objective-C, and we write none |
| pictures, sounds, effects, windows, purchases, saves, requests | yes | `wasi:http` for the last | there: `UnityGame.cs` and `WasiHttp.cs` |
| a connection that stays open (WebSocket) | a live table of players | Sockets, phase 3 | the game hands on the one that it has, some ten lines. [Why no sockets](2026-12-26-wasi-beyond-files.md#sockets) |
| the graphics chip | no: the game draws | WebGPU, phase 2 | no |
| models of machine learning | rarely | wasi-nn, phase 2 | when somebody asks, with Unity's own |
| camera, microphone, place, Bluetooth | no | none | no. Each asks the player for a permission, and a game that ships the code has to explain it |
| USB, I2C, SPI, GPIO | no | phase 1 and 2 | no |

## Other platforms

From their documentation on this day.

| | Workers | Deno | Bun | This core |
|---|---|---|---|---|
| WASI | experimental, some calls | 0.1 as an experiment, 0.2 through `jco` | 0.1, not all of it | 0.1, 0.2, 0.3 |
| requests | `fetch` | with a permission for each server | `fetch` | only to servers of the game's list |
| sockets, WebSocket | yes | with a permission | yes | no |
| storage | KV, R2, D1 and more | files and KV | files, SQLite, S3 | files in one folder; SQLite runs as a module |
| threads in one module | no, one thread for each Worker | yes | the page does not say | no |
| limits | 128 MB, processor time | permissions | none | steps, bytes, requests, for each store |

## Threads

- **Who has them:** Chrome, Firefox, Safari, Node, Deno, Wasmtime, Wasmer, WasmEdge. Of the small interpreters Wasm3 has the atomic instructions only, wazero has a flag, and wasmi has neither.
- **WASI has no threads today.** Wasmtime 47 (2026-07-20) took `wasi-threads` out. What shall replace it, shared-everything threads, is in phase 1.
- **What we have:** the atomic instructions, waiting, and programs for threads that take turns on one ([atomics.md](../atomics.md)). Stores on different threads of C#: `test/AttackGuests` runs eight at once, `test/Sanitizers/together` looks for races.
- **What real ones would need:** a store that several threads run in, a memory that grows while others read it, and a check of each part that keeps something in the store. A browser has no threads for C# in a Unity game.
- **What they would bring:** heavy arithmetic in one plugin, on a phone with several fast cores perhaps two to three times as fast; nobody measured it. The game's own C# does the same work as machine code.

**No.** This one cannot come later without an update of the app, and that is known.

## Proposals that we do not have

Against the official table with its 51 lines: all of phase 5 that is not about JavaScript or the text format is there. Missing are custom descriptors (phase 3), multibyte array access, rounding variants, relaxed dead code (phase 2), half precision, flexible vectors and frozen values (phase 1). A tool can rewrite the first two into older instructions, as `tools/lower` does for objects. [features.md](../features.md) has a line for each.

## Sources

- [Table of features](https://webassembly.org/features/) and [its data](https://raw.githubusercontent.com/WebAssembly/website/main/features.json)
- [Proposals of WASI](https://github.com/WebAssembly/WASI/blob/main/docs/Proposals.md)
- Workers: [WebAssembly](https://developers.cloudflare.com/workers/runtime-apis/webassembly/), [APIs](https://developers.cloudflare.com/workers/runtime-apis/), [limits](https://developers.cloudflare.com/workers/platform/limits/)
- Deno: [WebAssembly](https://docs.deno.com/runtime/reference/wasm/), [permissions](https://docs.deno.com/runtime/fundamentals/security/)
- Bun: [what it has of Node](https://bun.sh/docs/runtime/nodejs-apis)
- [Wasmtime 47](https://newreleases.io/project/github/bytecodealliance/wasmtime/release/v47.0.0), [wasi-threads](https://github.com/WebAssembly/wasi-threads)
