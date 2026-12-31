# Changes

What somebody who uses the engine notices, newest first. The form is that of [Keep a Changelog](https://keepachangelog.com/en/1.1.0/); the versions follow [Semantic Versioning](https://semver.org). **Before 1.0.0 each version may break your C#:** 0.2.0 can have other names than 0.1.0. This page then says what you have to change. [What does not break](docs/new-version.md#what-a-version-may-change).

## Unreleased

There is no release yet. The first one will have:

- WebAssembly 3.0 without its text format and without threads, in safe C# 9. Each part has a define that takes it out.
- Limits for steps, memory, depth and the stack. A wrong or hostile module ends in a `WasmTrap`, which says where. So does a call for which the device has no memory, and its store works on.
- A `Module` keeps the code of its functions for its next instance, so an event that starts again takes a third of the time. `script.WarmUp()` makes that code ahead, also on another thread. In Unity all copies of an asset share one: `file.Module`.
- Calls over many frames, C# functions whose result comes later, saved states, a tool that starts a module ahead, a loader for downloaded modules, signatures.
- `Services`: files, time and streams for programs. Its file system is a module, `files.wasm`, that you give to `Services.Files`. `Flush` puts on the disk what a program wrote and did not close; call it when the game goes to the background. One `Services` for a folder and one thread at a time: a second one gets an exception. `Services.End` says that a program with `Begin` ended. A program without files needs no `files.wasm`, and the tick *Files for programs* takes the files out.
- `plugins/files/RealFolder.cs` gives your own programs a real folder.
- Folders from before 2026-12-26 are not read.
- A state comes back whole or changes nothing. A module that shares a memory, a table or a changing global with another module has none, and a saved start that does not fit today begins from the front.
- States that `Save` made before 2026-12-27 are not read: `Restore` and `FromState` say that the state is not one of this module. A saved start is made anew by itself.
- The script engines are in the package, `Engines/quickjs.wasm` and `Engines/lua.wasm`, and the sample JavaScript has none of its own any more: pull that one onto *Engine* in a scene from before. The ticks *Fast JavaScript* and *Fast Lua* of some days in December are gone: [why](docs/research/2026-12-27-fast-scripts-with-one-tick.md). A project that has their symbols can delete them.
- C# that `tools/to-csharp` writes counts two instructions as one step, as the interpreter does. In Unity's editor and on Mono its `Attach` gives false: an endless recursion ended the editor there.
- *Million Steps Per Frame* of the Unity component is gone. *Milliseconds Per Frame*, 2 at first, limits the function of each frame too, so that a cheap phone draws its frames as well. 0 runs each call to its end in one frame.
- [tools/run](tools/run/README.md) runs one function of a plugin or a script in the terminal and says what it called, what came out and where it failed. [A page](docs/for-agents.md) tells an AI agent how to work with the engine.
- [A page](tools/page/README.md) on which anybody tries a script or a plugin in the browser, with the event panel in the same folder. `tools/run` also writes lists and objects that a script gives.
- `Save()` asks for the room of the state once. It took up to five times as much before: 83 MB for a state of 17.
- `Seed` and `Clock` of `ScriptHost`, and `Seed` of the scripts of events: with the same two, the same calls and the same answers a script does the same again. [So a server can check what a player did](docs/script-host.md#run-it-again-on-a-server).
- `Begin` of the Unity component runs a call over many frames and gives the result to a function. No coroutine is needed, which Unity would end with its object.
- An engine for scripts starts without a long frame: `scripts.StartFor(engine, 2, library)` goes on for 2 milliseconds and says whether it is done. In Unity set *Start Milliseconds Per Frame* of the component, which spreads the start over frames and reads the file on another thread, and `StartStep`. [Without a stutter](unity/first-script.md#without-a-stutter). `SavedStart` has `Preload`, `Restore` and `Save` for the same.
- A *Start Function* that calls `Load()` no longer takes the place of the module that this starts.
- *Started* of the Unity component also comes to who listens too late, in a `Start` of the game. An exception in the function for the end of a call holds up nothing else.
- `Load()` of the Unity component starts it from the front, also after an error. A download ends with its object, keeps to its limit while the object is off, and is asked for again when the app comes back to the front.
- The message of a `ScriptError` begins with the place in the script, in JavaScript too: `shop:2:8: TypeError: not a function`. Code that compares the whole message has to look for its end.
- [A live game](docs/live-game.md): what can go wrong, check lists, and a kit to copy for plugins. A switch on your server turns one or all off, a new version goes to 1, 10 and 100 percent, a version that fails twice is left alone, and reports come home. An app that lacks what a new plugin wants keeps the version before, without a download and without a report: `publish.mjs` reads out of the file what it wants. `Imports.CanImport` tells whether a function is there. A report has the last calls of the plugin into the game, without texts and large numbers. `Imports.Each` puts a function of yours around each one that a module gets.
- After a script was stopped and the engine went back to `Checkpoint()`, an answer that a script had already does not come again: the script gets an error in its place, once. It gave its reward twice before. [What a stop takes back](docs/script-host.md#what-a-stop-takes-back).
- A script engine from a server whose functions have other types is a `WasmTrap` of `Start` or `StartRestored`. Scripts that hold too many objects, and each script after a stop without `Checkpoint()`, are a `ScriptError`, no `InvalidOperationException`. [Whose fault it is](docs/script-host.md#whose-fault-it-is).
- C# that `tools/to-csharp` wrote before has to be written anew: the compiler says so. It is for the file with the same SHA-512 now, because a plain sum can be forged. Modules whose objects `tools/lower` translated stay interpreted: as C# they lost objects.
- Modules that `tools/lower` translated: a hostile one gets no object of C# that the game did not give it. A result of `Pending.Done` stays until the call that waits takes it, also in *Full*. Tail calls in a circle keep their objects when the call stands still; a file that the tool made before is right too. A collection costs about as many steps as it takes time. The tool makes the same file each time.
- A new project gets *Tiny*. *Tiny* has all that a game can miss only after its release: files for programs, modules that `tools/lower` translated, and the place of an error. [What a server can bring later, part by part](unity/settings.md#what-a-server-can-bring-later). *Full* runs translated modules too; `WASM_NO_LOWERED` takes them out.
- The Unity component gives each module what a program wants of any game: the Console, the time, random bytes and stacks.
- A plugin asks a server by itself over `wasi:http`, and only the servers that the game lists: *Servers* of the Unity component, or `HttpRules.Hosts`. It is in the package now, with a tick of its own, *Requests of modules*. An empty or odd line in the list allows nothing, and the editor names it. A request that the plugin gave up is stopped and counts until it ended: a network of your own sets `WasiRequest.Stop`.
- A function that an app does not have answers with -52 for the modules `app` and `http`, and for your own with `Imports.AddUnknown`. A plugin of a later day can try and take another way. [What stays for the life of an app](docs/doors.md).
- `Module.Parts` says what an app can run, and `tools/lower -for` makes the file for it: what the app runs stays, and *Full* gets a program for threads as an ordinary module.
- `plugins/languages/alone` puts WASI and what Java, Dart, MoonBit and OCaml want of their host into a plugin. The game needs no C# for the language.
- A program that opens files needs the tick *Files for programs* in Unity. The component says in a development build when a program ended and wanted a file. [A script that gives it a folder](unity/settings.md#files-of-a-program).
- The errors of the component say the address, the memory that a module wants, and in a development build which functions it has and that a kept version runs ([ten mistakes, played](docs/research/2026-12-27-why-did-it-not-start.md)).
- [Your first script in Unity](unity/first-script.md): a class of your game in JavaScript, Lua or Python, without a compiler. It needs one tick in a new project.
- The engines for scripts need no part of the core: no WASI for JavaScript and Python, no *Exceptions* for Lua. `scripts.AddTo(new Imports())` is all that they ask for, and `new Wasi()` around it does no harm. `Checkpoint()` works without *Saved states*. An engine from before asks for what it asked before; take the new files.
- [One line in a function of your game](docs/repairs.md), and a script or a plugin can answer for it in an app that is in the store. When it fails, the code of the app runs.
- `dotnet run -c Release --project samples/try` shows a plugin, a script and an event in a minute, with what each costs.
- QuickJS and Lua for `ScriptHost` lie ready in the repository, so nobody needs Linux to begin. QuickJS runs scripts in half the time that the file of npm needs. Each has a profile beside it: one command makes C# of its busy functions, and scripts then call the game two to five times as fast.
- [The open door](docs/open-door.md), a file to copy: plugins and scripts of your own team find the classes of the game by their names and use their public members, also years after the release. With a second file they also wait, hear events of C#, and reach private members and Unity itself.
- A page for [a new version of a plugin or script](docs/new-version.md) while the old one is in use.
- A bad version of a module can be taken back: the version before stays on the device and runs when the new one does not start, also when it ended the game itself. When none of them starts, as after an update of the app, the component asks the server.
- Stacks: many calls of one module that go on by turns, for plugins that bring tasks, `async` or generators. One that waits for the game does not hold up the others.
- Programs with files over WASI 0.1, 0.2 and 0.3, and requests over `wasi:http` to servers that you allow.
- Components, behind a define, or as ordinary modules: one command converts and signs a component on the machine that publishes it, with Node alone. Any of them needs 20 KB in the app, async and streams with it, and nothing when the game knows its functions while it is built, or runs a program: also for async functions and WASI 0.3.
- Stores that call each other through the game share the limits of one call: the depth on the thread, and the steps. A frame takes no longer than its first call may, however many plugins ask each other.
- An order for paused calls: no call comes in while another one of the store stands in the middle of its work, for a module of C has one heap. `Store.AnyOrder` takes it away.
- A Unity package with a component, an importer, a page of settings that says what each part weighs, and five samples.
- One class of the game for plugins in Rust, C, C++, Go and Kotlin and for scripts in JavaScript, Lua and Python, with types for editors, behind a define. The same generator writes the calls of what a plugin offers to the game.
- A plugin that asks for the same object of the game again and again holds it once, whoever forgets to let go of it. Unity's Console names the class and the member when a plugin holds a tenth of what it may. An exception that a plugin in Kotlin does not catch arrives in C# with its words.
- A compiled plugin that was made before a struct or an enum of the game changed does not start any more, and the error names what changed. Before, it took the price for the count.
- A hero that Unity has destroyed is null for scripts and plugins, as in C#, and a guest that still has it hears that the game has destroyed it.
- A saved state of a script engine knows the classes of the game: after an update of the app with other members, `SavedStart` starts anew by itself. A whole number of a Lua or Python script is a `long` in C#.
- A tool that changes modules with garbage collection, exceptions or SIMD into ones that an app without these parts runs, for plugins in Kotlin, Java, Dart, OCaml and MoonBit too, with a tick in the Unity package.
- The same tool takes programs that were built for threads, modules with stack switching, and `memory.discard`. A small app runs them on one thread, waits included, without the define `WASM_ATOMICS`.
- A build with both `WASM_ATOMICS` and `WASM_SWITCHING` runs stack switching. It took those instructions for atomic ones before.
- The Unity component gives a plugin the functions of `Stacks` when it imports them, so one that brings tasks needs no code in the game.
- C# for ready programs from npm: SQLite, HarfBuzz, Yoga, Rapier, Recast, zstd, Markdown. `Memory.Grow` gives a module more memory, which programs of Emscripten ask their host for.
- Events in TypeScript, with a panel for designers: windows made of parts, prices on their buttons, things in the scene, ads and reminders behind a touch, and signed orders that nobody on the way can change. Each event runs also on the smallest build of the engine, and a team can see what failed on phones and take an event back.
- Each template asks who gets the event: level, days since the first start, bought before or not, countries. The treasure is there once.
- A reward has the same name on each phone of a player, and each account has files of its own. [What your server has to do](tools/scripts/docs/your-server.md) is a page.
- A new version of the package checks each kept module again when its validator is another one or a part was taken out. Before, such a module could end in the middle of the game. An engine for scripts of another version says so at its start.
- `SavedStart.VersionOf(text)`: another library is another start, without a number to raise.
- An event that names a function which the game does not have does not begin, also when its script never calls it.
- One class that runs all events of a server at a time, with one window for the player and one set of limits. `{"stop":true}` in the place of `all.json` ends them all. Modules of events that are over go from the phone.
- Each event notes its last 20 givings with their time, for who answers players. `gather.mjs FOLDER ADDRESS` says before an upload what somebody else published meanwhile. [When your game is with players](tools/scripts/docs/after-release.md) is a page for the night, for support and for two who publish.
- Tools beside the core: modules as C#, files for the languages that need something of their host, plugins of Extism.
- For WebGL games a tick that lets the browser's own engine run a module, 14 to 19 times as fast as the interpreter, within the same limits. In Chromium, WebKit and Firefox.
- In WebGL a module that makes C# throw away memory without end stops in a `Limit`, before the page is full.
