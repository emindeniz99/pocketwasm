# Scripts in full: ScriptHost

[Scripts as text](scripts.md) has a small project that runs, and [the first script in Unity](../unity/first-script.md) the same for a game object. This page is for the questions after that. How to write the class that scripts use: [one class for every guest](guests.md).

| You want to know | |
|---|---|
| what `Run` and `Call` give, and how numbers come over | [Run and call](#run-and-call) |
| what happens with a mistake in a script, or one that never ends | [Errors and limits](#errors-and-limits) |
| how scripts and their engine start without a long frame | [Over many frames](#over-many-frames) |
| how a script waits for the player | [Answers that come later](#answers-that-come-later) |
| how your editor knows the game's functions | [In an editor](#in-an-editor) |
| how to start faster | [Save the start](#save-the-start) |
| which engine to take | [The three engines](#the-three-engines) |
| how to make scripts four to five times as fast, with one tick | [Make scripts fast](#make-scripts-fast) |
| what is special in Python | [Python](#python) |

## Run and call

```csharp
var scripts = new ScriptHost().Give(game);
var engine = new Instance(module, scripts.AddTo(new Imports())); // the engines ask for nothing else
engine.Call("_initialize"); // not for Python, which comes started
scripts.First(engine);

scripts.Run(File.ReadAllText("shop.lua"), "shop.lua");
object answer = scripts.Call("onHit", hero, 5); // a global function of the script
scripts.Update(); // in each frame: answers that came
```

`Run` gives the last value of the script, in Python that of its last line when it is an expression, `Call` what the function returns. An array of texts or of objects, such as `new[] { "a", "b" }`, is one argument; only an `object[]` is the list of them. A name with a dot works too: `Call("shop.open")` calls it with `shop` as `this` in JavaScript. For an enum, give its name as a text, and for a dictionary a `Dictionary<string, object>`. A script gives lists as arrays; a `Map` or a `Set` is an error.

**Numbers.** A whole number of Lua or Python is a `long` in C#, one with a point a `double`. JavaScript has one kind of number, always a `double` here, and a `BigInt` is a `long`. So `(double)scripts.Call("price")` works for JavaScript and is an `InvalidCastException` for `return 30` in Lua; `Convert.ToInt32(scripts.Call("price"))` works for all. What one script gives can go to another one, and 42 stays 42. In your classes with `[Guest]` the type of the member counts, and none of this matters.

## Errors and limits

**Errors.** A script's error is a `ScriptError`. Its message begins with the place, such as `shop:2:8: TypeError: not a function`, and `Calls` has the functions on the way there. *Out of memory* means the store's `Bytes`, *Megabytes* in Unity. A member that your class does not have is `undefined` in JavaScript and no error, so let [your editor](#in-an-editor) check the names. `Printed` has what a script prints, and `Failed` the errors after an `await`, which belong to no call. Without a listener for `Failed`, the first of them comes out of the `Run`, `Call` or `Update` in which it happened. So does an exception of your own listener. The other scripts go on.

**With `Run` and `Call` a script runs to its end** or to its first `await`, and your frame waits. Set the store's `Fuel` to what a frame can bear, or let the script go on [over many frames](#over-many-frames).

**After a limit.** A script that runs for ever is stopped at the store's `Fuel`. The engine then stands in the middle of its work, and no script can run. Call `scripts.Remember()` once after your libraries are loaded, while no script runs: a stopped script takes the engine back to that moment, and the next one runs. [What comes back and what does not](#what-a-stop-takes-back). While a call of another plugin in the same store waits, the engine cannot go back. It tries again in each `Update` and before the next script, and until then each script is an error that says so. With a store of its own for the engine this never happens. A function that calls itself without end is an error that the script can catch, and needs none of this.

### What a stop takes back

The engine goes back to `Remember()`, and your game does not. So this holds, for any number of stops:

- **Who waited at `Remember()` and had no answer yet still gets it,** also when it came while the engine was stopped.
- **Each answer reaches a script once.** So no reward behind an `await` comes twice. A script that had its answer after `Remember()` stands at that `await` again, and gets an error there: *the answer to this question came before that and does not come again*. That is also so when the script was stopped right behind its answer.
- **That error comes once,** in the next `Update()` and before all answers. A script that catches it can go on, such as by asking your class how far the player is. One that does not catch it ends, and `Failed` tells you which one it was. Give nothing in such a `catch`: the script may have given its reward already.
- **What scripts did since then is gone:** their variables, and the questions that they asked. The player may still see such a question, and the answer reaches nobody. Those scripts say nothing, for the engine does not know them any more. A `ScriptError` whose `InnerException` is a `WasmTrap` is the sign for it: start your event again.
- **A number means the same object as before.** Scripts have the objects that they held at `Remember()`, and those that came later are free.

Behind such errors `ScriptHost` calls `Remember()` by itself, so the next stop does not take the engine back in front of them. One case is left in which a script waits for ever, with the objects in its variables: it was stopped once more in the middle of that error, or while a call of another plugin in the same store waited.

What your class did stays done. A script that keeps "has the reward" in a variable of its own forgets that, and gives it once more when the game calls it once more. Keep such things in C#. The later your last `Remember()`, the less is lost: it copies the engine's memory, which takes well under a millisecond on a PC for JavaScript and Lua. After `Use` with a saved state nobody waits: the questions of the last start are gone.

[A model of this](../proof/README.md) was checked in every order of steps, and a test goes such ways at random in all three languages.

### Whose fault it is

What scripts or their engine do wrong is never another exception than these two:

- **`ScriptError`** out of `Run`, `Call` and `Update`: an error of a script, a stop, scripts that hold more than `MostObjects` objects of your game, also when it is your call that gives one more, and each script after a stop without `Remember()`.
- **`WasmTrap`** out of `First` and `Use`: a file that is no script engine, or a state of another version of your game. `First` with another instance works after such a `Use`.

An `ArgumentException` or an `InvalidOperationException` is a mistake in your C#, such as a script before `First`.

## Over many frames

An engine needs some milliseconds on a PC to start, and a cheap phone up to 100: a player sees that as a jerk. So begin it, and it goes on for 2 milliseconds in each `Update`:

```csharp
scripts.Begin(engine).Ended += start => scripts.Remember(); // in place of First
scripts.Begin(library, "library.js");
ScriptRun run = scripts.BeginCall("solve", 42);
run.Ended += r => { if (r.Error == null) Show(r.Result); };

scripts.Update(); // in each frame, as always
```

- **They stand in a row** and run one after the other, in the order in which you began them. `MillisecondsPerFrame` is the time for the row in a frame, 2 at first.
- **`Run`, `Call` and `Remember` end the row first,** all in that frame, and then do their work. So a script always finds what was begun before it, on a fast phone and on a slow one. When you want no long frame, begin all of them, or wait for `Ended`.
- **In `Ended`** they come right behind the script that ended, and the rest of the row goes on in its time.
- **`Result`** is what `Run` or `Call` would have given. When the script failed, `Error` has the `ScriptError`, `Result` throws it, and `Failed` hears of it too.
- **`run.RunFor(5)`** goes on for 5 milliseconds now, with those in front of it, and says whether it is done. `run.Run(10000)` counts steps, the same on each device. With `MillisecondsPerFrame` at 0 each `Update` takes one small step.
- **The limit** is the store's `Fuel` for all frames of one script together. After it, or after `run.Stop()`, the engine goes back to `Remember()`, [as after `Run`](#what-a-stop-takes-back). Those behind it in the row run then. Without a `Remember()` each of them is an error.
- **Answers wait** while a script stands in the middle, and then come before the next of the row. A script that you began goes on over many frames behind its `await` too.
- **A method of your class that such a script calls** can use `Run` and `Call` as always. What it begins comes later.
- **Arguments of `BeginCall`** are read when their turn comes. Do not change a list or a dictionary until then.

**One step can be longer than you asked,** for the engine turns each of its functions into code when it is called for the first time. The largest takes about a millisecond on a PC. The second start of the same `Module` does not have that.

With *Fast JavaScript* and *Fast Lua*, a script that you begin runs at the speed that it has without them: C# cannot stop in the middle. Begin the start and the libraries, and call with `Call` what your game needs in each frame.

[What it brings](research/2026-12-28-a-start-without-a-stutter.md), measured. In Unity the component does its part of the start over many frames too: [without a stutter](../unity/first-script.md#without-a-stutter).

## Answers that come later

A method of your class that gives a `Task<T>` is a question to the player or the server. JavaScript and Python write `await game.ask("Heal?", ["yes", "no"])`, in Lua the plain call waits. The game goes on meanwhile, and sets the result of the task when the player has pressed. `scripts.Update()` in each frame then takes the script on.

**Answers come in the order of the questions,** as many in one `Update` as have used the steps of one call, the store's `Fuel`. The others come in the next frames. An answer that begins always gets the steps of a whole call, so a frame can have up to twice as many.

## In an editor

`game.d.ts` types JavaScript and TypeScript, `game.d.lua` works with [LuaLS](https://luals.github.io), and `game.pyi` with [pyright](https://github.com/microsoft/pyright) and Pylance in VS Code. A wrong name or a missing check for null is a warning while you type. TypeScript takes any object with the same members for an object of the game; the call says what is wrong then.

**Without a `tsconfig.json`** TypeScript takes the types of a browser too, and a class that scripts begin with as `name` or `event` stands there already. Set `"lib": ["es2022"]`, or take another name.

For Python put `game.pyi` and `__builtins__.pyi` into the first folder of the project. pyright takes the second one for what all files know, so scripts import nothing. It also warns when `await` is missing before a call that answers later. It does not know `await` outside of a function, which works here. Write `async def main():` and `create_task(main())` when you want no wrong line there. The names of the types are there for annotations; a script that runs does not have them.

## Save the start

When your libraries take long, start them once and go on from there:

```csharp
Instance engine = new SavedStart(path, 1).Start(module, imports, () => new Store(), first =>
{
    first.Call("_initialize"); // not for Python
    scripts.First(first);
    scripts.Run(library, "library.js");
}, scripts.Use);
```

**Without a long frame,** also at the first start: `Prepare` reads the file on another thread, `Continue` takes what it found, and `Keep` saves when all is done.

```csharp
var saved = new SavedStart(path, 1);
await Task.Run(() => saved.Prepare(module, imports, () => new Store()));

Instance engine = saved.Continue(module, imports, () => new Store(), scripts.Use);
if (engine == null) // the first start, or a file that is of no use today
{
    engine = new Instance(module, imports);
    engine.Call("_initialize"); // not for Python
    scripts.Begin(engine);
    scripts.Begin(library, "library.js").Ended += r => { if (r.Error == null) saved.Keep(engine); };
}
```

A script knows each member of your classes by a number, and these numbers are in the saved state. When the next version of your game has other members, `scripts.Use` refuses the state and the start runs anew. You have to raise the number of `SavedStart` only for a new library. The same holds for a state of `engine.Save()` that you keep yourself: `scripts.Use(Instance.Continue(state, module, imports))` ends in a `WasmTrap` then. A compiled plugin finds the functions of the game by their names. Its state has the numbers of the objects that it held. Later they mean nobody: each use is a trap, for the next game goes on counting where the state ended. So save it while `host.Objects` is 0.

## The three engines

QuickJS and Lua lie ready in `plugins/guests/engines`, with [the notices](../plugins/guests/engines/LICENSES.md) for the credits of your game. `plugins/guests/build.sh` made them, and makes Python, on Linux x64: on Windows take WSL for that, on a Mac a container.

| | JavaScript | Lua | Python |
|---|---|---|---|
| Engine | QuickJS-ng 0.18 from its source, with [our patch](../plugins/guests/quickjs.patch) that makes scripts [twice as fast here](research/2026-12-27-quickjs-in-half-the-time.md) | Lua 5.5.1 from lua.org | CPython 3.15.3 from python.org, some minutes and 500 MB the first time |
| File | 813 KB, 308 zipped | 276 KB, 108 zipped | 8,621 KB, 2,994 zipped |
| Parts of the core that it needs | none | none | none |
| Read, then started, on a PC | 9 and 5 ms | 4 and 2 ms | 41 and 14 ms |
| Memory that it writes at its start | 0.4 MB | 0.1 MB | 6.3 MB |
| Nine small games, geometric mean of their times | 35 ms | 22 ms | 41 ms |
| the same, [its busy functions as C#](#make-scripts-fast) | 8.1 ms, 205 KB more in the app | 4.3 ms, 181 KB | 8.8 ms, 450 KB |
| Left out | | `io`, `os`, `package`, `debug`, `dofile`, compiled scripts | files, sockets, threads, `asyncio`, `ctypes`, `sqlite3`, `pip` |

**They run in every app that has `ScriptHost`,** also in the smallest, and so does one that your server sends. The time and the first random numbers come from `ScriptHost`. For another time, such as that of your server, give your own function after `AddTo`: `imports.Add("guest", "time", "i:l", c => nanoseconds)`. An engine of somebody else can want more. [`lower.mjs`](../tools/lower/README.md) takes exceptions and other parts out of it, and [`alone.mjs`](../plugins/languages/README.md#a-plugin-that-needs-no-c-from-here) puts WASI into it.

**You come from MoonSharp or xLua?** [lua.md](lua.md) compares them, says when to keep them, and what to change in your scripts.

## Make scripts fast

**Take it when scripts work in each frame. For an event now and then it is not worth its KB.** The engine runs as C# of your game then: scripts run 4 to 5 times as fast, and their calls into your class 2 to 5 times. Scripts stay text, and nothing in your code changes.

In Unity: *Project Settings > WebAssembly*, tick *Fast JavaScript* or *Fast Lua* below *One class for all guests*, *Apply*. Each says there how many KB it adds. Give the component `Engines/quickjs.wasm` or `Engines/lua.wasm` of the package.

- **It is for that very file.** `ScriptHost` compares the SHA-512 of the engine with that of the one that the C# was made of, 2 ms on a PC. When your server sent another one, it is interpreted as without the tick, and the Console says so in the editor and in development builds. `module.WhySlow` has the same line for a log of your own.
- **An update of the package** brings the engine and its C# together. A server that sends the engine needs the new file for the new app: [which file for which app](new-version.md#a-new-version-of-the-app).
- **In a WebGL game take [the browser's engine](browser.md#scripts) instead:** 10 to 22 times as fast, for 24 KB.
- **The editor stays slow,** as do builds with Mono and those with the C++ configuration *Debug*. Such functions would take more of the thread's stack there than any limit knows. Measure on the device.
- **Steps stay about the same,** 0.9 to 1.3 times, so the limit that you found in the editor fits the phone.

Without Unity, compile `src/WasmCore` and `src/WasmCore.Guests` with the symbols `WASM_GUESTS`, `WASM_COMPILED` and `WASM_FAST_JAVASCRIPT` or `WASM_FAST_LUA`.

| One call from a script, IL2CPP on a PC | JavaScript | as C# | Lua | as C# |
|---|---:|---:|---:|---:|
| two numbers there, one back | 0.83 µs | 0.32 µs | 1.6 µs | 0.46 µs |
| a short text there and back | 1.7 µs | 0.69 µs | 1.9 µs | 0.71 µs |
| read a property | 0.65 µs | 0.25 µs | 0.88 µs | 0.30 µs |
| a record with three fields there | 9.0 µs | 1.7 µs | 6.6 µs | 1.8 µs |
| C# calls a function of the script | 1.7 µs | 0.70 µs | 3.2 µs | 1.3 µs |

A record costs as much as four to eleven calls with numbers, for each field crosses with its name. In a loop, give numbers.

**How much of the engine is C#.** The functions in which 99 % of the steps ran, in nine small games and in calls into a class. The last percent would double the size for nothing, and less than 99 saves few KB for much speed:

| Of the steps | JavaScript: KB | games | calls | Lua: KB | games | calls |
|---|---:|---:|---:|---:|---:|---:|
| 90 % | 117 | 3.5 | 2.2 | 127 | 3.7 | 3.0 |
| 95 % | 152 | 3.9 | 2.3 | 143 | 4.2 | 3.3 |
| 98 % | 189 | 4.1 | 2.7 | 166 | 4.6 | 3.4 |
| **99 %** | 201 | 4.5 | 2.8 | 176 | 4.9 | 3.4 |
| 100 % | 482 | 4.4 | 2.7 | 336 | 4.9 | 3.5 |

Times as fast, IL2CPP on a PC, and KB of the download. [How this was measured](research/2026-12-27-fast-scripts-with-one-tick.md#with-the-faster-quickjs). The Lua of 2026-12-28 needs no exceptions, and its row of 99 % is [171 KB and as fast](research/2026-12-28-a-new-project-with-scripts.md#speed); nobody measured its other rows again.

**Your own scripts may keep other functions busy.** Then build with `WASM_PROFILE`, play, write `instance.Profile()` into a file, and give it to [tools/to-csharp](../tools/to-csharp/README.md) with the engine. Attach your class before the instance is made, and the tick's one stays away. Scripts have to call your class in that time: a profile without calls leaves the way to C# interpreted.

One thing differs as C#: a script that calls itself some hundred times deep is stopped, as at a limit, and gets no error that it can catch. So call `Remember`. [How this was measured](research/2026-12-27-what-a-script-call-costs.md), and [again with the faster QuickJS](research/2026-12-27-quickjs-in-half-the-time.md#on-the-core-of-the-same-evening).

## Python

The engine is the CPython of python.org, so scripts have the whole language and 71 modules of its library, among them `json`, `re`, `dataclasses`, `enum`, `random`, `datetime` and `decimal`. [The report](research/2026-12-26-python.md) says why it is this one and what it costs. What to know:

- **It comes started.** The build runs Python's start once and writes the memory into the file ([tools/started](../tools/started)), so the game waits 14 ms and not half a second. For a smaller file that starts itself take `BARE=FILE`: 2,326 KB zipped, 360 ms. The file stands in the phone's memory beside the 6.3 MB.
- **`await` also works outside of a function.** A script waits there, and others go on. There is no `asyncio`. `create_task(coroutine)` begins a second one, and `await` on it gives its result.
- **An exception of C# is a `GameError`.** A wrong argument is a `TypeError`.
- **Scripts share one set of globals**, as in Lua. A script cannot import another one.
- **A member with a name that is a word of Python** gets a `_` behind it: `Pass` is `game.pass_()`. So does a field of a struct. In a dict the field keeps its plain name.
- **Scripts bring text and no compiled code.** `exec` and `eval` work. `marshal.loads` and `code.replace` are an error, because bytes that no compiler wrote can break Python for all scripts of its engine.
- **When the memory ends**, a script gets a `MemoryError` and the engine stays well. An endless loop stops at the fuel, as everywhere.
- **Give it 32 MB or more** in `Limits.Bytes`: it begins with 9. A file without its start needs 86 million steps of `Fuel` before the first script.
