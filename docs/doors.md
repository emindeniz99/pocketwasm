# What an app answers for as long as people have it

An app with this engine stays on phones for years, and a plugin of a later day has to know what it can ask there. These are the functions that an app gives to modules, the one that it calls by itself, and what never changes about them. You need this page when you make a plugin or a tool that has to run in apps that shipped long before it. [What a server can bring to an app of today](../unity/settings.md#what-a-server-can-bring-later) is on another page.

## The rules

1. **The name is the number.** A function is a module name and a name, such as `app.time`. Its types and its meaning never change. Something new gets a new name.
2. **Numbers and bytes only.** A text is a place and a length in the memory of the module, as UTF-8. C# reads no format.
3. **What an app does not have answers with -52.** A module that asks for `app.tomorrow` starts in an app of today, and the function gives -52, as a number of 32 or 64 bits. That is the error "function not supported" of WASI. A function that is there never gives -52, and one without a result does nothing. So each new function has a result, and a plugin calls it once with harmless arguments to know, or [asks for it](#what-a-module-asks-the-app).
4. **An error is a number below 0,** out of a list that only grows at its end.
5. **An answer may come later.** Each function can hold up the call until the game has an answer: the game goes on, and so do the other stacks of the module. That works in a call over many frames, `Begin`.

Rule 3 holds for the modules `app`, `http`, `sockets` and `wasm`, and for `guest`, which [script engines](another-engine.md) ask. For the functions of your own game say it once, in the app that you ship: `imports.AddUnknown("game")`. A function that has the right name and other types is still an error at the start, for it would read the numbers wrongly.

```c
__attribute__((import_module("app"), import_name("tomorrow"))) int tomorrow(int what);
int isThere(void) { return tomorrow(0) != -52; }
```

## What a module asks the app

**Whether the app has a function,** one of your game or one of the engine. A module imports the question as a function that takes nothing and gives a number of 32 bits, 1 or 0:

```c
__attribute__((import_module("game"), import_name("HAS-gift"))) int has_gift(void);
__attribute__((import_module("game"), import_name("gift"))) void gift(int count);

if (has_gift()) gift(5);
```

- **`HAS-` stands before the name of the function,** and the module is that of the function. The game does nothing for it.
- **To ask is what lets the function be missing.** The module starts without it. A function that it imports and never asks for is needed as before.
- **A call of a function that is not there ends the plugin,** with `nothing gives the function game.gift. A plugin can ask for it first`. Of the modules `app`, `http`, `sockets` and `wasm` it gives -52, as rule 3 says.
- **An object of the game:** `[static]hero.HAS-fly` asks for `[method]hero.fly`, for a `.wit` file can write that name. The functions of a class that the app does not know may be missing in a module that asks for anything: nobody can have such an object. Ask for what gives it.
- **The answer is about the name.** The same name with other types is an error at the start, as always.
- **It stays the same for as long as the plugin runs.** `Instance.Link` changes no answer: it refuses a module with a question, unless the other module exports a function `HAS-gift` of its own.
- **With another type,** `HAS-gift` is a function that no app of today has. So a later kind of question is refused, and never answered wrongly.

A plugin with `game.wit` or `game.kt` writes none of this by hand: [`if game::has_gift()`](compiled-plugins.md#one-plugin-for-apps-of-different-ages). [Why it is this rule](research/2026-12-31-plugins-that-ask.md)

## What the app tells a module

A plugin that exports `app_event`, with a number of 32 bits and no result, hears what happens to the app. The component *WebAssembly* in Unity calls it, also for [the kit](live-game.md). The programmer of the game does nothing for it, and a plugin without this function notices nothing.

```c
__attribute__((export_name("app_event"))) void app_event(int what) { if (what == 1) save(); }
```

```rust
#[no_mangle] pub extern "C" fn app_event(what: i32) { if what == 1 { save() } }
```

| | What happened | What to do |
|---|---|---|
| 1 | The app goes to the background. The phone may end it there without another word | save now |
| 2 | It is back | look at the clock, ask your server again |
| 3 | The phone is short of memory | let go of pictures and objects of the game. The memory of a module never gets smaller |
| 4 | This plugin ends: its object goes, or `Load()` starts another one. It is the last call | save. When the phone ends the app, this does not come: 1 was the last |

- **A number never changes its meaning, and new ones come behind the last.** Pass over a number that you do not know: an app of a later year may say more.
- **It has to be short:** 20 million steps, about half a second on a cheap phone, or *Million Steps* of the component when that is less. Nothing in it may wait, for a server or with `sleep`.
- **It does not come in the middle of another call.** The function of a frame gets a tenth of a second to end first. While a call of `Begin` stands in the middle of its work, 1 and 4 do not come at all, and 2 and 3 come when it has ended. So a plugin that calculates for many frames saves in between. A call that waits for an answer of the game holds nothing up.
- **Write files to their end:** close them or call `fd_sync`. In the component all that is written goes to the disk after 1 and 4 by itself. A game with its own `Services` may have called `Flush()` before you, for Unity does not say which component hears it first.
- **An error in it** stands in the Console and in `Error` of the component. The function of each frame goes on, and `app_event` is not called any more. The kit counts the error as any other and takes the version before. After an error in the function of a frame or in a call of `Begin` it is not called either: nobody knows what the plugin would save then. What `Call` throws is for the game to decide.
- **With another type** it is a function of your own that has the same name, and nobody calls it. In a component it is `app-event`, for no name there has a `_`.

**Who else hears it:** what your C# tells. Without the component call it yourself, `instance.Call("app_event", 1)`, when `instance.Export("app_event")` is there. [A script as text](../unity/first-script.md#go-on) needs a line in the game, before the release. [Events in TypeScript](../tools/scripts) hear nothing and lose nothing: `save` and each reward are on the disk when the function returns.

## What the app says of itself

`Module.Parts` is a text such as `0.1.0 lower pause stacks-1 join app files http`: the version of the package and a word for each part. Send it with the request for a plugin, and your server knows in 2030 what an app of today can run:

```csharp
behaviour.Place += "?parts=" + System.Uri.EscapeDataString(Module.Parts);   // in Awake, for the source Url
```

- A word never changes its meaning. Pass over a word that you do not know.
- `simd`, `relaxed-simd`, `exceptions`, `tail-calls`, `function-references`, `gc` and `memories` are the parts of WebAssembly 3.0 that a build can leave out. *Tiny* has none of them. `atomics`, `stack-switching`, `compact-imports` and `wide-arithmetic` are proposals that a build can take in.
- `sockets` is there when the app has [the tick of that name](sockets.md), which is in neither *Full* nor *Tiny*. A plugin that needs a connection can [ask in its plan for it](live-game.md#apps-of-different-ages).
- `join` is there when a plugin can [make WebAssembly while it runs](#webassembly-that-a-plugin-makes). Only a plugin that is of no use without it needs the word in its plan: any other asks the app.
- `lower.mjs -for "0.1.0 lower pause stacks-1 join app files http" plugin.wasm small.wasm` makes the file for exactly this app: it leaves a file as it is that this app runs, translates any other, and ends with an error when the app lacks something that nothing replaces.
- [The kit for a live game](live-game.md#apps-of-different-ages) needs no server that thinks: the plan says which of these words a plugin wants, and the app compares. `Imports.CanImport("game", "gift", "i:")` tells whether the game gives a function.

## The functions

**`app`, of the class `Services`.** The letters are those of `Imports.Add`: `i` 32 bits, `l` 64 bits, the result behind the colon. Errors are those of WASI 0.1, below 0. [files.c](../plugins/files/files.c) has each one in full.

| Function | Types | What it does |
|---|---|---|
| `text` | `iiii:i` | argument (list 0) or variable (list 1) number i, into a place with room: its length, or -1 |
| `time` | `i:l` | nanoseconds since 1970 (0), or since some moment and never going back (1) |
| `random` | `ii:` | fills a place with random bytes |
| `exit` | `i:` | ends the program with a number |
| `sleep` | `l:` | the plugin waits for so many nanoseconds, and the game goes on. In a call that cannot wait, such as `Call` of the component or `app_event`, it ends at once |
| `move` | `iiiil:i` | reads or writes a stream or a file: 0, 1 and 2 are input, output and errors |
| `kind`, `note`, `close` | `i:i`, `il:l`, `ii:i` | what an open number is, a number that the program keeps with it, and its end |
| `open`, `seek`, `size`, `entry`, `info`, `times`, `change` | | files, when the app has `files`, which is [the tick *Files for programs*](../unity/settings.md#files-of-a-program), and a file system: the component gives the folder, and the plugin may [bring the file system itself](../unity/settings.md#in-the-component). Without one: "no such file" |

**`http`, of the class `WasiHttp`.** `open`, `write`, `send`, `state`, `read`, `close`, `wait`, `answer`: a request in pieces, and an answer that comes later, as a whole. `stream`, called before `send`, asks for the answer as it comes: then `state` has the status as soon as the head is there, `read` of the body goes on where the last one ended and says -100 when nothing is there yet, and `more` waits for one request. An app of before has neither and answers `stream` with -52, which speaks for both, for `more` has no result: a plugin that goes on without looking gets the whole answer with the same calls. [services.wit](../plugins/components/services.wit) has the types. Errors are the places in the `error-code` of `wasi:http`, plus one and below 0. Any server over https at first, or only those that the game lists. `close` takes a request back, also in the middle of its answer. A request still goes out as a whole. One in pieces would be a function with a new name, and `write` behind `send` says -36 until then.

**`sockets`, of the class `Sockets`,** in an app with [the tick *Sockets*](sockets.md). Each gives a number. Below 0 it is an error: **-1 is "not now, ask again in a later frame"**, and any other is the number that .NET has for it in `SocketError`, the same on each system, such as -10061 for a server that lets nobody in. A function that is not there gives -52.

| Function | Types | Gives |
|---|---|---|
| `open(kind, version)` | `ii:i` | a number for a new socket. Kind 1 is TCP and 2 is UDP, version 4 or 6 |
| `connect(socket, address, length)` | `iii:i` | 0, or -1 while it goes on: `ready` for writing says more. For UDP it is the one side to talk to, and may come again |
| `ready(socket, what, nanoseconds)` | `iil:i` | 1 when one can read, or somebody came (what 1), or can write (2). 0 not yet, or why the connection is over. With nanoseconds above 0 the plugin sleeps until then, and the game goes on |
| `send(socket, bytes, length, address, length)` | `iiiii:i` | how many went: with TCP perhaps fewer, and -1 when there is no room. A packet of UDP goes whole. Length 0 of the address: to the side of `connect`. TCP does not look at it |
| `receive(socket, to, room, address, room)` | `iiiii:i` | how many came. 0 with TCP: no more will come. A packet longer than the room is cut. With UDP it writes who sent it, if there is room, 6 or 22 bytes as the version is |
| `shutdown(socket, how)` | `ii:i` | 0. How 0: reads no more, 1: sends no more, 2: both |
| `close(number)` | `i:i` | 0, and the number may come again for another one. Who waits for it gets -10004 |
| `lookup(name, length)` | `ii:i` | a number for the question. `ready` with what 1 waits for the answer, and `close` gives the number back |
| `addresses(question, to, room)` | `iii:i` | the bytes of a list: for each address its length, 6 or 22, and then the address with port 0. As many as have room |
| `bind(socket, address, length)` | `iii:i` | 0. Port 0: the system chooses one |
| `listen(socket, waiting)` | `ii:i` | 0. So many may wait to be let in. It needs a `bind` before |
| `accept(socket)` | `i:i` | a number for who came, or -1 |
| `address(socket, which, to, room)` | `iiii:i` | 6 or 22, the bytes that it wrote. Which 0: its own, 1: that of the other side |
| `setting(socket, which, value)` | `iii:i` | the value as it is now. A value below 0 only asks. 1 keep-alive, 2 its idle time in seconds, 3 the time between two, 4 how many, 5 hops, 6 the buffer for what goes, 7 for what comes, 8 packets to everybody at home |

- **An address** has 6 bytes: the port, the high byte first, and four numbers. One of version 6 has 22: the port, 16 bytes, and 4 for the network that it is good for, the high byte first, 0 for most.
- **A number that is no socket, and a place outside of the memory, end the plugin** with a trap.
- **Small messages go at once,** for TCP is told not to wait for more.
- **Unity's .NET has no settings 2, 3 and 4, and none of 5 for version 6:** -10042. Linux says twice the number for 6 and 7.
- **All 41 functions of `wasi:sockets` 0.3.3 stand on these,** in [sockets3.c](../plugins/components/sockets3.c), and by reading those of 0.2.12 too.

**`stacks-1`**: tasks of a plugin that go on by turns. [Six functions](stacks.md).

**`lower`**: what a translated module needs. Only `tools/lower` writes calls of it.

## WebAssembly that a plugin makes

**`wasm`, of the class `Joiner`,** in an app with the part *Joining*, which *Full* and *Tiny* have. A plugin writes the bytes of a module into its memory and joins it to itself: so a language that comes as a plugin translates its programs on the phone, and they run without its interpreter. [A language of 300 lines](../samples/joins/tiny.c) does it.

| Function | Types | Gives |
|---|---|---|
| `join(at, length)` | `ii:i` | a number for the new module, above 0. It was checked as any other, and its start function has run. **Below 0 it was refused, and nothing changed:** -45 when it is no module that this app can run, or an import is missing, -48 when the limit of memory has no room for it now, or to check it would take too long for its size |
| `leave(number)` | `i:i` | lets go of a module, and gives for how many that were let go a function still runs or waits: 0 when all are gone. With 0 as the number it only looks again. A number that is none ends the plugin |
| `error(at, room)` | `ii:i` | the length of the text that says why the last one was refused. So much of it as has room is written there, as UTF-8 |

```c
__attribute__((import_module("wasm"), import_name("HAS-join"))) int has_join(void);
__attribute__((import_module("wasm"), import_name("join"))) int join(const void *at, int length);
if (has_join() && (id = join(code, length)) > 0) fast(); else walk();
```

- **What the new module can use:** from `env` each export of the plugin under its name, a function, a variable, a memory or a table, and always `memory` and `table`, which are the first ones of the plugin. And all that the plugin itself could import, such as functions of the game, under the same names. Without C# of its own a game gives that too: the component does it.
- **How the plugin calls it:** through the table. The new module puts its functions there with a segment of elements, at places that the plugin chose when it wrote the bytes. Or its start function makes the table larger, and writes into the memory where the function stands. A plugin in C or Rust has such places when it is linked with `--export-table` and, for a table that grows, `--growable-table`.
- **As many as the memory allows.** Each counts some four KB and three times its bytes against the same limit as the plugin, and its code when it runs. To read a byte costs 10 steps, and the call of `join` is not divided over frames: make one large program in several modules.
- **What goes with it:** its functions, and a memory, tables and variables that are its own. A call of a function that is gone is an error, or reaches a function of the same type that was joined later: fill its places in the table with the next one, or clear them.
- **A function that runs or waits keeps its module** until it has ended. So a module can let go of itself.
- **When a joined module joins one,** that one belongs to the plugin as well, and stays when the first one goes.
- **An error in its start function,** or too few steps, ends the call of the plugin, as any other error does.
- **The state of a plugin cannot be saved** while others are joined to it. A start that joins something is never a saved one.
- **In an app without it** `HAS-join` gives 0 and the plugin starts. In one that has the class `Services`, such as each with the component, `join` then gives -52. The component has a switch, *Joins*, for a game that does not want it.

Everything else is made of these by modules that a server can replace: WASI 0.1 by [plugins/wasi](../plugins/wasi/README.md), 0.2, 0.3 and `wasi:http` by [plugins/components](../plugins/components/README.md), files by [plugins/files](../plugins/files/README.md).

## Why not one function for all of it

It was measured on 2026-12-27. Files have one door between C# and `files.wasm` already. One for the rest too would make *Tiny* at most 2.9 KB smaller with the stripping level Minimal and 0.3 KB with High (ARM64, `-Os`, zipped, `tools/sizes.py try`), before the code that would stand there in its place. And each plugin would need a table of numbers that nobody can read, where `wasm-tools print` shows names today. [The numbers](research/2026-12-27-one-door.md).

## How it stays so

- `test/Later/frozen` has the engine of an app as it shipped, with *Tiny*. `test/Later/run.sh frozen` gives it all plugins of today.
- `tools/forms.py` stops when somebody changes the list of functions here or their types, the form of a question, or a number of `app_event`.
