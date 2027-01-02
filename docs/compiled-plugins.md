# Your class in a compiled plugin

Plugins in Rust, C, C++, C#, Go and Kotlin use [a class of your game](guests.md) as if it were one of theirs. A tool writes their side, so nobody counts bytes. This page is for the programmer of the game and for who writes the plugin.

| You want | |
|---|---|
| to start a plugin with your class | [In the game](#in-the-game) |
| the files and the tool for your language | [In the plugin](#in-the-plugin), [Kotlin](#kotlin), [C#](#c-sharp) |
| to call functions of the plugin with texts and lists | [Call what a plugin offers](#call-what-a-plugin-offers) |
| a method whose answer comes later | [Calls that wait](#calls-that-wait) |
| one plugin for players who have an old version of your app | [One plugin for apps of different ages](#one-plugin-for-apps-of-different-ages) |
| what is left of a plugin after an error | [After an error](#after-an-error) |

## In the game

```csharp
var host = new GuestHost(); // what C# keeps for this plugin
var plugin = new Instance(module, game.AddTo(new Imports(), host));
plugin.Call("sword");
```

**Each instance gets a `GuestHost` of its own,** the next version of a plugin too. A second instance with the host of the first is an error, for it could reach the objects of the first by their numbers.

**Each plugin gets a `Store` of its own,** as above, where `Instance` makes one. To set its limits, give it one: `new Instance(module, imports, new Store(limits))`. [One store or many](stores.md) says when modules share one.

**[A new version](new-version.md)** gets a `Store` and a `GuestHost` of its own. That page has the change from one to the other while the game runs.

## In the plugin

**The files for who writes the plugin.** Choose a folder once with *Tools > WebAssembly > Write Files For Guests*, and Unity writes `game.wit`, `game.kt`, `guest.kt`, `game.d.ts`, `game.d.lua` and `game.pyi` after each compile that changes them. Below `Assets` it leaves out the two for Kotlin, which Unity would build into an Android app. Elsewhere set the define `GUEST_FILES` and call `PocketWasm.Generated.GuestFiles.Write(folder)`. No finished game has them.

[wit-bindgen](https://github.com/bytecodealliance/wit-bindgen) 0.64 makes the guest's side of `game.wit`:

| Language | |
|---|---|
| Rust | `wit_bindgen::generate!({ path: "game.wit", world: "guest" });` |
| C | `wit-bindgen c game.wit`, then compile the files with wasi-sdk |
| C++ | `wit-bindgen cpp game.wit`, C++23 |
| Go 1.27.1 or newer | `wit-bindgen go game.wit`, then `go build -buildmode=c-shared "-ldflags=-checklinkname=0"` for `wasip1`, and `wasm-tools component embed game.wit go.wasm -o shop.wasm`. Without the last one the game cannot say when a struct has changed. The plugin of the sample has 2.5 MB; Rust's has 21 KB, and C++'s 37 KB |
| C# | `wit-bindgen csharp game.wit -r native-aot`, and [a compiler that is a release candidate](#c-sharp) |
| D, Zig, MoonBit | wit-bindgen has or names generators. Not tried here |
| AssemblyScript | wit-bindgen has no generator. A function that takes and gives only numbers needs one line by hand: `@external("guest:game/game", "gold") declare function gold(): i32;`. Not tried here |
| TypeScript with JZ | no generator either. It has [a build and a class `Script` of its own](../tools/scripts), or run the same script in QuickJS |

In C the names are long, such as `guest_game_game_pay`. A `#define` for each function that you use is friendlier than one more generator.

**Java and Dart** have no such file. [The report](research/2026-12-27-kotlin-from-the-class.md) says what they would take. Until then name each function by hand, with numbers alone.

The result runs as a plain module, without `WASM_COMPONENTS`. `wasm-tools component new` makes a component of the same file, for other hosts. When you get such a component, [join.wasm](../plugins/components/join/README.md#without-this-class) with `--known` makes a plain module of it again, which takes your class. Our own `ComponentInstance` does not take one.

**In a new project of Unity** the engine has no WASI and no objects of its own. A plugin in Rust runs as it is, and so does one in C that uses no function of the system. Send the others through two tools before you put them into `Assets` or on your server. They copy a file that needs nothing:

```sh
node out/alone.mjs shop.wasm alone.wasm      # Go, Kotlin, and C++ with its library: puts WASI into the plugin
node out/lower.mjs alone.wasm shop-new.wasm  # Kotlin, and C++ with exceptions: takes out what a small app does not have
```

`plugins/languages/alone/build.sh out` and `tools/lower/build.sh out` of the repository make the two, with cargo. Or take the ticks *WASI*, *Objects* and *Exceptions*. The component *WebAssembly* gives the new file all that it asks for; without the component write `new Services().AddTo(imports)`.

## Kotlin

Kotlin needs no wit-bindgen: `game.kt` has the class, and `guest.kt` what all such files share. This is [the plugin of the sample](../samples/one-game/plugin/shop.kt):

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

- **Compile all the files together** with Kotlin 2.5 for `wasm-wasi`: `plugins/guests/kotlin.sh shop.wasm game.kt guest.kt shop.kt` does it. Take Binaryen behind it, as that script does. Without it the plugin is twice as large and takes twice as long. Leave `game.wit` beside `game.kt`: the script puts it into the plugin, so that the game can say [when a struct has changed](new-version.md#a-new-version-of-the-app).
- **Close each object of the game**, best with `use { }`: see [who lets go of an object](#who-lets-go-of-an-object). A list of heroes is a list of objects to close, and a hero that you give away in a struct is closed for you. **A property that gives an object is a function here:** write `game.boss().hp` and not `game.boss.hp`. The brackets show that the line opens an object. Without a `use` this holds the boss once, however often the line runs.
- **An exception that nobody catches arrives with its words:** `uncaught exception: guest.GuestFailed: not enough gold: 15`, in the `Message` of the `WasmTrap` and in its `Report()`. Those of its cause stand behind it. You write nothing for that.
- **`[GuestCanFail]` throws a `GuestFailed`.** Arguments with a default can be left out.
- **The app gives it WASI** for some random bytes: `new Wasi().AddTo(imports, module)`. It has garbage collection and exceptions. An app without these parts takes [the file of the two tools](#in-the-plugin).
- **A call with numbers costs as much as in Rust, one with texts four times as much:** 3 µs for a text both ways on a PC. Ask for a list once and not for each entry.
- **`Save` and saved starts do not take a plugin in Kotlin.** Its objects are the core's, and no state has them.

**What the plugin offers** is the interface `Market` in `market.kt`, for [the class below](#call-what-a-plugin-offers):

```kotlin
import guest.GuestFailed
import guest.market.*

object Shop : Market {
    override fun offers(level: Int) = listOf(Offer("sword", 30 * level, Rarity.Common))
    override fun buy(name: String) = if (name == "sword") "Thanks!" else throw GuestFailed("no $name")
}

fun main() { market = Shop }
```

Let the game run `main` before the first call, with `Wasi.Run(plugin)`. Without it the trap says that `market` has not been initialized.

## C sharp

[The rule of the website](../site/src/rule/event.cs) as a plugin in C# is 661 KB, 239 zipped, and runs in the smallest app. **Its compiler, NativeAOT-LLVM, is a release candidate** and comes from .NET's own server for experiments, 370 MB. Nobody has tried such a plugin on a phone. For a live game take a script or Rust.

1. Write the files for guests, and let `wit-bindgen csharp game.wit -r native-aot --out-dir plugin` make the C# of them.
2. Put your class beside them, and the project from [test/Rule/csharp](../test/Rule/csharp): `plugin.csproj` names the compiler, and `Join.cs` gives the long names short ones.
3. `dotnet publish` makes a component. It wants wasi-sdk 29, in `WASI_SDK_PATH`.
4. [join.wasm](../plugins/components/join/README.md#without-this-class) makes an ordinary module of it: `node join.mjs --known join.wasm plugin.wasm wasi2.wasm shop.wasm`.

[test/Rule/run.sh](../test/Rule/run.sh) does these steps one after the other. **Give it 64 MB,** `Bytes` of its `Limits`, or *Memory Megabytes* in Unity: with 32 it ends at its start, though it holds only 1 MB.

## One plugin for apps of different ages

This is the question for plugins in full. [The same for scripts, and what else helps with old apps](new-version.md#a-new-version-of-the-app) stands on one page for both.

Version 2 of your app has a new function, `Gift`. Half of the players still have version 1. The plugin asks before it calls, and one file is right for both:

| | |
|---|---|
| Rust | `if game::has_gift() { game::gift(5) }` |
| C | `if (guest_game_game_has_gift()) guest_game_game_gift(5);` |
| C++ | `if (game::HasGift()) game::Gift(5);` |
| Go | `if game.HasGift() { game.Gift(5) }` |
| Kotlin | `if (game.hasGift()) game.gift(5)` |

`game.wit` and `game.kt` have such a question for each member, and nobody writes them in C#. Make the plugin with the files of the newest app.

- **Whoever asks says that the plugin can do without it.** Nothing else has to be written down. A function that the plugin calls and never asks for is needed: an app without it does not start the plugin, and the error names the function.
- **A call without a look at the answer ends the plugin** in an old app: `nothing gives the function guest:game/game.gift. A plugin can ask for it first`. The compiler does not remind you, so try the plugin in the old app too.
- **A function of an object:** `Hero::has_fly()` in Rust, `guest_game_game_static_hero_has_fly()` in C, `game::Hero::HasFly()` in C++, `game.HeroHasFly()` in Go, `Hero.hasFly()` in Kotlin. It needs no object.
- **Do not add a member `HasGift` to a class that has `Gift`.** The plugin's `has_gift()` is then your function and no longer the question, and still compiles.
- **Compile the plugin as you release it,** with `-Os` or `--release`. Without that, a linker can leave all questions in the file, and then nearly every function counts as one that may be missing.
- **A whole new class:** ask for the function that gives the object, `has_boss()`. What the boss can do needs no question then.
- **Not a struct and not an enum.** With a new field in `Offer` the plugin does not start in an old app, whether it asks or not. Give the new thing a function and a struct of its own, `OffersWithPictures()`, and ask for that. [What each change does](new-version.md#a-new-version-of-the-app)
- **A class with both `Gift` and `HasGift`** has no question for `Gift`, because its name is taken. The `.wit` file says so. Import [`HAS-gift` by hand](doors.md#what-a-module-asks-the-app), or choose another name for the new one.
- **Ask where you need it,** and do not keep the answer in a saved state: the next app may say yes.

[The plugin of the tests](../test/Ages/rust/src/lib.rs) asks for one thing of each kind, and stands there in five languages.

## Who lets go of an object

A plugin holds each object of the game until it lets go, so C# keeps the object that long. A plugin may hold 10,000, `host.MaxObjects`, and one more ends its call.

| Language | |
|---|---|
| Rust, C++ | by itself, where the variable ends |
| Go | `defer hero.Drop()`. Go's collector would do it too, but it comes too late: a test that forgot one hero in each frame had 10,000 after 10,000 frames |
| Kotlin | `hero.close()`, or `use { }`. WebAssembly does not tell anybody when an object of Kotlin is gone |
| C | `guest_game_game_hero_drop_own(hero)` |
| scripts | nothing to do, their engine tells |

**The same object counts once**, however often a plugin asks for it. So a plugin that reads the boss in each frame and forgets to let go holds one object, not 10,000. A plugin that gets a new object in each frame has to let go.

**In Unity's editor and in development builds the Console warns** at a tenth of the limit: `a plugin holds 1000 objects of the game, and 990 of them are Hero out of game.find`. Outside of Unity the error output has it. `host.Warned` gives it to you instead.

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
- **The types** are those of [the table](guests.md#the-types), without objects of the game and without `Task`. A plugin that waits for an answer inside of such a call ends in a trap; begin its function with `plugin.Begin` instead.
- **What the plugin gives is checked** like what it gives to a class with `[Guest]`. The limit `MaxBytes` is that of the `GuestHost` that you can pass to the constructor.

Scripts do not need this: [`scripts.Call("onHit", hero, 5)`](script-host.md#run-and-call) calls any function of theirs.

## Calls that wait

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

## When the app goes to the background

A plugin that exports `app_event` hears of it in time to save, in each language and without a line in `game.wit`: [the numbers, and the rules](doors.md#what-the-app-tells-a-module). In Kotlin it is `@WasmExport("app_event") fun appEvent(what: Int)`, and in C and Rust as on that page.

## After an error

When the task fails and the method has no `[GuestCanFail]`, `Update` throws its exception and the call of the plugin ends. When you stop a call that waits, its answer is thrown away.

**The plugin goes on,** when it exports its stack: add `-Wl,--export=__stack_pointer` for C and C++, and `RUSTFLAGS="-C link-arg=--export=__stack_pointer"` for Rust. A call that an exception, a trap or `Stop` ends leaves the plugin's own stack in its memory where it stood. C# puts it back when no call is open. Without the export some hundred or thousand of such calls use the stack up, so make a new instance after each. A component that `join.wasm` made plain has no such export. What the call had taken with `malloc` stays taken in either case.
