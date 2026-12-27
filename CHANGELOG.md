# Changes

What somebody who uses the engine notices, newest first. The form is that of [Keep a Changelog](https://keepachangelog.com/en/1.1.0/); the versions follow [Semantic Versioning](https://semver.org), and before 1.0.0 any version may change the names of C# types.

## Unreleased

There is no release yet. The first one will have:

- WebAssembly 3.0 without its text format and without threads, in safe C# 9. Each part has a define that takes it out.
- Limits for steps, memory, depth and the stack. A wrong or hostile module ends in a `WasmTrap`, which says where.
- Calls over many frames, C# functions whose result comes later, saved states, a tool that starts a module ahead, a loader for downloaded modules, signatures.
- Stacks: many calls of one module that go on by turns, for plugins that bring tasks, `async` or generators. One that waits for the game does not hold up the others.
- Programs with files over WASI 0.1, 0.2 and 0.3, and requests over `wasi:http` to servers that you allow.
- Components, behind a define, or as ordinary modules: one command converts and signs a component on the machine that publishes it. Any of them needs 20 KB in the app, async and streams with it, and nothing when the game knows its functions while it is built.
- An order for paused calls: no call comes in while another one of the store stands in the middle of its work, for a module of C has one heap. `Store.AnyOrder` takes it away.
- A Unity package with a component, an importer, a page of settings that says what each part weighs, and five samples.
- One class of the game for plugins in Rust, C, C++ and Go and for scripts in JavaScript, Lua and Python, with types for editors, behind a define. The same generator writes the calls of what a plugin offers to the game.
- A tool that changes modules with garbage collection, exceptions or SIMD into ones that an app without these parts runs, for plugins in Kotlin, Java, Dart, OCaml and MoonBit too, with a tick in the Unity package.
- C# for ready programs from npm: SQLite, HarfBuzz, Yoga, Rapier, Recast, zstd, Markdown. `Memory.Grow` gives a module more memory, which programs of Emscripten ask their host for.
- Events in TypeScript, with a panel for designers: windows made of parts, prices on their buttons, things in the scene, ads and reminders behind a touch, and signed orders that nobody on the way can change. Each event runs also on the smallest build of the engine, and a team can see what failed on phones and take an event back.
- Each template asks who gets the event: level, days since the first start, bought before or not, countries. The treasure is there once.
- A reward has the same name on each phone of a player, and each account has files of its own. [What your server has to do](tools/scripts/docs/your-server.md) is a page.
- One class that runs all events of a server at a time, with one window for the player and one set of limits.
- Tools beside the core: modules as C#, files for the languages that need something of their host, plugins of Extism.
- For WebGL games a tick that lets the browser's own engine run a module, 14 to 19 times as fast as the interpreter, within the same limits. In Chromium, WebKit and Firefox.
- In WebGL a module that makes C# throw away memory without end stops in a `Limit`, before the page is full.
