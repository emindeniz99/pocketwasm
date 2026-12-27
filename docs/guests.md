# One class for every guest

You write a class of the game once and mark it with `[Guest]`. Plugins in Rust, C, C++, Go and Kotlin can use it, and so can scripts in JavaScript, Lua and Python. A source generator writes the code while the game compiles, so nothing here uses reflection.

[samples/one-game](../samples/one-game) does the same thing with seven guests on one class: `shop.js`, `shop.lua`, `shop.py`, and plugins in Rust, C++, Go and Kotlin. All of them print the same lines. [The research page](research/2026-12-26-one-binding-for-all.md) says why it is built this way and what it costs.

## Turn it on

- **Unity:** tick *One class for all guests* in *Project Settings > WebAssembly*. The generator is in the package.
- **.NET:** reference `src/WasmCore.Guests` in place of `src/WasmCore`, and the generator as `samples/one-game/one-game.csproj` does.

Both set the define `WASM_GUESTS`. A game without it has nothing of this. With `WASM_NO_GUEST_PLUGINS` a game leaves out the half for compiled plugins, and with `WASM_NO_GUEST_SCRIPTS` the half for scripts. Plugins alone cost 16 KB zipped, scripts alone 36, both 47, and each further class with eight members about 1 KB.

## Write the class

```csharp
[Guest("game")] // what guests begin with
public sealed partial class Game
{
    readonly Hero ada = new Hero();
    public readonly TaskCompletionSource<int?> Window = new TaskCompletionSource<int?>();

    public int Gold { get; private set; } = 100;

    [GuestCanFail]
    public void Pay(int price)
    {
        if (price < 0 || price > Gold)
            throw new InvalidOperationException("not enough gold");
        Gold -= price;
    }

    public Offer[] Offers() => new[] { new Offer { Name = "sword", Price = 30 } };

    public Hero Find(string name) => ada;

    // The answer comes later.
    public Task<int?> Ask(string text, string[] buttons) => Window.Task;
}

// A struct is copied.
[Guest]
public partial struct Offer
{
    public string Name;
    public int Price;
}

// A class stays in C#.
[Guest]
public sealed partial class Hero
{
    public int Hp { get; private set; } = 40;

    public int Heal(int points) => Hp += points;
}
```

| Attribute | |
|---|---|
| `[Guest("game")]` on a class | guests begin with an object of it, under this name |
| `[Guest]` on a class or struct | guests get it from members of others |
| `[Guest("name")]` on a member | another name. Without it `HpMax` is `hpMax` in scripts and `hp-max` in the `.wit` file |
| `[GuestHidden]` on a member, or on `get` or `set` alone | no guest sees it. Members that are not public are hidden anyway |
| `[GuestExports("market")]` on a class | [the functions that a plugin offers](#call-what-a-plugin-offers) to the game |
| `[GuestCanFail]` on a method | an exception is an answer for compiled guests: `Result` in Rust. Scripts always get an error |

A type with `[Guest]` is `partial`, stands in no other type and is not generic. When a member cannot be given, the compiler warns with `GUEST002` and says why, and the other members work. `GUEST001` is an error, and its text says what to change.

**Classes that extend each other.** A guest that has a `Boss` can use what `Hero` offers, when both have `[Guest]`. A class between them without the mark is passed over, with a `GUEST002` for each public member of it. To hide a member, hide it where it first stands: the mark on an override alone is an error, because guests would still reach it through the class above.

| C# | Compiled guests (WIT) | JavaScript | Lua | Python |
|---|---|---|---|---|
| `bool` | `bool` | boolean | boolean | bool |
| `sbyte` to `uint` | `s8` to `u32` | number | integer | int |
| `long`, `ulong` (for scripts up to the largest `long`) | `s64`, `u64` | number up to 2^53, above that bigint | integer | int |
| `float`, `double` | `f32`, `f64` | number | number | float |
| `string` | `string` | string | string | str |
| `byte[]` | `list<u8>` | Uint8Array | string | bytes |
| `T[]`, `List<T>` | `list<T>` | array | table from 1 on | list |
| `int?`, and `string?` with `#nullable enable` | `option<T>` | null | nil | None |
| an enum | `enum` | its name: `"veryRare"` | its name | its name |
| a struct with `[Guest]` | `record` | object, a copy | table, a copy | an object with fields, a copy. For C# a dict or a dataclass does too |
| a class with `[Guest]` | `resource` | object of the game | userdata of the game | object of the game |
| `Task<T>`, `ValueTask<T>` | the plain `T`, and the plugin waits | promise | the line waits | `await` |

**An object in a struct.** `Hit { Hero Who; int Points; }` works. When only guests give the struct, they lend the hero, `borrow<hero>` in the `.wit` file. When C# gives it too, the hero in it belongs to the guest, and a guest that gives such a struct back gives its hero away. Scripts notice nothing of this.

**Defaults.** `Level(int? level = 5)` is 5 for a script that leaves the argument out, and null for one that writes `null` or `nil`. Where the type has no null, both give the default.

**A method called `Then`** needs another name for guests, `[Guest("next")]`: `await` in JavaScript asks each object for `then` and calls it.

**Not there:** delegates and events, dictionaries, `Span`, static members, generics, `ref` and `out`, indexers, and enums with `[Flags]`. For an event, give guests a method that asks, or call a function of the script from C#.

## Give it to a compiled plugin

```csharp
var host = new GuestHost(); // what C# keeps for this plugin
var plugin = new Instance(module, game.AddTo(new Imports(), host));
plugin.Call("sword");
```

**Each instance gets a `GuestHost` of its own,** the next version of a plugin too. A second instance with the host of the first is an error, for it could reach the objects of the first by their numbers.

A function that answers later needs `Begin` in place of `Call`, and `host.Update()` in each frame:

```csharp
Execution call = plugin.Begin("shop");

void Frame()    // in each frame, such as from Update of the object that has the plugin
{
    host.Update();
    if (call != null && call.RunFor(2))
        call = null;
}
```

In Unity, with the component: `b.Begin("shop", null)`, and `host.Update()` in an `Update` of yours. [Why no coroutine](../unity/README.md#saved-states-and-pausing).

**Several calls at a time.** While one call stands in the middle of its work, at the end of a `RunFor`, no other one of the same store may come in: it can stand in its `malloc`. `host.Update()` keeps answers back until then, a plain `Call` is an error, and a call that began earlier goes on when the newest has ended. A call that waits for an answer lets others begin.

When the task fails and the method has no `[GuestCanFail]`, `Update` throws its exception and the call of the plugin ends. When you stop a call that waits, its answer is thrown away.

**A plugin that such a thing happened to** goes on, when it exports its stack: add `-Wl,--export=__stack_pointer` for C and C++, and `RUSTFLAGS="-C link-arg=--export=__stack_pointer"` for Rust. A call that an exception, a trap or `Stop` ends leaves the plugin's own stack in its memory where it stood. C# puts it back when no call is open. Without the export some hundred or thousand of such calls use the stack up, so make a new instance after each. A component that `join.wasm` made plain has no such export. What the call had taken with `malloc` stays taken in either case.

**[One store or many](stores.md):** plugins of different people get a `Store` each.

**[A new version](new-version.md)** gets a `Store` and a `GuestHost` of its own. That page has the change from one to the other while the game runs.

**The files for who writes the plugin.** *Tools > WebAssembly > Write Files For Guests* in Unity writes `game.wit`, `game.kt`, `guest.kt`, `game.d.ts`, `game.d.lua` and `game.pyi`. Elsewhere set the define `GUEST_FILES` and call `WasmCore.Generated.GuestFiles.Write(folder)`. No finished game has them.

[wit-bindgen](https://github.com/bytecodealliance/wit-bindgen) 0.58 makes the guest's side of `game.wit`:

| Language | |
|---|---|
| Rust | `wit_bindgen::generate!({ path: "game.wit", world: "guest" });` |
| C | `wit-bindgen c game.wit`, then compile the files with wasi-sdk |
| C++ | `wit-bindgen cpp game.wit`, C++23 |
| Go | `wit-bindgen go game.wit`, then `go build -buildmode=c-shared "-ldflags=-checklinkname=0"` for `wasip1`. The plugin of the sample has 2.5 MB; Rust's has 21 KB, and C++'s 37 KB |
| C#, D, Zig, MoonBit | wit-bindgen has or names generators. Not tried here |
| AssemblyScript | wit-bindgen has no generator. A function that takes and gives only numbers needs one line by hand: `@external("guest:game/game", "gold") declare function gold(): i32;`. Not tried here |
| TypeScript with JZ | no generator either. It has [a build and a class `Script` of its own](../tools/scripts), or run the same script in QuickJS |

**Kotlin** needs no wit-bindgen: `game.kt` has the class, and `guest.kt` what all such files share. This is [the plugin of the sample](../samples/one-game/plugin/shop.kt):

```kotlin
import guest.GuestFailed
import guest.game.*
import kotlin.wasm.*

@OptIn(ExperimentalWasmInterop::class)
@WasmExport
fun shop() {
    for (offer in game.offers()) {
        try {
            game.pay(offer.price)
            game.log("bought ${offer.name}, ${game.gold} gold left")
        } catch (e: GuestFailed) {
            game.log("no ${offer.name}: ${e.message}")
        }
    }
    game.find("Ada")!!.use { hero ->
        if (game.ask("Heal ${hero.name}?", listOf("yes", "no")) == 0) hero.heal(50)
    }
}

fun main() {}
```

- **Compile all the files together** with Kotlin 2.5 for `wasm-wasi`: `plugins/guests/kotlin.sh shop.wasm game.kt guest.kt shop.kt` does it. Take Binaryen behind it, as that script does. Without it the plugin is twice as large and takes twice as long.
- **Close each object of the game**, best with `use { }`. Kotlin does not tell when one is gone, and a plugin may hold 10,000. A list of heroes is a list of objects to close. A hero that you give away in a struct is closed for you.
- **`[GuestCanFail]` throws a `GuestFailed`.** Arguments with a default can be left out.
- **The app gives it WASI** for some random bytes: `new Wasi().AddTo(imports, module)`. It has garbage collection and exceptions, or takes the file through [tools/lower](../tools/lower/README.md).
- **A call with numbers costs as much as in Rust, one with texts ten times as much:** 10 µs for a text both ways on a PC, for Kotlin's own memory is slow. So ask for a list once and not for each entry.
- **What the plugin offers:** `market.kt` has an interface `Market`. Set `market = object : Market { ... }` in `main`, and let the game run `main` before the first call, with `Wasi.Run(plugin)`. Throw a `GuestFailed` for an error.

**Java and Dart** have no such file. [The report](research/2026-12-27-kotlin-from-the-class.md) says what they would take. Until then name each function by hand, with numbers alone.

The result runs as a plain module, without `WASM_COMPONENTS`. `wasm-tools component new` makes a component of the same file, for other hosts. When you get such a component, [join.wasm](../plugins/components/join/README.md#without-this-class) with `--known` makes a plain module of it again, which takes your class. Our own `ComponentInstance` does not take one.

In C the names are long, such as `guest_game_game_pay`. A `#define` for each function that you use is friendlier than one more generator.

## Call what a plugin offers

A class with `[GuestExports]` is the other direction: you write the methods without a body, and the generator writes them.

```csharp
[GuestExports("market")]
public sealed partial class Market
{
    public partial Offer[] Offers(int level);

    [GuestCanFail]
    public partial string Buy(string name);
}
```

```csharp
var market = new Market(plugin); // an Instance
Offer[] offers = market.Offers(3);
string thanks = market.Buy(offers[0].Name);
```

- **For who writes the plugin** there is `market.wit`, written with the other files. It has `export market;` where `game.wit` has `import game;`. In Rust, `wit_bindgen::generate!` makes a trait of it, and Kotlin has the interface in `market.kt`.
- **For a module that exists already**, give the whole name of its interface: `[GuestExports("aprv:verifier/verify@0.2.0")]`. Then there is no file to write. `[GuestExports("")]` is for functions that stand in the world itself, as `export fetch: func(...)`. `test/Verifier` calls a program of 3 MB this way that nobody made for this engine. A component works too, after [join.wasm](../plugins/components/join/README.md#without-this-class) with `--known` made a plain module of it.
- **With `[GuestCanFail]`** the plugin gives a `result`, and its error is a `GuestFailed` in C#. The plugin goes on after it. A `WasmTrap` ends a plugin, as everywhere.
- **The constructor looks for each function**, and a missing one is an error there. `new Market(plugin, canLack: true)` is for plugins that are older than the game: ask `market.Has(nameof(market.Buy))` first.
- **The types** are those of the table above, without objects of the game and without `Task`. A plugin that waits for an answer inside of such a call ends in a trap; begin its function with `plugin.Begin` instead.
- **What the plugin gives is checked** like what it gives to a class with `[Guest]`. The limit `MostBytes` is that of the `GuestHost` that you can pass to the constructor.

Scripts do not need this: `scripts.Call("onHit", hero, 5)` in the next part calls any function of theirs.

## Give it to scripts

```csharp
var scripts = new ScriptHost().Give(game);
Imports imports = new Wasi().AddTo(scripts.AddTo(new Imports()), module); // QuickJS and Python ask WASI for the time
var engine = new Instance(module, imports);
engine.Call("_initialize"); // not for Python, which comes started
scripts.First(engine);

scripts.Run(File.ReadAllText("shop.lua"), "shop.lua");
object answer = scripts.Call("onHit", hero, 5); // a global function of the script
scripts.Update(); // in each frame: answers that came
```

`Run` gives the last value of the script, in Python that of its last line when it is an expression, `Call` what the function returns. An array of texts or of objects, such as `new[] { "a", "b" }`, is one argument; only an `object[]` is the list of them. A name with a dot works too: `Call("shop.open")` calls it with `shop` as `this` in JavaScript. For an enum, give its name as a text, and for a dictionary a `Dictionary<string, object>`. A script gives lists as arrays; a `Map` or a `Set` is an error.

**Numbers.** A whole number of Lua or Python is a `long` in C#, one with a point a `double`. JavaScript has one kind of number, always a `double` here, and a `BigInt` is a `long`. So `(double)scripts.Call("price")` works for JavaScript and is an `InvalidCastException` for `return 30` in Lua; `Convert.ToInt32(scripts.Call("price"))` works for all. What one script gives can go to another one, and 42 stays 42. In your classes with `[Guest]` the type of the member counts, and none of this matters.

**Errors.** A script's error is a `ScriptError` with the place in the script. `Printed` has what a script prints, and `Failed` the errors after an `await`, which belong to no call. Without a listener for `Failed`, the first of them comes out of the `Run`, `Call` or `Update` in which it happened. So does an exception of your own listener. The other scripts go on.

QuickJS and Lua lie ready in `plugins/guests/engines`, with [the notices](../plugins/guests/engines/LICENSES.md) for the credits of your game. `plugins/guests/build.sh` made them, and makes Python, on Linux x64: on Windows take WSL for that, on a Mac a container.

| | JavaScript | Lua | Python |
|---|---|---|---|
| Engine | QuickJS-ng 0.18, as `quickjs-wasi` 3.11 on npm has it, with our 19 KB joined to it | Lua 5.5.1 from lua.org | CPython 3.15.3 from python.org, some minutes and 500 MB the first time |
| File | 620 KB, 279 zipped | 295 KB, 107 zipped. `LUA_OPT=-Os` makes 235, 96 zipped | 8,614 KB, 2,994 zipped |
| Needs | WASI | the part *Exceptions* | WASI |
| Read, then started, on a PC | 7 and 6 ms | 4 and 2 ms | 41 and 14 ms |
| Memory that it writes at its start | 0.4 MB | 0.1 MB | 6.3 MB |
| Nine small games, geometric mean of their times | 122 ms | 32 ms | 59 ms |
| the same, its busy functions as C# by [tools/to-csharp](../tools/to-csharp/README.md) | 13 ms, 144 KB more in the app | 4.3 ms, 148 KB | 8.8 ms, 450 KB |
| Left out | | `io`, `os`, `package`, `debug`, `dofile`, compiled scripts | files, sockets, threads, `asyncio`, `ctypes`, `sqlite3`, `pip` |

**You come from MoonSharp or xLua?** [lua.md](lua.md) compares them, says when to keep them, and what to change in your scripts.

**As C#**, an engine runs seven to ten times as fast, and scripts stay text. One thing differs: a script that calls itself some hundred times deep is stopped, as at a limit, and gets no error that it can catch. So call `Remember`.

**Python** is the CPython of python.org, so scripts have the whole language and 71 modules of its library, among them `json`, `re`, `dataclasses`, `enum`, `random`, `datetime` and `decimal`. [The report](research/2026-12-26-python.md) says why it is this one and what it costs. What to know:

- **It comes started.** The build runs Python's start once and writes the memory into the file ([tools/started](../tools/started)), so the game waits 14 ms and not half a second. For a smaller file that starts itself take `BARE=FILE`: 2,326 KB zipped, 360 ms. The file stands in the phone's memory beside the 6.3 MB.
- **`await` also works outside of a function.** A script waits there, and others go on. There is no `asyncio`. `create_task(coroutine)` begins a second one, and `await` on it gives its result.
- **An exception of C# is a `GameError`.** A wrong argument is a `TypeError`.
- **Scripts share one set of globals**, as in Lua. A script cannot import another one.
- **A member with a name that is a word of Python** gets a `_` behind it: `Pass` is `game.pass_()`. So does a field of a struct. In a dict the field keeps its plain name.
- **Scripts bring text and no compiled code.** `exec` and `eval` work. `marshal.loads` and `code.replace` are an error, because bytes that no compiler wrote can break Python for all scripts of its engine.
- **When the memory ends**, a script gets a `MemoryError` and the engine stays well. An endless loop stops at the fuel, as everywhere.
- **Give it 32 MB or more** in `Limits.Bytes`: it begins with 9. A file without its start needs 86 million steps of `Fuel` before the first script.

**In an editor** `game.d.ts` types JavaScript and TypeScript, `game.d.lua` works with [LuaLS](https://luals.github.io), and `game.pyi` with [pyright](https://github.com/microsoft/pyright) and Pylance in VS Code. A wrong name or a missing check for null is a warning while you type. TypeScript takes any object with the same members for an object of the game; the call says what is wrong then.

For Python put `game.pyi` and `__builtins__.pyi` into the first folder of the project. pyright takes the second one for what all files know, so scripts import nothing. It also warns when `await` is missing before a call that answers later. It does not know `await` outside of a function, which works here. Write `async def main():` and `create_task(main())` when you want no wrong line there. The names of the types are there for annotations; a script that runs does not have them.

**Answers come in the order of the questions,** as many in one `Update` as have used the steps of one call, the store's `Fuel`. The others come in the next frames. An answer that begins always gets the steps of a whole call, so a frame can have up to twice as many.

**A script runs to its end** or to its first `await`, and is not cut into slices: the engine has one heap for all scripts. Set the store's `Fuel` to what a frame can bear.

**After a limit.** A script that runs for ever is stopped at the store's `Fuel`. The engine then stands in the middle of its work, and no script can run. Call `scripts.Remember()` once after your libraries are loaded, while no script runs: a stopped script takes the engine back to that moment, and the next one runs. Scripts that waited for an answer then still get it. While a call of another plugin in the same store waits, the engine cannot go back. It tries again in each `Update` and before the next script, and until then each script is an error that says so. With a store of its own for the engine this never happens. A function that calls itself without end is an error that the script can catch, and needs none of this.

**Save the start** when your libraries take long:

```csharp
Instance engine = new SavedStart(path, 1).Start(module, imports, () => new Store(), first =>
{
    first.Call("_initialize"); // not for Python
    scripts.First(first);
    scripts.Run(library, "library.js");
}, scripts.Use);
```

A script knows each member of your classes by a number, and these numbers are in the saved state. When the next version of your game has other members, `scripts.Use` refuses the state and the start runs anew. You have to raise the number of `SavedStart` only for a new library. The same holds for a state of `engine.Save()` that you keep yourself: `scripts.Use(Instance.Continue(state, module, imports))` ends in a `WasmTrap` then. A compiled plugin finds the functions of the game by their names. Its state has the numbers of the objects that it held, which mean nothing later, so save it while `host.Objects` is 0.

## Leave room for later

A game in the store does not change, and its guests do. So a class offers more than the first guest needs, and guests ask before they use it.

The [blocks for events](../tools/scripts/docs/building-blocks.md) are a list of what is worth offering. Each group is a small interface that the game implements or not, and `[Guest]` makes one binding of them for all languages. The interfaces are the game's side, and one class with `[Guest]` is the side of the guests:

```csharp
[Guest("events")]
public sealed partial class Events
{
    readonly IEventScreens screens;
    readonly IEventFacts facts;

    // game: implements the groups that it wants.
    public Events(object game)
    {
        screens = game as IEventScreens;
        facts = game as IEventFacts;
    }

    public bool Has(string what) =>
        what == "openScreen" ? screens != null
        : what == "language" && facts != null;

    [GuestCanFail]
    public bool OpenScreen(string name, string data) => Need(screens).OpenScreen(name, data);

    [GuestCanFail]
    public string Language() => Need(facts).Facts.language;

    static T Need<T>(T group)
        where T : class => group ?? throw new NotSupportedException("this game does not have it");
}
```

- **Do not put `[Guest]` on the class that implements `IEventViews`.** Its `ShowView` takes a delegate, which no guest can give, and it trusts what it gets: the limits stand in the host before it. Put those checks into your class for guests.
- **Never change a struct or an enum that players have.** A compiled plugin counts bytes, so a new field in `Offer` moves everything behind it, and an old plugin reads the wrong places without an error. It has a number for each name of an enum too. Add a method with a new struct, `OffersWithPictures()`. For things that will grow for sure, give a list of a struct with two texts, name and value. Scripts read a struct and an enum by their names, so a new one does not disturb them.
- **`plugins/guests/grown.sh OLD.wit NEW.wit` finds this mistake** before your players do. Keep the `game.wit` of each version that you publish, and let your build compare them. It asks `wasm-tools` whether a plugin for the old file runs on the new one.
- **A list of parts is an array of a struct** with `[Guest]`, and the part says in which other one it stands. A struct cannot contain itself.
- **All members are always there, and `Has` says which of them work.** A compiled plugin does not start when the game lacks a function that it imports, whether it asks or not. Give it `new Imports { MissingFunctionsTrap = true }`: it starts, and only a call of a missing function ends in a trap. A script starts in any case.
- `EventHost` of the sample does not use `[Guest]` yet. It gives its functions to scripts by name.

## What a guest cannot do

A guest is not trusted. It can call the members of the class and nothing else.

- **An object of the game is a number.** C# keeps a table for each guest and compares the type at each use. A number that the guest does not hold ends in a trap or, for scripts, in an error.
- **A script that forgets an object lets it go:** the engine's collector tells C#. C# counts how often it sent an object, so one that comes back at that moment stays. `MostObjects` is 10,000. When there are a quarter more, C# asks the engine to collect. If more than 10,000 stay, the call fails.
- **Scripts may wait for 10,000 answers at a time,** `MostQuestions`. One more is an error, and your method is not called.
- **What the arguments of a call take in C# is limited** by `MostBytes`, 16 MB. Lengths and places are checked before C# makes anything, and copies cost fuel.
- **A wrong value is an error with its place:** `pay: argument 1 should be a whole number from -2147483648 to 2147483647 and is a text`.

These stay your work:

- **Check numbers as if they came from the network.** `Pay(-5)` reaches your method.
- **The message of your exception reaches the script.** Put no paths or keys into it.
- **The browser's names, in an editor without a `tsconfig.json`.** TypeScript then takes the types of a browser, and a class that guests begin with as `name` or `event` stands there already. Set `"lib": ["es2022"]`, or take another name.
- **An exception costs a script or plugin 5,000 steps,** about the time that it takes.
- **The time that your method takes costs no fuel.** A method with a count as an argument needs a limit of its own.
- **Give an object only to the guest that may use all of it.** There are no rights within a class. Make a second class for scripts of players.

## The bytes between C# and a script engine

You need this for another engine, such as Ruby. C# stays as it is; the engine gets a file in C like [lua.c](../plugins/guests/lua.c) or [python.c](../plugins/guests/python/python.c), which includes [guest.h](../plugins/guests/guest.h).

A value is a byte for its kind, and then its content. Numbers have their lowest byte first.

| Kind | | Content |
|---|---|---|
| 0, 1, 2 | null, false, true | |
| 3 | whole number | 4 bytes |
| 4 | whole number | 8 bytes |
| 5 | number | 8 bytes, a double. For `Run` and `Call` JavaScript gives each number so |
| 6, 7 | text in UTF-8, bytes | length in 4 bytes, then the bytes |
| 8 | list | count in 4 bytes, then the values |
| 9 | object with names | count in 4 bytes, then a text without its kind and a value for each |
| 10 | record of a known type | the type's number in 4 bytes, then a value for each field in order |
| 11 | object of the game | its number and its type's number, 4 bytes each |

An answer begins with one more byte: 0 a value follows, 1 the text of an error, 2 the number of an answer that comes later, 3 the text of an error about a wrong argument.

| The engine exports | |
|---|---|
| `guest_start(at, length, sum)` | the names of all types and members, as text, and a sum of them. guest.h reads it |
| `guest_room(length)` | gives the place where C# may write so many bytes |
| `guest_run(at, length)`, `guest_call(at, length)` | runs a script, calls a function. Gives the place of the answer, with its length before it |
| `guest_done(number, at, length)` | an answer that came later |
| `guest_collect()` | collects, so that forgotten objects go |
| `guest_forget()` | the engine goes on from a saved state: the objects that it held are gone. Gives the sum that it started with |

| It imports from `guest` | |
|---|---|
| `call(object, member, at, length, room)` | uses a member. The answer stands in the place of the arguments. A length below zero: the engine makes room for so many bytes and fetches the answer with `answer(at)` |
| `drop(object, times)` | the engine lets go of an object that it got so many times. C# keeps it when it has sent it more often: then it is on its way again |
| `print`, `failed`, `seed` | a line, an error that no call of C# can give, a beginning for random numbers |

## Tests

`test/Guests/run.sh` sends each type both ways through Rust, C, Kotlin (when there is Java), JavaScript, Lua and Python, with modules that lie and 50,000 damaged values, and calls a function for each type that a plugin in Rust or Kotlin offers. Python takes minutes to build, so the tests say `LEFT OUT Python` until `WITH_PYTHON=1` allowed that once. `test/Verifier/run.sh` does so with 764 calls of a finished program and compares each answer with V8. `test/Guests/types/run.sh` asks TypeScript and LuaLS. `test/AttackGuests/run.sh` tries to break all of it: names that C# or a guest keeps for itself, endless recursion, handlers that throw. [What it found](research/2026-12-26-attacks-on-the-guests.md) is repaired. `test/Faults/guests.py` plants mistakes in the code and looks whether the tests find them.
