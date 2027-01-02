# Scripts in full: ScriptHost

[Scripts as text](scripts.md) has a small project that runs, and [the first script in Unity](../unity/first-script.md) the same for a game object. This page is for the questions after that. How to write the class that scripts use: [one class for every guest](guests.md).

| You want to know | |
|---|---|
| what `Run` and `Call` give, and how numbers come over | [Run and call](#run-and-call) |
| what happens with a mistake in a script, or one that never ends | [Errors and limits](#errors-and-limits) |
| how a script waits for the player | [Answers that come later](#answers-that-come-later) |
| how a press or a timer reaches a script | [One function for all that happens](#one-function-for-all-that-happens) |
| how your editor knows the game's functions | [In an editor](#in-an-editor) |
| how your server sends a script, with a switch and a way back | [A live game](live-game.md#scripts-as-text) |
| how to start without a long frame | [Start over many frames](#start-over-many-frames) |
| how to start faster | [Save the start](#save-the-start), [many scripts in a file that has started](#many-scripts-in-a-file-that-has-started) |
| how to load new scripts without closing the app | [Begin the scripts anew](#begin-the-scripts-anew) |
| why a frame is late now and then: large tables, and `Collect()` | [Large tables](#large-tables) |
| which engine to take | [The three engines](#the-three-engines) |
| how fast scripts are | [How fast scripts are](#how-fast-scripts-are) |
| what is special in Python | [Python](#python) |

## Run and call

```csharp
var scripts = new ScriptHost().Add(game);
var engine = new Instance(module, scripts.AddTo(new Imports())); // the engines ask for nothing else
if (engine.Export("_initialize") != null)
    engine.Call("_initialize"); // a file that has started, such as Python's, has none
scripts.Start(engine);

scripts.Run(File.ReadAllText("shop.lua"), "shop.lua");
object answer = scripts.Call("onHit", hero, 5); // a global function of the script
scripts.Update(); // in each frame: answers that came
```

`Run` gives the last value of the script, in Python that of its last line when it is an expression, `Call` what the function returns. An array of texts or of objects, such as `new[] { "a", "b" }`, is one argument; only an `object[]` is the list of them. A name with a dot works too: `Call("shop.open")` calls it with `shop` as `this` in JavaScript. For an enum, give its name as a text, and for a dictionary a `Dictionary<string, object>`. A script gives lists as arrays; a `Map` or a `Set` is an error.

**Numbers.** A whole number of Lua or Python is a `long` in C#, one with a point a `double`. JavaScript has one kind of number, always a `double` here, and a `BigInt` is a `long`. So `(double)scripts.Call("price")` works for JavaScript and is an `InvalidCastException` for `return 30` in Lua; `Convert.ToInt32(scripts.Call("price"))` works for all. What one script gives can go to another one, and 42 stays 42. In your classes with `[Guest]` the type of the member counts, and none of this matters.

## Errors and limits

**Errors.** A script's error is a `ScriptError`. Its message begins with the place, such as `shop:2:8: TypeError: not a function`, and `Calls` has the functions on the way there. An error that comes through your C# out of another call of a script keeps the place where it began. *Out of memory* means the store's `Bytes`, *Memory Megabytes* in Unity. A member that your class does not have is `undefined` in JavaScript and no error, so let [your editor](#in-an-editor) check the names. `Printed` has what a script prints, and `Failed` the errors after an `await`, which belong to no call. Without a listener for `Failed`, the first of them comes out of the `Run`, `Call` or `Update` in which it happened. So does an exception of your own listener. The other scripts go on.

**A script runs to its end** or to its first `await`, and is not cut into slices: the engine has one heap for all scripts. Set the store's `Fuel` to what a frame can bear. A script that has much to do [waits for the next frame](#a-script-that-has-much-to-do) by itself.

**After a limit.** A script that runs for ever is stopped at the store's `Fuel`. The engine then stands in the middle of its work, and no script can run. Call `scripts.Checkpoint()` once after your libraries are loaded, while no script runs: a stopped script takes the engine back to that moment, and the next one runs. [What comes back and what does not](#what-a-stop-takes-back). While a call of another plugin in the same store waits, the engine cannot go back. It tries again in each `Update` and before the next script, and until then each script is an error that says so. With a store of its own for the engine this never happens. A function that calls itself without end is an error that the script can catch, and needs none of this.

### What a stop takes back

The engine goes back to `Checkpoint()`, and your game does not. So this holds, for any number of stops:

- **Who waited at `Checkpoint()` and had no answer yet still gets it,** also when it came while the engine was stopped.
- **Each answer reaches a script once.** So no reward behind an `await` comes twice. A script that had its answer after `Checkpoint()` stands at that `await` again, and gets an error there: *the answer to this question came before that and does not come again*. That is also so when the script was stopped right behind its answer.
- **That error comes once,** in the next `Update()` and before all answers. A script that catches it can go on, such as by asking your class how far the player is. One that does not catch it ends, and `Failed` tells you which one it was. Give nothing in such a `catch`: the script may have given its reward already.
- **What scripts did since then is gone:** their variables, and the questions that they asked. The player may still see such a question, and the answer reaches nobody. Those scripts say nothing, for the engine does not know them any more. A `ScriptError` whose `InnerException` is a `WasmTrap` is the sign for it: start your event again.
- **A number means the same object as before.** Scripts have the objects that they held at `Checkpoint()`, and those that came later are free.

Behind such errors `ScriptHost` calls `Checkpoint()` by itself, so the next stop does not take the engine back in front of them. One case is left in which a script waits for ever, with the objects in its variables: it was stopped once more in the middle of that error, or while a call of another plugin in the same store waited.

What your class did stays done. A script that keeps "has the reward" in a variable of its own forgets that, and gives it once more when the game calls it once more. Keep such things in C#. The later your last `Checkpoint()`, the less is lost: it takes less than a millisecond for JavaScript and Lua. After `StartRestored` with a saved state nobody waits: the questions of the last start are gone.

[A model of this](../proof/README.md) was checked in every order of steps, and a test goes such ways at random in all three languages.

### Whose fault it is

What scripts or their engine do wrong is never another exception than these two:

- **`ScriptError`** out of `Run`, `Call` and `Update`: an error of a script, a stop, scripts that hold more than `MaxObjects` objects of your game, also when it is your call that gives one more, and each script after a stop without `Checkpoint()`. **A script and your game that call each other inside of each other,** without an end, are an error after 30 times, `MaxNested`. The script can catch it, and the engine goes on.
- **An exception of your method costs a cheap phone half a millisecond** when a script catches it, and the same call without one 7 to 13 µs ([measured](research/2027-01-01-nested-calls-on-a-phone.md)). A purchase that fails may throw. What happens in each frame gives back `false` or `null`.
- **`WasmTrap`** out of `Start`, `StartFor` and `StartRestored`: a file that is no script engine, or an engine that was started for another version of your game. `Start` with another instance works after that one.

An `ArgumentException` or an `InvalidOperationException` is a mistake in your C#, such as a script before `Start`.

## Answers that come later

A method of your class that gives a `Task<T>` is a question to the player or the server. TypeScript, JavaScript and Python write `await game.ask("Heal?", ["yes", "no"])`, in Lua the plain call waits. The game goes on meanwhile, and sets the result of the task when the player has pressed. `scripts.Update()` in each frame then takes the script on.

**Answers come in the order of the questions,** as many in one `Update` as have used the steps of one call, the store's `Fuel`. The others come in the next frames. An answer that begins always gets the steps of a whole call, so a frame can have up to twice as many.

## One function for all that happens

**A script cannot give a function to your game:** *a function cannot go to the game*. For one answer give a `Task`. For what happens many times, such as a press or a drag, the script keeps its functions under numbers, and your method takes the number:

```csharp
[Guest("buttons")]
public sealed partial class Buttons
{
    readonly Dictionary<string, int> heard = new Dictionary<string, int>();
    readonly ScriptHost scripts;
    public Buttons(ScriptHost scripts) => this.scripts = scripts;

    public void OnPress(string button, int number) => heard[button] = number;

    [GuestHidden]
    public void Pressed(string button) // your buttons call this
    {
        if (heard.TryGetValue(button, out int number))
            scripts.Call("fire", number, button);
    }
}
```

```ts
type Happens = (...values: any[]) => void
const functions = new Map<number, Happens>()
let last = 0
const on = (f: Happens) => { functions.set(++last, f); return last }
const off = (number: number) => functions.delete(number)
function fire(number: number, ...values: any[]) { functions.get(number)?.(...values) }

buttons.onPress('buy', on((name: string) => console.log(name + ' was pressed')))
```

```lua
local functions, last = {}, 0
function on(f) last = last + 1 functions[last] = f return last end
function off(number) functions[number] = nil end
function fire(number, ...) local f = functions[number] if f then f(...) end end

buttons.onPress("buy", on(function(name) print(name .. " was pressed") end))
```

- **It has to be there from the first day.** A method that takes no number and gives no `Task` can report nothing later, and no download changes that.
- **One press costs about 50 µs** on a cheap phone. A drag that calls a function of the script by its name costs 10.
- **`off` when a window closes,** or its functions and all that they hold stay.
- **`Call` throws** when the function has a mistake: catch the `ScriptError` where your button calls. Behind a stop the script has forgotten the numbers since `Checkpoint()`, and `fire` does nothing for them.

## In an editor

`game.d.ts` types JavaScript and TypeScript, `game.d.lua` works with [LuaLS](https://luals.github.io), and `game.pyi` with [pyright](https://github.com/microsoft/pyright) and Pylance in VS Code. A wrong name or a missing check for null is a warning while you type.

**Unity writes them by itself.** Choose the folder of your scripts once, with *Tools > WebAssembly > Write Files For Guests*. After each compile that changes a class with `[Guest]`, Unity writes the files that say something else than before, and a line in the Console names them. The folder stands in `ProjectSettings/WebAssemblyGuests.txt`, so the whole team has it. A file of a class that is gone stays, and the Console asks you to delete it. In a .NET program `PocketWasm.Generated.GuestFiles.Write(folder)` writes them, with the define `GUEST_FILES`. A file with such a name that you wrote yourself, without *Made from* at its top, stays as it is, and an error names it: give it another name.

**They know the old apps of your players too.** A member that not every app has says so, and how to ask for it: [Players with an old app](new-version.md#a-new-version-of-the-app).

TypeScript takes any object with the same members for an object of the game; the call says what is wrong then.

**TypeScript runs as it is.** Unity makes JavaScript of each `.ts` file in the project, and so do [tools/run](../tools/run/README.md) and [tools/live](../unity/script-games.md#change-a-game-while-it-plays). They take the types away and check nothing, and each line stays where it is. [The page to try scripts](../tools/page/README.md) does it with the compiler of TypeScript, and shows wrong types. A script is one file, without `import` and `export`: [what else is more than a type](../tools/typescript/README.md#what-cannot-be-taken-away). Your server needs JavaScript: [two ways to make it](../unity/first-script.md#from-your-server).

**An editor for TypeScript and JavaScript reads the files beside a `tsconfig.json`.** Unity writes one into the folder when there is none, and never touches it again. In one of your own, `"strict": true` is what warns of a call that an old app lacks, and `"lib": ["es2022"]` takes the types of a browser away: with them, a class that scripts begin with as `name` or `event` stands there already.

For Python put `game.pyi` and `__builtins__.pyi` into the first folder of the project. pyright takes the second one for what all files know, so scripts import nothing. It also warns when `await` is missing before a call that answers later. It does not know `await` outside of a function, which works here. Write `async def main():` and `create_task(main())` when you want no wrong line there. The names of the types are there for annotations; a script that runs does not have them.

## Start over many frames

QuickJS needs some 10 milliseconds on a PC to start and to run a first library, and up to 100 on a cheap phone. A player sees that as a jerk. Give `Start` a time and call it in each frame, until it says true:

```csharp
bool isReady = scripts.StartFor(engine, 2, library, "library.js"); // for 2 milliseconds
```

- **The library** is a script that belongs to the start, or `null`. A mistake in it is a `ScriptError`, and the engine runs all the same.
- **Until it is ready** `Run`, `Call` and `Checkpoint` are an error that says so. `Update` does no harm.
- **The limit** for all frames together is the store's `Fuel`.
- **One step can take longer than you asked,** for the engine makes code of each of its functions when it is called for the first time. The largest takes a millisecond on a PC.
- **Reading and checking the file** takes as long as the rest. `new Module(file)` can run on another thread, and with [`SavedStart`](#save-the-start) so can the state.

In Unity the component does all of it: [without a stutter](../unity/first-script.md#without-a-stutter).

### A script that has much to do

It waits for the next frame by itself. Your class gives it a method for that:

```csharp
[Guest("stage")]
public sealed partial class Stage
{
    TaskCompletionSource<bool> next = new TaskCompletionSource<bool>();

    public Task NextFrame() => next.Task;

    [GuestHidden]
    public void Frame() // in each frame, in front of scripts.Update()
    {
        TaskCompletionSource<bool> now = next;
        next = new TaskCompletionSource<bool>();
        now.SetResult(true);
    }
}
```

```ts
async function solve() {
  for (let i = 0; i < 100000; i++) {
    if (i % 1000 == 0) await stage.nextFrame()
    look(i)
  }
}
```

In Python it is `await stage.next_frame()`, and in Lua the plain call `stage.nextFrame()` waits. Other scripts run in between, so look again at what may have changed.

## Run it again on a server

A server that wants to know whether a player told the truth plays the same script again. Give both sides the same start and the same clock:

```csharp
scripts.Seed = 1234;                      // before Start: what random numbers begin with
scripts.Clock = () => millisecondsOfYours; // since 1970, for Date and for the first random number of JavaScript
```

With the same script, the same calls in the same order and the same answers of your game, both give the same results after the same number of steps. **Send home what the server needs:** the version of the script, the seed, and each call with its arguments and its time. The scripts of events have the same two, `script.Seed` and `script.Clock`. `UnityEvents` hands each script over before it starts: `events.Prepare = (name, host, script) => script.Seed = 1234;`.

Both have to be in your app from its first version on, for no server can add them later.

A server in .NET uses the engine as the game does. For others there are examples that check what a player says, with PocketWasm in one file: [in Java](../samples/server/java/README.md), and [a Worker of Cloudflare](../samples/server/worker/README.md#did-the-player-earn-that).

**A plugin without an engine for scripts** has a clock and random bytes from the component in Unity, `app.time` and `app.random`, and they are others each time. Give it yours before it starts, in `Prepare` of [the kit](live-game.md) or in an `Awake`. A function under the same name takes the place of ours:

```csharp
uint x = 1234;                                                           // the seed
plugin.Imports.Add("app", "time", "i:l", c => millisecondsOfYours * 1000000); // nanoseconds, for both clocks
plugin.Imports.Add("app", "random", "ii:", c =>
{
    c.Spend(c.Int(1));                                                   // the plugin says how many bytes
    for (int i = 0; i < c.Int(1); i++)
        c.Memory[c.Int(0) + i] = (byte)((x = x * 1664525 + 1013904223) >> 24);
    return 0;
});
```

In a .NET program they stand behind `services.AddTo(imports)`. A plugin that gets neither does the same each time.

## Save the start

When your libraries take long, start them once and go on from there:

```csharp
Instance engine = new SavedStart(path, 1).Start(module, imports, () => new Store(), first =>
{
    first.Call("_initialize"); // not for Python
    scripts.Start(first);
    scripts.Run(library, "library.js");
}, scripts.StartRestored);
```

**Without a long frame** take its halves. `Preload` reads the file, on another thread if you like. `Restore` gives the engine, or null at the first start, and `Save` saves it when it is ready:

```csharp
var saved = new SavedStart(path, 1);
await Task.Run(() => saved.Preload(module, imports, () => new Store()));
Instance engine = saved.Restore(module, imports, () => new Store(), scripts.StartRestored);
if (engine == null)
{
    engine = new Instance(module, imports);
    engine.Call("_initialize"); // not for Python
    while (!scripts.StartFor(engine, 2, library, "library.js"))
        await NextFrame();
    saved.Save(engine);
}
```

A script knows each member of your classes by a number, and these numbers are in the saved state. When the next version of your game has other members, `scripts.StartRestored` refuses the state and the start runs anew. You have to raise the number of `SavedStart` only for a new library. The same holds for a state of `engine.Save()` that you keep yourself: `scripts.StartRestored(Instance.FromState(state, module, imports))` ends in a `WasmTrap` then. A compiled plugin finds the functions of the game by their names. Its state has the numbers of the objects that it held. Later they mean nobody: each use is a trap, for the next game goes on counting where the state ended. So save it while `host.Objects` is 0.

**Never save an engine that a limit has stopped,** unless you called `Checkpoint()` before the script: with it the engine goes back to that moment by itself, and its state is good again. Without it `engine.Save()` writes the middle of a script, and nobody notices: `StartRestored` takes the state as a good one. Of 28 such states 18 ran scripts as before. 4 had what the stopped script had changed so far, and in 6 every script failed, also `1 + 1`, at each later start of the app. So when `Run` or `Call` ends in a `ScriptError` whose `InnerException` is a `WasmTrap`, keep the state of before and throw this engine away. `SavedStart` never saves such an engine.

## Many scripts in a file that has started

An engine reads scripts anew at each start of the game, and it cannot do that in pieces. [tools/started](../tools/started/README.md) reads them once, on your computer, and writes an engine that has them. **`Start` and `StartFor` see by themselves that an engine has started,** so the same C# takes `quickjs.wasm` today and such a file from your server next year.

| Five scripts in JavaScript, 455 KB | As text | In a file that has started |
|---|---:|---:|
| the start and the scripts, a Moto G Play 2024 | 0.88 s | 43 ms |
| the same on a PC, .NET | 262 ms | 1 ms |
| to read and check the file there | 6 ms | 7 ms |
| the download, with Brotli | 251 KB for the engine once, 123 KB for the scripts | 673 KB, and again for each new version |
| memory of the engine | 3.1 MB | 3.1 MB, and the file of 2.8 MB beside it |

100 KB of JavaScript take 0.2 to 0.4 seconds of that phone, 100 KB of Lua 0.2. Below that [send text](live-game.md#scripts-as-text). [How it was measured](research/2026-12-31-scripts-of-a-whole-game.md)

1. **For each app that you release** write down what its classes are, in a test or in the editor, and keep the file:

```csharp
File.WriteAllBytes("app-2.1.start", new ScriptHost().Add(game).Beginning());
```

2. **Make the engine** with your scripts, in their order. They may define what they like, and call nothing of the game while they load:

```sh
node out/start.mjs quickjs.wasm -o scripts.wasm --with out/scripts.mjs -- app-2.1.start library.js shop.js events.js
```

3. **Send it** as any other module. [The kit for a live game](live-game.md#all-your-scripts-as-one-plugin) gives it versions, some players first, and a way back.

**One file fits one set of members.** Scripts know each member by a number. In an app with other members `Start` ends in a `WasmTrap`: *the engine was started for another version of the game*. So make a file for each app that is out, with its `.start` file.

**Chance stands still while the file is made,** and `Math.random()` gives each player the same numbers then. Give scripts a function of the game for it.

## Begin the scripts anew

For new scripts, for another account or another language you need no new app and no new scene. Take a new `ScriptHost`, a new `Instance` of the same `Module`, and start it.

**Unity knows nothing of that.** What the old scripts showed stays on the screen: windows, sounds, and presses that still call the old engine. The same is true after a stop that takes the engine back to `Checkpoint()`. So write one function in your game that takes all of it away, from the first day:

- **Keep a list in your class with `[Guest]`** of all that scripts made, and close and destroy it there.
- **An answer on its way comes to nobody.** A purchase that ends now has to be in C#, where the new scripts ask for it.
- **Only then start the new engine,** and let its scripts open what the player should see.

## Large tables

**Keep tables with thousands of rows in C#,** and give scripts one row: `string Row(string table, int id)`, as JSON, takes 0.2 ms of a cheap phone. In JavaScript the whole table costs this, on the same phone and calculated:

| Rows with eight fields, as JSON | 1,000, 112 KB | 5,000, 578 KB | 25,000, 3 MB |
|---|---:|---:|---:|
| to read it | 0.2 s | 1.1 s | 5.6 s |
| memory | 0.8 MB | 3.7 MB | 19 MB |
| one collection of all that is forgotten | 9 ms | 40 ms | 0.2 s |
| the worst of 20,000 frames that make 40 circles each | 29 ms | 0.2 s | 0.8 s |

**QuickJS collects all at once,** in one frame, when its memory has grown by half. It needs that only for circles, things that point at each other: 20,000 frames without them had no such moment. Lua reads as slowly and collects in small steps, 19 ms at worst.

**`scripts.Collect()` does it when you say so.** Call it behind your loading screen, and after a large window closed. It puts the next one off and does not end them: a script that makes circles in each frame fills half of a small memory in seconds. **In Lua the first one after a lot was forgotten is long:** 0.33 s on a cheap phone after 60,000 rows, where QuickJS took a millisecond, for it had collected them before. So it belongs behind the loading screen, and not on a button.

**It also gives free memory back,** which the engine otherwise keeps for ever. After 60,000 rows that no script needs any more QuickJS holds 0.4 MB in place of 18, and Lua 0.3 in place of 21. `Memory.BytesHeld` of the instance falls at once, and the app's memory after some collections of C#. When a script keeps a few of the rows, nearly nothing comes back: memory goes in pages of 64 KB, and each has something in it. Python does not do this.

## The three engines

QuickJS and Lua lie ready in `plugins/guests/engines`, with [the notices](../plugins/guests/engines/LICENSES.md) for the credits of your game. `plugins/guests/build.sh` made them, and makes Python, on Linux x64: on Windows take WSL for that, on a Mac a container.

| | JavaScript | Lua | Python |
|---|---|---|---|
| Engine | QuickJS-ng 0.19.0 from its source, no line of it changed. [A faster one](#the-faster-quickjs) lies beside it | Lua 5.5.1 from lua.org, with [three lines of ours](../plugins/guests/lua.patch) | CPython 3.15.3 from python.org, some minutes and 500 MB the first time |
| File | 788 KB, 300 zipped | 276 KB, 108 zipped | 8,621 KB, 2,994 zipped |
| Parts of the core that it needs | none | none | none |
| Read, then started, on a PC | 8 and 4 ms | 4 and 2 ms | 41 and 14 ms |
| Memory that it writes at its start | 0.4 MB | 0.1 MB | 6.3 MB |
| Nine small games, geometric mean of their times | 55 ms, 45 with the faster one | 22 ms | 41 ms |
| Left out | | `io`, `os`, `package`, `debug`, `dofile`, compiled scripts | files, sockets, threads, `asyncio`, `ctypes`, `sqlite3`, `pip` |

**They run in every app that has `ScriptHost`,** also in the smallest, and so does one that your server sends. The time and the first random numbers come from `ScriptHost`. For another time, such as that of your server, set `scripts.Clock`. `Date` is UTC on each device. What time it is where the player is, only your game can say: `MinutesFromUtc` of [Phone.cs](../unity/Samples/JavaScript/Phone.cs). An engine of somebody else can want more. [`lower.mjs`](../tools/lower/README.md) takes exceptions and other parts out of it, and [`alone.mjs`](../plugins/languages/README.md#a-plugin-that-needs-no-c-from-here) puts WASI into it.

**You come from MoonSharp or xLua?** [lua.md](lua.md) compares them, says when to keep them, and what to change in your scripts.

### The faster QuickJS

**`quickjs.wasm` is the engine that its makers test,** and what you get when you choose nothing. `quickjs-fast.wasm` has [two changes of ours](../plugins/guests/quickjs.patch) in its source: small objects keep their list of fields for the next one, and `f(...list)` needs no iterator. **Take it when your scripts work in most frames and make thousands of small objects there.** For events, windows and rules the original is enough: a frame at 120 a second has 8.3 ms, and the scripts of our sample game *Arena* need 0.4 of them with either.

| On a Moto G Play 2024 | Original | Fast |
|---|---:|---:|
| a frame of *Arena*; its longest one | 0.4; 2.3 ms | 0.4; 2.3 ms |
| `hero.heal(1)` | 6.3 µs | 6.3 µs |
| a record with three fields into C# | 47 µs | 41 µs |
| nine small games, the mean of a whole run | 222 ms | 196 ms |
| one of them, an inventory of small objects | 255 ms | 202 ms |
| the one that calls with `...` | 501 ms | 325 ms |

Both files have the same functions, so your app takes either, also one that is out already, and your server can send the other one later. A saved start is made anew then. **Which one runs?** `scripts.Run("console.engine")` gives `QuickJS-ng 0.19.0, the original` or `QuickJS-ng 0.19.0, fast: changed by quickjs.patch`. Put it into the report of a fault. [What the phone said](research/2027-01-01-quickjs-0.19-on-a-phone.md), and [what the fast one no longer has](research/2026-12-31-the-original-quickjs.md)

## How fast scripts are

**A script engine is always interpreted here,** so a script is an interpreter in an interpreter. That is right for events, quests, rules and prices. **When scripts work in each frame at full speed, take another engine:** the fork of MoonSharp or xLua, for Lua. [lua.md](lua.md) compares them. In a WebGL game the browser's own engine makes scripts [10 to 22 times as fast](browser.md#scripts).

The busy functions of the engines as C# of the game were [tried, and are not in the package](research/2026-12-27-fast-scripts-with-one-tick.md): the C# is for one file of the engine, and a newer one from a server is as slow as before.

| One call from a script, IL2CPP on a PC | JavaScript | Lua |
|---|---:|---:|
| two numbers there, one back | 1.0 µs | 1.8 µs |
| a short text there and back | 2.1 µs | 2.1 µs |
| read a property | 0.82 µs | 0.96 µs |
| a record with three fields there | 15 µs, 11 with the faster one | 6.5 µs |
| C# calls a function of the script | 1.9 µs | 3.6 µs |

A record costs as much as four to fifteen calls with numbers, for each field crosses with its name. In a loop, give numbers.

**Keep objects of the game in a variable.** `game.hero.heal(1)` is three calls: the script fetches `hero`, calls `heal`, and gives `hero` back. On a Moto G Play that line takes some 22 µs, and `hero.heal(1)` 7 to 9.

| A window with 100 parts opens, JavaScript on that phone, calculated | |
|---|---:|
| text, picture, place and visible for each, the parts kept from the first time | 4 ms |
| the same, each part fetched anew, with a function for its press | 10 ms |
| `setTexts(texts)`: 100 texts in one call | 2 ms |
| a list that asks the script for the 12 rows in sight | 0.7 ms |
| 200 numbers as a list; as the bytes of a `Float32Array` | 0.25 ms; 14 µs |

A frame at 60 a second has 16.7 ms, and Unity's own work for a window comes on top. For what moves, tell your game once where it goes and how long it takes, and do not call it in each frame.

## Python

The engine is the CPython of python.org, so scripts have the whole language and 71 modules of its library, among them `json`, `re`, `dataclasses`, `enum`, `random`, `datetime` and `decimal`. [The report](research/2026-12-26-python.md) says why it is this one and what it costs. What to know:

- **It comes started.** The build runs Python's start once and writes the memory into the file ([tools/started](../tools/started)), so the game waits 14 ms and not half a second. For a smaller file that starts itself take `BARE=FILE`: 2,326 KB zipped, 360 ms. The file stands in the phone's memory beside the 6.3 MB.
- **`await` also works outside of a function.** A script waits there, and others go on. There is no `asyncio`. `create_task(coroutine)` begins a second one, and `await` on it gives its result.
- **An exception of C# is a `GameError`.** A wrong argument is a `TypeError`.
- **Scripts share one set of globals**, as in Lua. A script cannot import another one.
- **A member with a name that is a word of Python** gets a `_` behind it: `Pass` is `game.pass_()`. So does a field of a struct. In a dict the field keeps its plain name.
- **Scripts bring text and no compiled code.** `exec` and `eval` work. `marshal.loads` and `code.replace` are an error, because bytes that no compiler wrote can break Python for all scripts of its engine.
- **When the memory ends**, a script gets a `MemoryError` and the engine stays well. An endless loop stops at the fuel, as everywhere.
- **Give it 32 MB or more** in `Limits.Bytes`: it begins with 9. A file without its start needs 86 million steps of `Fuel` before the first script, and each of its scripts some 3,000 for a letter. In Unity read them in `Started`, where a call may take 500 million, and not later, where 20 million are the end of a script of 7 KB.
