# Run one plugin or script

One command says what is in a file, calls a function and tells what happened. It is for the terminal: yours, or that of an AI agent.

```text
$ dotnet run -c Release --project tools/run -- plugin.wasm
wants: game.say(i32, i32) -> i32
has: memory, a memory
has: add(i32, i32) -> i32

$ dotnet run -c Release --project tools/run -- plugin.wasm add 2 3
calls: game.say(8, 21, which is the text "Hello from the plugin"), and gets 0
result: 5
cost: 29 steps, 66 KB of memory

$ dotnet run -c Release --project tools/run -- shop.js breaks Ada
error: script: shop.js:7:10: TypeError: cannot read property 'name' of null
    at breaks (shop.js:7:10)
```

| | |
|---|---|
| files | a module (`.wasm`), or a script in JavaScript, TypeScript or Lua as text (`.js`, `.ts`, `.lua`). TypeScript loses its types, and nobody checks them here: your editor does |
| functions of your game | are not here. A module that calls one gets 0, and the line `calls:` shows with what. A question, `has_gift()`, gets 0 too: the plugin goes [the way for an app without it](../../docs/compiled-plugins.md#one-plugin-for-apps-of-different-ages). A script needs a stand-in: `globalThis.game ??= { gold: 100 }` in front of it |
| programs with a `main` | the function is `_start`. What they print comes as `prints:` |
| `-steps 5`, `-memory 32` | the limits, in millions of steps and in MB. At first 100 and 64. The start of a script engine does not count |
| `-clock 1798747194082`, `-seed 7` | for a script: the time in milliseconds since 1970, and what luck begins with. With both, it does the same again |
| the end | 0: it went well. 1: the module or script failed, and `error:` says where. 2: the question was wrong, and `wrong:` says why |

The cost in steps is the same on each device. For time, measure on a phone.

[tools/where.mjs](../where.mjs) finds the line of the source for a place such as `wasm-function[3]:0x7f`.
