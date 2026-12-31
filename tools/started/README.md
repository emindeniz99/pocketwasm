# tools/started: a module that has started already

A script engine with a library of your game has much to do before its first script. This tool does it once, on your computer, and writes a module that stands where the start ended. The game downloads that file as any other, and begins at once.

| QuickJS of npm with a library of 52 KB, IL2CPP on x64 | |
|---|---:|
| starts and reads the library | 160 ms |
| the started module: read and begin | 5 ms |

It adds nothing to the app. [All numbers, and the other ways](../../docs/research/2026-12-26-started-by-a-tool.md).

## Use it

You need Node 22, and once cargo with the target `wasm32-unknown-unknown`:

```sh
tools/started/build.sh out
```

For a module with functions of its own that do the start:

```sh
node out/start.mjs plugin.wasm -o started.wasm --call prepare
```

The tool calls `_initialize` when the module has it, then each function that you name with `--call`. It ends with an error when that takes more than 60 seconds; `--seconds` says another number. The new module has everything but `_initialize`.

For [scripts](../../docs/scripts.md), with QuickJS or Lua of [plugins/guests/engines](../../plugins/guests/engines) and a library of your own:

```sh
node out/start.mjs quickjs.wasm -o started.wasm --with out/scripts.mjs -- game.start library.js
```

`game.start` tells the engine what your classes with `[Guest]` have. Your C# writes it, in a test or in the editor of Unity, with the same objects in the same order as the game gives them:

```csharp
File.WriteAllBytes("game.start", new ScriptHost().Add(game).Beginning());
```

The library may use the game in its functions, and not while it loads. In the game nothing changes: `Start` and `StartFor` of `ScriptHost` see that the engine has started. It has no `_initialize` any more.

```csharp
var scripts = new ScriptHost().Add(game);
scripts.Start(new Instance(started, scripts.AddTo(new Imports())));
```

Run the tool again when your classes have other members. `Start` ends in a `WasmTrap` when you forgot it, before a script calls the wrong one. The tool prints a word for these members, such as `members-1a2b3c4d`, with which [the kit for a live game](../../docs/live-game.md#all-your-scripts-as-one-plugin) keeps the file from other apps. [What it saves with many scripts](../../docs/script-host.md#many-scripts-in-a-file-that-has-started)

For another start write a file for `--with`. `imports` gives functions to the module, `begin` does the start, and what stands behind `--` comes as a list:

```js
export const imports = instance => ({ game: { version: () => 3 } })
export function begin(instance, words) { instance.exports.load(Number(words[0])) }
```

A function that the module asks for and nobody gave ends the start with its name, and only when it is called.

## What to know

- **The same start makes the same file.** The clock stands at 0 and random bytes are 0, so what the module drew at its start is the same for all players. Give scripts a function of the game: `Math.random = () => game.chance()`. A program that makes a key or a password must not be started this way.
- **The file has all of the memory.** Put no secrets into the start.
- **It is larger:** 312 KB in place of 261 with a library of 5 KB, with Brotli, and 394 KB with 52 KB. The memory of the start is in it, and stays in the memory of the phone beside the one that runs: 1.2 MB more with the library of 52 KB.
- **A new library is a new file**, all of it. Keep in the start what changes seldom, and load the rest as a script.
- **Functions as C#** ([tools/to-csharp](../to-csharp/README.md)) belong to one file. Translate the started one.
- **What the start prints** comes out on your computer.

## What it refuses

It is made of [Wizer](https://github.com/bytecodealliance/wasmtime/tree/main/crates/wizer), which saves memories and globals, and nothing else. So it refuses each module that could change something else, with a sentence that says what:

| It has | Who makes that |
|---|---|
| a memory, table, global or tag from outside | programs that share their memory, bindings of Rust for browsers |
| instructions that change a table, or `data.drop` | plugins that load others, C for threads |
| garbage collection, references that change | Kotlin, Dart, Java, OCaml, Scala |

Of 213 published modules it takes 122. For the others, and for a start that needs the player's device, there is [SavedStart](../../docs/research/2026-12-25-saved-start.md).

`test/run.sh` runs all of this, and compares each program with one that started by itself.
