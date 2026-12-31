# TypeScript without Node

`typescript.wasm` takes the types out of a script, and an engine for JavaScript runs the rest. Each line and each column stays where it is, so an error in the game names the place in your file.

**It takes types away and checks none.** `const price: number = "ten"` becomes `const price         = "ten"` without a word. Your editor draws the red line, with [the files that Unity writes](../../docs/script-host.md#in-an-editor).

You need nothing of this folder. It is at work here:

| Where | What you do |
|---|---|
| Unity | put `shop.ts` into the project. It is a text like `shop.js.txt`, and the text is JavaScript |
| [tools/run](../run/README.md) | `run shop.ts buy sword` |
| [tools/live](../../unity/script-games.md#change-a-game-while-it-plays) | save `arena.ts`, and the running game gets it |
| [the page](../page/README.md) | choose *TypeScript* |

Events of [tools/scripts](../scripts/README.md) had TypeScript before, with the compiler of TypeScript, which checks them.

## What cannot be taken away

These make code of their own, and types do not. The message says what to write in their place:

| | Write |
|---|---|
| `enum Kind { sword }` | `const Kind = { sword: 1 }`, or `type Kind = "sword" \| "shield"` |
| `namespace Tools { ... }` with code in it | `const tools = { ... }` |
| `constructor(private name: string)` | the field in the class, and `this.name = name` |
| `<number>value` | `value as number` |
| `import`, `export` | nothing: a script is one file, and what stands at its top is there for all scripts of the engine. `import type` works, and `export {}` goes away |

## In your own program

`typescript.mjs` is for Node 18 or later and for browsers, [TypeScript.cs](TypeScript.cs) for C#:

```js
import fs from 'node:fs'
import { stripper } from './typescript.mjs'
const strip = stripper(fs.readFileSync('typescript.wasm'))
fs.writeFileSync('shop.js', strip(fs.readFileSync('shop.ts', 'utf8'), 'shop.ts'))
```

**On a phone** you need it only when players write TypeScript there. Otherwise let your server send JavaScript. The package has no class for it in the app. Copy `TypeScript.cs` into your game before the release, and send `typescript.wasm` as [any other module](../../docs/use.md#modules-from-a-server), 380 KB zipped. [What it costs a phone](../../docs/research/2026-12-31-types-that-know-old-apps.md).

## Where it comes from

It is [swc](https://swc.rs)'s own way to take types away, `swc_ts_fast_strip` 62.0.0, which Node has too. `src/lib.rs` puts a small interface around it and says in plain words what cannot go. `build.sh` makes the file, 987 KB, and [LICENSES.txt](LICENSES.txt) names each crate in it. All crates of `Cargo.lock` were older than a week on 2026-12-31.

`test/run.sh` compares what Node and PocketWasm make of `test/good.ts` and `test/wrong.txt`, and runs the result in QuickJS. `CHECK=1 build.sh` fails when the file does something else than its source.
