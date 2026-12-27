# Ways to pass values between a game and its plugins

2026-12-27. The game is in the store and does not change. Its plugins and scripts do. The question: in which form should texts, lists and records cross, what does each form cost, and what happens when an old game meets a new plugin?

**Answer.** Keep the layout of WIT for compiled plugins. It is among the three fastest, the guest's side has no library, its size in the game is that of the class with `[Guest]`, and generators for the guest's side exist. Take no JSON, MessagePack, CBOR, Protobuf or FlatBuffers for calls: a library that reads them inside of the interpreter costs more than the whole call. For scripts there is a better way than ours: [a module that has the engine and the typed functions of the `.wit` file](#scripts-over-the-same-functions). It is faster in three of four calls, and the game needs only the half for plugins, 16 KB in place of 47.

## The same calls in ten forms

A number there and back, a text of 11 letters there and back, a list of ten records (a text, a whole number, a double) from C#, and one to C#. The plugin reads every field that it gets, and both sides compare what came. C# has for each form what a generator would write for these four functions: no tree of values, no reflection, one buffer for all calls.

| | A number | A text | Ten records from C# | Ten records to C# |
|---|---:|---:|---:|---:|
| WIT, a class with `[Guest]` | 72 ns | 0.47 µs, 48 B | 3.5 µs | 1.8 µs, 664 B |
| Our own bytes through one door | 130 ns | 0.33 µs, 48 B | 1.5 µs | 2.0 µs, 664 B |
| Handles, a call for each field | 63 ns | 0.28 µs, 48 B | 3.4 µs | 2.3 µs, 960 B |
| Handles as `externref` | 63 ns | 0.28 µs, 48 B | 3.4 µs | 2.5 µs, 960 B |
| FlatBuffers | 1.8 µs | 2.8 µs, 48 B | 21 µs | 25 µs, 664 B |
| FlatBuffers, not checked, read in place | 1.3 µs | 1.5 µs, 48 B | 3.0 µs | 22 µs, 0 B |
| Protobuf | 0.44 µs | 1.5 µs, 48 B | 25 µs | 14 µs, 1,408 B |
| MessagePack | 0.96 µs | 1.0 µs, 48 B | 27 µs | 8.7 µs, 664 B |
| CBOR | 1.6 µs | 2.8 µs, 48 B | 91 µs | 21 µs, 664 B |
| JSON | 4.1 µs | 1.6 µs, 48 B | 56 µs | 34 µs, 1,408 B |

`bench/formats.sh time`: IL2CPP code for Linux x64, `-O3`, stripping High, the best of 40 rounds of 500 calls in three processes. The loop of the plugin is in each number. The bytes are garbage for one call, counted by .NET, because IL2CPP has no exact counter; none are written where there are none. The guests: C for the first four, Rust with serde_json 1, rmp-serde 1, ciborium 0.2, prost 0.14 and flatbuffers 25 for the others.

| | C# in the game, High | Minimal | The plugin | Who makes the other side |
|---|---:|---:|---:|---|
| WIT, a class with `[Guest]` | the half for plugins | | 0.8 KB | wit-bindgen: Rust, C, C++, C#, Go, D, Zig, MoonBit |
| Our own bytes | 0.8 KB | 0.9 | 0.9 KB | nobody |
| Handles, or externref | 17.9 KB | 17.9 | 0.7 KB | nobody |
| FlatBuffers | 3.5 KB | 3.1 | 22 KB, 11 without the check | flatc |
| Protobuf | 1.7 KB | 1.6 | 18 KB | protoc |
| MessagePack | 2.3 KB | 2.0 | 37 KB | libraries for all languages |
| CBOR | 1.9 KB | 1.8 | 39 KB | libraries for all languages |
| JSON | 20.9 KB | 19.9 | 41 KB | in JavaScript already |

`bench/formats.sh size`: ARM64, `-Os`, bytes zipped, less the same program without that form. The program has the class with `[Guest]` in any case, so its half for plugins, 16 KB, is not in these numbers. Most of the handles' 17.9 KB is a `List` of a struct and a `Stack`, which IL2CPP compiles for this program alone; the tables of `GuestHost` would share theirs. JSON's 20.9 KB are .NET's own readers and writers of numbers.

**What the numbers say:**

- **The format is not the cost. The reader in the plugin is.** The plugin is interpreted and the game is compiled, so whatever the plugin has to decode is dear. In WIT's layout a record lies as C lays it out, and there is nothing to decode.
- **FlatBuffers reads in place, and still loses.** Its library checks each table before the first read, and builds a table field by field. Without the check it reads rows as fast as WIT does, and a plugin that reads what the game wrote may leave the check out. Writing stays slow.
- **Handles keep up**, also with lists of three fields, because a call takes only some 60 ns. They cost more code in the game. They are right for an object that stays in the game, which is what a class with `[Guest]` is. `externref` saves the call that gives a handle back.
- **WIT makes room for each text with a call of `cabi_realloc`.** That is why our own bytes bring ten rows in less than half the time. A plugin that calls thousands of times in a frame can take one block of bytes as `byte[]`, through the same class.

## Forms that somebody else defined

| | What it is | For a game that never changes |
|---|---|---|
| Plain numbers | functions with `i32` and `f64` | nothing to go wrong, and nothing to say with it. Texts need a second agreement |
| WIT and the canonical ABI | a file with functions and types; the layout is a standard | the file says what a game has. A new function is no problem, a new field is one: below |
| One door, `call(name, bytes)` | Extism, and most home-made bridges | the game never lacks a function by name, so all errors come late. What is in the bytes is a second agreement that no tool checks |
| Handles | our objects, and `externref` | each thing that can be asked is a function, so new questions are new functions |
| Shared records | both sides know the place of each field in one memory | the fastest, and the least forgiving: a new field moves the others |
| JSON-RPC over stdin and stdout | Javy, language servers | works with any language that has WASI and JSON. The game has to ship WASI, and each message costs what JSON costs |

## An old game and a new plugin

**A plugin that imports a missing function does not start.** That is WebAssembly's rule, and for a plugin that cannot do without it a good one: the event is not shown, and the log says which function was missing. For one that can, there are two ways:

1. `new Imports { MissingFunctionsTrap = true }` in the game, from the first release on. The plugin starts, and only the call of a missing function traps.
2. A function that says what is there, such as `game.has("showWindow")`. The plugin asks before it calls. This works for scripts too.

Both together are what we advise, and [docs/guests.md](../guests.md#leave-room-for-later) shows a class that does it. WIT has `@since(version = 1.2.0)` and versions of packages for the same question. They are for tools that check components when they are built; a plain module carries nothing of them, so the game would never see them.

**A record cannot grow.** A plugin counts bytes: `Offer { name, price }` takes 12 of them, and with a third field it takes 16. An old plugin then reads the second offer from the middle of the first one. Nothing traps, and the shop shows nonsense. So:

- Add a function with a new record. The old function stays.
- For what will grow for sure, use a list of names and values, or a `string` with JSON for that one value. It costs what the table above says, for one value and not for each call.
- `plugins/guests/grown.sh OLD.wit NEW.wit` tells you before your players do. It gives both files a version and asks `wasm-tools component semver-check`, which knows the rules. The third field is an error there, a new function is none. `test/Guests/run.sh` tries both.

Scripts have it easier: a record crosses with its names, and a new field is one that old scripts do not read.

**An old plugin and a new game** is the same question the other way round, for functions that the plugin offers. `new Shop(plugin, canLack: true)` starts with a plugin that lacks one, and `shop.Has(nameof(shop.Buy))` says so.

## Which blocks a game should ship

A game that never changes can only do what was put in. The [blocks for events](../../tools/scripts/docs/building-blocks.md) are our list. The rule behind it: **give what the game can do, and not how it is built.** `openScreen("shop")`, `give("gold", 5)` and `play("coin")` stay true for years. `GameObject.Find("Canvas/Shop/Button (3)")` is wrong after the next change of a scene.

**A door to any class by its name**, such as xLua's reflection, looks like the way never to lack anything. For us it is not:

- IL2CPP leaves out code that nobody calls. A door by name finds only what was kept, and what was kept is not known when the plugin is written. To keep everything would put all of Unity into the download.
- Whoever can change a script can then call `File.Delete` and read tokens. A class with `[Guest]` is a list of what is allowed; a door by name needs a list of what is forbidden, and such lists have holes.

So: many small blocks, each checked, and `has`. When a block is missing, an update brings it, and old games go on without that event.

## What a plugin offers to the game

New since this work: the other direction. C# writes the methods without bodies, and the generator writes them and the `.wit` file.

```csharp
[GuestExports("shop")]
public sealed partial class Shop
{
    public partial Offer[] Offers(int level);
}

Offer[] offers = new Shop(plugin).Offers(3);
```

[docs/guests.md](../compiled-plugins.md#call-what-a-plugin-offers) has the rest. Proof that the layout is the standard's: `test/Verifier` declares four methods for a finished program of 3 MB that verifies purchases, and all 764 answers are those of V8. Its calls were written by hand before.

**What it adds:** 3.4 KB to a game that already gives a class to plugins, or 1.5 at the stripping level Minimal, for the first class with four functions, and 0.6 KB for each further one. `bench/guest-size.sh`, ARM64, `-Os`, zipped.

**A list in each frame.** 1,000 positions that a plugin calculates, as three floats each:

| | Time, with the plugin's own loop of 3,000 steps | Garbage |
|---|---:|---:|
| `public partial Spot[] All(int frame);` | 44 µs | 12,024 B |
| the place of the list, read into an array that stays | 36 µs | 0 B |

The first way is one line. The second calls the same function and copies the numbers into an array that stays: `Spots` in `bench/programs/Formats.cs`. Take it when the garbage shows in the profiler.

## Scripts over the same functions

Today a script engine sends each call to C# as a row of bytes, and C# reads it. That half of the code costs 36 KB, because it takes values of any kind apart and says what is wrong with them.

The other way: the module has the engine, and a small bridge in C that calls the typed functions of the `.wit` file. `bench/programs/bridge.c` is such a bridge for the class of the measurement, written by hand as a generator would write it. For C# the whole thing is a plugin like others.

| One call of a script in QuickJS | Bytes to C# (today) | Typed functions |
|---|---:|---:|
| a number there and back | 4.2 µs | 2.8 µs |
| a text there and back | 9.3 µs | 7.1 µs |
| ten records from C# | 152 µs | 185 µs |
| ten records to C# | 114 µs | 29 µs |

`bench/guests.sh`, IL2CPP code for Linux x64, `-O3`, the best of 20 rounds of 500 calls in three processes. The bridge has 3 KB, today's 19. It lacks what the last rows of the next table say, so a finished one will be larger and a little slower.

| | Bytes to C# (today) | Typed functions |
|---|---|---|
| In the game | 47 KB for plugins and scripts | 16 KB, the half for plugins |
| A new engine | a file in C, and C# is ready | the module brings it. A game that never heard of Lua can run it |
| A new method of the class | the engine hears of it when it starts | the bridge is generated from the `.wit` file and built with the engine again |
| Errors for a wrong argument, `await`, objects that a script forgets, going back after a stopped script | done and tested | to be written, in the module |
| One engine file for all games | yes | no: each game has its own, 602 KB, 279 zipped |

**We propose to build this next**, as a tool that reads the `.wit` file and writes the bridge, and to keep today's half for scripts until it can do the same. The row about errors is most of the work. It can then change after the game is out, for it comes with the module.

## Not done

- The official C# libraries for these formats, in size and speed. What is measured here is C# written for four functions, which is the least that a format costs.
- Objects of the game as arguments of a function that a plugin offers.
- Phones.
