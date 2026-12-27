# Kotlin, Java and Dart and a class with [Guest]

2026-12-27. A plugin in Rust or C gets the class of the game from wit-bindgen, and a script from `ScriptHost`. Somebody in Kotlin, Java or Dart had to name each function by hand and count bytes for a text. What exists for them, what would it take, and what does a call cost?

**In short: Kotlin has it now.** The generator writes `game.kt` beside `game.wit`, with all types of [guests.md](../guests.md), and the app gets one line of C# more, for speed. Java and Dart can have the same later: a trial of one text both ways works in each.

## What exists

| | |
|---|---|
| [wit-bindgen](https://github.com/bytecodealliance/wit-bindgen) | Rust, C, C++, C#, Go, D, Zig, MoonBit. No Kotlin and no Dart. It had Java by TeaVM and took it out, because nobody looked after it |
| [Kotlin/wit-bindgen](https://github.com/Kotlin/wit-bindgen) | a fork of Kotlin's makers with a folder `crates/kotlin`. No release, and its page does not say how to use it. I read its pages and did not run it |
| Kotlin's library 2.5 | `componentModelRealloc`, and every module exports `cabi_realloc` by itself |
| Dart 3.14 | `@pragma('wasm:import')` and, in the library `dart:_wasm`, a memory with loads and stores. Only with `--enable-experimental-wasm-interop` |
| TeaVM 0.17.1 | `@Import`, `@Export` and `Address` work with garbage collection of WebAssembly too. The memory comes from the host, and `TeaVm.cs` gives it |

## What a file for Kotlin needs

- **Room for arguments.** C# reads them before anything else of the plugin runs. So each call writes to the same place, and nobody frees anything.
- **Room for results.** C# asks for it with `cabi_realloc`. The plugin copies a text out and gives the room back.
- **An answer that comes later** has a place of its own, for other calls run meanwhile and end in any order. Kotlin 2.5 frees in any order.
- **Objects are a class with `close()`.** Kotlin does not say when one is gone. In a struct that the game gives too, an object goes away with the struct, and the class knows that it is closed.
- **An error is an exception**, `GuestFailed`, in both directions.
- **Names.** Kotlin's own words get a `_` behind them. What the file uses itself ends in `_0`, which no name of a game can.

The generator for it, `Kotlin.cs`, has some 750 lines as our formatter sets them, 530 without those that hold only a brace, and the 190 lines of `guest.kt`. That is somewhat more than the 600 that we had in mind. Two thirds of it are the values, and the rest is how Kotlin writes a class.

## What it costs

Unity's IL2CPP on x64, `-O3`, one core of a shared machine, the best of 40 rounds with 5,000 calls: `guests FOLDER time` in `test/Guests`. Two runs gave the same within 3%. These are the numbers after [the texts got three times as fast](#what-made-texts-three-times-as-fast), on the same day.

| µs for a call | Rust | Kotlin | Kotlin through tools/lower |
|---|---:|---:|---:|
| a number both ways | 0.05 | 0.05 | 0.05 |
| a text of 15 letters both ways | 0.7 | 2.9 | 3.3 |
| a list of three structs with 8 fields each, both ways | 7.0 | 19 | 20 |

A phone is some 3 to 6 times slower. Fifty texts both ways in a frame would take 0.4 to 0.9 ms there, an estimate.

### What made texts three times as fast

With the first `guest.kt` a text took 9.6 µs and the three structs 70. Steps for one call:

| | first | our own loops | and room of our own |
|---|---:|---:|---:|
| 15 letters to the game | 533 | 264 | 270 |
| 100 letters to the game | 3,301 | 1,274 | 1,279 |
| 15 letters from the game | 1,713 | 1,688 | 346 |
| 15 letters beyond ASCII, both ways | 4,613 | 2,463 | 1,122 |
| `"unit $i has ${i % 100} points"` to the game, of which 520 make the string | 1,372 | 964 | 966 |

- **Letters:** `x[i]` of a Kotlin string is a call with a cast for each letter. `guest.kt` goes over an array of them, and writes UTF-8 itself.
- **Room for results:** each piece from Kotlin's allocator costs 1,400 steps, for it keeps a list of all free places. C# asks for all pieces of a result, and then the plugin reads them all. So 4 KB serve again and again. While a call waits for an answer the room comes from Kotlin as before, for that answer can lie there while others run.
- **One line of C#:** Kotlin's library exports `cabi_realloc`, and nobody can put another one in its place. So `guest.kt` exports `guest_realloc`, and C# takes that one first. A game without the line runs the same plugin at the old speed. What the line weighs in the app is not measured.
- **Tried and left out:** four letters at a time. It took a tenth off long texts from the game and made each text to the game dearer.

| Zipped, KB | Kotlin | through tools/lower |
|---|---:|---:|
| a function that adds up a list | 8.7 | 13.0 |
| the same, and asks the game for a number | 8.7 | 13.1 |
| `shop.kt` of [the sample](../../samples/one-game): texts, structs, an object, an answer that comes later | 23 | 31 |
| the same shop in Rust, C++, Go | 8.5, 15, 716 | |

What a plugin does not use is not in it.

**Binaryen behind the compiler is worth it.** Kotlin's compiler puts nearly no function into another one. With `wasm-opt` the first test plugin went from 54 to 24 KB zipped, and a text from 4,900 steps to 2,200. Leave out its option `--fast-math`: with it `isNaN()` said false.

## What somebody does by accident

[The third look at the bindings](2026-12-27-bindings-by-accident.md) wrote plugins as somebody who means no harm. Three things were ours, and are repaired.

**`game.boss.hp` in each frame ended the plugin after three minutes**, for each read left an object open.

- **Nobody can tell when an object of Kotlin is gone.** The compiler refuses a reference as an argument of an import and as an argument or result of an export: `unsupported '@WasmImport' and '@WasmExport' parameter type 'Any'`. So the plugin can hand its object neither to the core's collector nor to a browser's `FinalizationRegistry`. WebAssembly itself has no weak reference.
- **The same object gets the same number now**, with a count, as scripts had it. No number comes a second time for another object, so one out of an old state means nobody. 30,000 reads of one sword without `close` leave one object in Rust, C, Go and Kotlin.
- **New objects in each frame still have to be closed.** Go was the surprise: wit-bindgen gives its objects to Go's collector, and that one did not come once in 10,000 frames that made one object each. So Go needs `Drop()` as C does.
- **A property that gives an object is a function in Kotlin**, `game.boss()`, with "close it" in its comment. A development build warns at a tenth of the limit, with the class and the member that gave most of them.

**An exception had no words.** Now `guest.kt` exports `guest_words`. When an exception leaves the plugin, C# calls that function, it calls the import `guest.again`, and C# throws the same exception out of it. Kotlin catches it as its own and writes down the text and those of its causes, 1,000 letters at most. This works for each `@WasmExport` of the plugin, and in the middle of a call that waits. When no steps are left for it, the trap comes without words. `tools/lower` makes the same out of it for apps without exceptions: there the module does all of it, and the import takes the place of the text.

**`Save` named a table and something outside of the module.** Now it says that objects with garbage collection are in no saved state.

| It costs | |
|---|---:|
| the app, plugins alone, ARM64, `-Os`, zipped, High and Minimal | 1.2 KB more in both |
| the app, plugins and scripts | 0.7 and 0.8 KB more |
| `shop.kt`, zipped | 22.8 to 23.0 KB |

The speed of calls is as before: a call that gives ten structs takes 0.5% more instructions, counted with valgrind on x64, and the main loop runs the same ones.

Not tried: the browser's engine in a WebGL game (`WASM_BROWSER`). There an exception that nobody catches comes without words, as before.

## How it is tested

`test/Guests` asks a plugin in Kotlin what it asks the one in Rust: more than 200 checks with every type both ways, errors, objects, answers that come later, 100 calls by turns in random slices, and what the plugin offers. It runs twice, plain and through `tools/lower`, on .NET and as IL2CPP code. The lines for Kotlin on [the page](../compiled-plugins.md#kotlin) are compiled and run out of the page itself. `test/AttackGuests` compiles the files for 73 classes with nasty names. `test/Faults/guests.py -name Kotlin` plants 20 faults, and all are noticed.

## What Java and Dart would take

One text both ways, written by hand, against the class `Kinds`, on .NET 10:

| | Steps | µs | What is in the way |
|---|---:|---:|---|
| Kotlin, the first generated file | 2,200 | 7.5 | |
| Dart | 2,400 | 8.4 | the option is an experiment, and `dart:_wasm` is a library for Dart's makers. Each version can change it |
| Java, TeaVM | 3,600 | 14 | someone has to own a part of the memory that TeaVM also uses. UTF-8 pulled in a function for JavaScript that `TeaVm.cs` does not give; nothing called it |

- **Neither needs C# in the app.** Each needs a generator like `Kotlin.cs`, some 500 to 700 lines. The layout of values could be shared, a third of it.
- **Java** has no unsigned numbers and no type that says null, so `uint` would be a `long`, and `int?` an `Integer`.
- **Dart** has no numbers but `int` and `double`, so the file has to look whether a `byte` fits.
- **Recommendation: wait** until somebody writes a plugin in one of them. Dart first when its option is no experiment any more.

Not tried: Gradle, Kotlin before 2.5, a phone, and `wasm-tools component new` on a plugin in Kotlin.
