# Your language

**PocketWasm does not care about the language.** Here is one rule in ten: a player with fewer than 1,000 coins pays 60 for the offer, and everybody else pays 120. `garden` is [a class of the game](guests.md), the same one for all of them.

TypeScript comes first in these guides, because your editor helps while you type, and because [the event panel](../tools/scripts/docs/idea-to-phone.md) speaks it too. All the same, take the one that you know.

| | Your server sends | Its engine, once | Guide |
|---|---:|---:|---|
| [TypeScript](../site/src/rule/event.ts), JavaScript | 450 bytes | 300 KB | [Your first script](../unity/first-script.md) |
| [Lua](../site/src/rule/event.lua) | 449 bytes | 108 KB | [The same in Lua](../unity/first-script.md#in-another-language), [from MoonSharp or xLua](lua.md) |
| [Python](../site/src/rule/event.py) | 468 bytes | 3 MB | [Python](script-host.md#python) |
| [Rust](../site/src/rule/event.rs) | 8 KB | none | [Your first plugin](../unity/first-plugin.md), [without the game](rust-plugin.md) |
| [C](../site/src/rule/event.c) | 14 KB | none | [Your first plugin](../unity/first-plugin.md) |
| [C++](../site/src/rule/event.cpp) | 15 KB | none | [In the plugin](compiled-plugins.md#in-the-plugin) |
| [Kotlin](../site/src/rule/event.kt) | 19 KB | none | [Kotlin](compiled-plugins.md#kotlin) |
| [C#](../site/src/rule/event.cs) | 239 KB | none | [C#](compiled-plugins.md#c-sharp) |
| [Go](../site/src/rule/event.go) | 714 KB | none | [In the plugin](compiled-plugins.md#in-the-plugin) |

Each name leads to the whole file: it reads the coins, fills a window, and sells three tulips when the player presses the button. Plugins and engines are zipped. A player downloads an engine once, and it runs all scripts of its language. [test/Rule](../test/Rule/run.sh) plays all of them in the smallest app and compares what the player sees, pays and gets.

### Scripts: text, and no compiler

TypeScript, and JavaScript too:

```ts
price = garden.coins < 1000 ? 60 : 120
```

Lua:

```lua
price = garden.coins < 1000 and 60 or 120
```

Python:

```py
price = 60 if garden.coins < 1000 else 120
```

### Plugins: a compiler makes a file of them

C#, and C in the same way with `garden_coins()`:

```csharp
price = Garden.Coins() < 1000 ? 60 : 120;
```

Rust:

```rust
let price = if garden::coins() < 1000 { 60 } else { 120 };
```

C++:

```cpp
price = garden::garden::Coins() < 1000 ? 60 : 120;
```

Kotlin:

```kotlin
price = if (garden.coins < 1000) 60 else 120
```

Go:

```go
price = 120
if garden.Coins() < 1000 {
	price = 60
}
```

**The rest of this page is for who chooses a language for plugins or mods,** with numbers. This core runs one small program that 22 tools compiled from 19 languages. Each prints the same text as in Node. The numbers are from 2026-12-26, with the newest release of each tool on that day. You have a finished program or a Kotlin module already? [A program with a main](net.md#a-program-with-a-main) runs it with six lines of C#.

## Pick one

| You want | Take | Why |
|---|---|---|
| Rules, events or a plugin, written by your own team | **Rust** | 82 KB with its library, less without; no garbage collector; exact types. It needs no optional part of the core |
| The same, and your team writes C or C++ | **C or C++** with [wasi-sdk](https://github.com/WebAssembly/wasi-sdk) or Emscripten | 18 to 30 KB for C, 170 to 280 KB for C++ with exceptions. Read about [old exceptions](#old-exceptions) |
| Mods from players who know JavaScript or Lua | **[QuickJS or Lua as one download](scripts.md)**, and scripts as text | 300 KB and 108 KB zipped with [the game's classes](guests.md), once for all scripts. A script starts without a compiler. Only Lua, or you come from MoonSharp or xLua: [lua.md](lua.md) names a faster one |
| Mods from players who know Python | **[CPython as one download](scripts.md)**, and scripts as text | 3.0 MB zipped, starts in 14 ms on a PC, and has the whole language. [The small Pythons](research/2026-12-26-python.md) lack too much of it |
| Known scripts in JavaScript, fast | **[JZ](../tools/scripts/README.md)** | it compiles the script itself: 42 KB, and the fastest of all here |
| A language like TypeScript, small files | **AssemblyScript** | 13 KB. Looks like TypeScript and is another language: no closures, for example |
| Small files and garbage collection | **MoonBit** (12 to 15 KB), **OCaml** (105 KB) | OCaml is quick here, MoonBit is a young language |
| Code that you share with an app | **Dart** (41 KB), **Kotlin** (97 KB), **Java** by TeaVM (29 KB), **Swift** embedded (247 KB) | they use the garbage collector of the core, and a small app runs the first three [without it](../tools/lower/README.md). Dart and Java need a file of C# from [plugins/languages](../plugins/languages/README.md) |
| Go | **TinyGo** (322 KB) | Go itself makes 2.5 MB and takes 27 ms to read |
| Plugins that also run in other programs | **[Extism](../plugins/extism/README.md)** in Rust | one kind of plugin for many hosts |

Leave these for a tool or an editor: Ruby (17 MB, 323 MB of memory), PHP (13 MB), Swift with its whole library (6 MB). They run, and they are too large to download into a game. Grain runs and takes about ten times as long as the other compiled languages.

**C#** suits a team that wants to replace rules in C# without a new version of the game. A plugin with [a class of your game](compiled-plugins.md#c-sharp) is 661 KB, 239 zipped, and the program below, which prints and sorts, 4 MB. Its compiler for WebAssembly is a release candidate.

**To run one:** [a program with a main](net.md#a-program-with-a-main) in .NET, or [in Unity](../unity/README.md#use). "Beside WASI" in the next table names the file of C# that some languages need too.

**To make one,** take the release build of the compiler and strip it. The commands for all languages stand in [test/Languages/run.sh](../test/Languages/run.sh), each in a function such as `build_kotlin`.

## The numbers

The program counts 20,000 words in a map, sorts them, throws and catches an error and prints some lines with letters outside of ASCII. "Time" is all of it, from reading the file to the last line, as IL2CPP code for x64 with `-O3` on one core of a cloud machine, one run. A cheap phone takes five to six times as long, by [what Kotlin took there](#on-a-cheap-phone). The parts are those that the module needs beside the plain core; [features.md](features.md) has the bytes of each.

**Take out what is for debuggers before you ship a file.** The table shows the sizes after `wasm-tools strip --all`. As they come, Python has 32,521 KB, Ruby 37,154, Swift 7,227, QuickJS 1,586, TinyGo 330 and Kotlin 195. The others have nothing to take out.

| | File, KB | Zipped, KB | Time, ms | Parts of the core | Beside WASI |
|---|---:|---:|---:|---|---|
| Rust 1.100 | 82 | 34 | 37 | none | |
| C, wasi-sdk 35 | 30 | 13 | 39 | exceptions, for `setjmp` | |
| C, Emscripten 7.0 | 18 | 9 | 42 | exceptions, for `setjmp` | |
| C++, wasi-sdk 35 | 284 | 76 | 22 | exceptions | |
| C++, Emscripten 7.0 | 172 | 65 | 21 | exceptions | |
| C++, Emscripten without `-fwasm-exceptions` | 199 | 67 | 61 | none | `Emscripten.cs` |
| Zig 0.17 | 60 | 25 | 80 | none | [plugins/wasi](../plugins/wasi/README.md) |
| Go 1.27 | 2,510 | 720 | 131 | none | |
| TinyGo 0.45 | 322 | 116 | 75 | none | |
| AssemblyScript 0.28 | 13 | 6 | 122 | none | `AssemblyScript.cs`, or its shim for WASI |
| Kotlin 2.5 | 97 | 37 | 101 | garbage collection, exceptions, SIMD | |
| Dart 3.14 | 41 | 15 | 99 | garbage collection, exceptions | `Dart.cs` |
| Java, TeaVM 0.17 | 29 | 13 | 56 | garbage collection, exceptions | `TeaVm.cs` |
| Scala.js 1.23 | 197 | 63 | 59 | garbage collection, exceptions, tail calls | functions that it writes in JavaScript for each program |
| MoonBit 1.0 rc3 | 15 | 7 | 61 | SIMD | |
| MoonBit, `wasm-gc` | 12 | 5 | 29 | garbage collection | `MoonBit.cs` |
| Grain 0.7 | 155 | 60 | 782 | tail calls | |
| OCaml 5.5 | 105 | 49 | 56 | garbage collection, exceptions, tail calls | |
| Swift 6.4, embedded | 247 | 106 | 42 | none | |
| Swift 6.4 | 5,580 | 1,621 | 117 | none | |
| JavaScript, JZ 1.0 | 42 | 20 | 28 | SIMD, exceptions | |
| JavaScript, Javy 9.1 | 1,359 | 532 | 305 | SIMD | |
| JavaScript, quickjs-ng 0.19 | 1,193 | 412 | 302 | none | |
| Lua 5.5 | 338 | 125 | 128 | exceptions | |
| PHP 8.2 | 13,164 | 4,121 | 517 | none | |
| Python 3.15, as published | 7,903 | 2,352 | 1,103 | none | its library as a file, 3 to 10 MB |
| Ruby 4.0 | 16,619 | 4,910 | 2,014 | none | |

### What each needs in your app

The two columns on the right are the one list of it. "Parts of the core" is about the module, and "Beside WASI" about functions that the language wants from somebody.

| In the table | An app with *Full* | An app with *Tiny* |
|---|---|---|
| parts: none | publish the file as it is | the same |
| parts: any others | publish the file as it is | [`lower.mjs`](../tools/lower/README.md) makes ordinary instructions of them |
| a file of C# beside WASI | copy it into the game before the release, or let [`alone.mjs`](../plugins/languages/README.md#a-plugin-that-needs-no-c-from-here) put the same into the plugin | `alone.mjs`, then `lower.mjs` |
| a program built for threads, in any language | `lower.mjs -memory`, unless the app has the tick *Programs for threads* | `lower.mjs -memory` |

**You need not look it up.** `lower.mjs -for "$PARTS"` knows what the app has and what the file uses. A file that the app runs comes out as it was, another one is translated, and when the app lacks something that nothing replaces, the error names it. `$PARTS` is [what the app says of itself](doors.md#what-the-app-says-of-itself).

### On a cheap phone

Kotlin on a Moto G Play 2024: monsters in a list, 100 of them move in each frame, and each one makes four small objects.

| ms | The core's own objects | Translated for a small app |
|---|---:|---:|
| 1,000 monsters, once in a frame, usual | 4.9 | 6.0 |
| the same, 95 of 100 below | 6.3 | 7.5 |
| **the longest pause for the collector** | 0.7 | **35** |
| 10,000 monsters, in a loop | 18 | 26 |
| the longest pause then | 7.7 | 143 |
| 20,000 words, the program of the table above | 544 | 816 |

So give a game that makes many objects in each frame the core's own collector, and use the translated form for plugins that are called now and then. Call each function once while the game loads: the first call took up to 12 ms. [All numbers](research/2026-12-26-what-a-frame-holds.md#kotlin-the-cores-own-collector-and-toolslower).

### Notes

- **WASI** is the interface through which a program reaches the system. Here it is the class [`Wasi`](net.md#a-program-with-a-main) of the core for programs that print and read the clock, and [plugins/wasi](../plugins/wasi/README.md) for programs with files.
- **C is slower than C++** in this table because its program formats each word with `snprintf`. Compare languages by an order of magnitude and not by a factor of two: each library does the work in its own way.
- **Scala.js** works in the test only. Its compiler writes JavaScript beside each module, so there is no one file of C# for all programs.
- **J2CL** was not tried, because it needs the build system Bazel. **js2** 0.71 made a module for this program that no engine accepts.

`test/Languages/run.sh` builds and runs all of them; its first lines say how.

## From the source to a call in the game

The same small plugin in five languages with garbage collection. It exports `damage(attack, armor)`, asks the game for `luck(most)`, keeps a list and prints a line. The sources are in [test/Languages/plugins](../test/Languages/plugins), and `test/Languages/run.sh plugins` makes these files and calls each of them 20,001 times, on both cores.

| Zipped, KB | For an app with every part | For a [small app](../tools/lower/README.md) | The app also needs |
|---|---:|---:|---|
| Kotlin | 43 | 38 | WASI |
| Java | 7 | 11 | `TeaVm.cs` |
| Dart | 9 | 19 | `Dart.cs` |
| OCaml | 25 | 33 | WASI |
| MoonBit | 3 | 5 | `MoonBit.cs` |

The C# files are in [plugins/languages](../plugins/languages/README.md). **A plugin that comes after the release needs none of them:** [`alone.mjs`](../plugins/languages/README.md#a-plugin-that-needs-no-c-from-here) puts the same functions into it, and WASI too. The files are 1 to 15 KB larger then.

A plugin in Kotlin can also take [a class of your game](compiled-plugins.md) with texts, lists, structs and objects. A generated file makes the functions, and you write none of the lines below for them.

### 1. Compile

**Kotlin**, [plugin.kt](../test/Languages/plugins/plugin.kt). `@WasmImport("game", "luck")` and `@WasmExport` name the functions. You need Java for the compiler:

```sh
npm install kotlin-compiler@2.5.0
curl -o stdlib.klib https://repo1.maven.org/maven2/org/jetbrains/kotlin/kotlin-stdlib-wasm-wasi/2.5.0/kotlin-stdlib-wasm-wasi-2.5.0.klib
kotlin="npx kotlinc-wasm -Xwasm-target=wasm-wasi -libraries stdlib.klib -ir-output-name plugin"
$kotlin -ir-output-dir library plugin.kt
$kotlin -Xir-produce-js -Xinclude=library/plugin.klib -Xir-dce -ir-output-dir .
```

**Java**, [Plugin.java](../test/Languages/plugins/Plugin.java), with `@Import` and `@Export` of TeaVM. Take [teavm.xml](../test/Languages/programs/teavm.xml) as `pom.xml`, write `Plugin` as its `mainClass`, and put the source into `src/main/java`:

```sh
mvn process-classes && cp target/gc/classes.wasm plugin.wasm
```

**Dart**, [plugin.dart](../test/Languages/plugins/plugin.dart). Without the option Dart 3.14 refuses `@pragma('wasm:import')` and `@pragma('wasm:export')` outside of its own library:

```sh
dart compile wasm --standalone -E--enable-experimental-wasm-interop plugin.dart -o plugin.wasm
```

**OCaml**, [plugin.ml](../test/Languages/plugins/plugin.ml) and [glue.wat](../test/Languages/plugins/glue.wat). wasm_of_ocaml exports nothing of your own, so the glue puts `damage` into a table that the game gives. You need `opam install wasm_of_ocaml-compiler` and Binaryen:

```sh
ocamlc -no-check-prims plugin.ml -o plugin.byte
wasm_of_ocaml compile --opt 3 --enable wasi glue.wat plugin.byte -o plugin.js
cp plugin.assets/code.wasm plugin.wasm
```

**MoonBit**, [plugin.mbt](../test/Languages/plugins/plugin.mbt) in a package whose `moon.pkg` says `pkgtype(kind: "foreign_library")`:

```sh
moon build --release --target wasm-gc
```

### 2. Translate, for a small app

Skip this when your app has garbage collection and exceptions. [tools/lower](../tools/lower/README.md#the-command) says how to get `lower.mjs`:

```sh
node lower.mjs plugin.wasm small.wasm
```

### 3. Call it

`Lowered.AddTo` is for the translated file; leave it out for the other one. Kotlin:

```csharp
var store = new Store(new Limits { Fuel = 50000000, Bytes = 64 << 20 });
var module = new Module(file);
Imports imports = Lowered.AddTo(new Imports()).Add("game", "luck", "i:i", c => random.Next(c.Int(0)));
new Wasi { Write = (stream, bytes) => Debug.Log(Encoding.UTF8.GetString(bytes)) }.AddTo(imports, module);
var plugin = new Instance(module, imports, store);
Wasi.Run(plugin);                                  // its main, which returns; the plugin stays
Function damage = plugin.Function("damage");       // keep it, and call it as often as you like
long all = damage.Call(12, 5);
```

What the others do in another way:

```csharp
// Java
var java = new TeaVm(store) { Print = (line, isError) => Debug.Log(line) };
var plugin = new Instance(module, java.AddTo(imports, module, file), store);
java.Run(plugin);

// Dart. It has a store of its own, and its int has 64 bits: "l:l" for luck.
var dart = new Dart(limits) { Print = line => Debug.Log(line) };
var plugin = new Instance(module, dart.AddTo(imports, module), dart.Store);
dart.Run(plugin);

// OCaml: as Kotlin, and the function is in the table.
var functions = new Table(store, 'r', 1);
imports.Add("game", "functions", functions);
Function damage = functions[0];                    // after the instance is made

// MoonBit: no WASI, and no main.
MoonBit.AddTo(imports, line => Debug.Log(line));
```

[Plugin.cs](../test/Languages/Plugin.cs) is the whole program for all five.

## Components

A component is a file with modules in it that says which texts, lists and records its functions take. C# makes nothing else, and Go and Python can. [One command](compiled-plugins.md#c-sharp) makes an ordinary module of it. The core runs them with [its part for the Component Model](components.md) and the plugin for WASI 0.2. That part adds 104 KB to a game's download, zipped, 82 without async and 72 without the check too. The same program there, measured in the same way:

| | File, KB | Zipped, KB | Time, ms | Memory, MB |
|---|---:|---:|---:|---:|
| C#, NativeAOT-LLVM 10.0 rc 1 | 4,020 | 1,208 | 63 | 55 |
| Go, TinyGo 0.45, `-target=wasip2` | 405 | 141 | 66 | 1.5 |
| Python 3.15, componentize-py 0.26 | 17,400 | 5,880 | 546 | 16 |

- **C#** takes 55 MB of memory for this small program. Look at that before you give it to a phone.
- **Python** names functions for sockets of WASI 0.2, which a game does not give. Set `ComponentImports.MissingFunctionsTrap`, and it runs as long as it does not call them. This way is smaller and twice as fast as `python.wasm` with its library as a file.

`test/LanguageComponents/run.sh` makes and runs the three.

## Old exceptions

WebAssembly had another form of exceptions before 3.0 (`try`, `catch`, `rethrow`). Browsers still run it, and the core refuses it with `illegal opcode: exceptions from before 3.0`. Many tools make it by themselves, so say what you want:

| Tool | Say |
|---|---|
| clang, wasi-sdk 35 | `-fwasm-exceptions -mllvm -wasm-use-legacy-eh=false`, and `-lunwind` for C++ |
| the same, for `setjmp` in C | `-mllvm -wasm-enable-sjlj -mllvm -wasm-use-legacy-eh=false -lsetjmp` |
| Emscripten 7 | `-fwasm-exceptions -sWASM_LEGACY_EXCEPTIONS=0`, and `-sSUPPORT_LONGJMP=wasm` for `setjmp` |
| Rust | nothing: without `panic=unwind` it makes none |

You have only the finished file? [Binaryen](https://github.com/WebAssembly/binaryen) translates it:

```sh
wasm-opt -all --disable-compact-imports --translate-to-exnref old.wasm -o new.wasm
```

`node lower.mjs old.wasm new.wasm` of [tools/lower](../tools/lower/README.md) does it as well, and the new file then needs no exceptions in the core at all.

Binaryen translated eight published files, among them MuPDF, Pyodide and DuckDB, in at most five seconds each, and the core reads all of the results. A program in C++ runs as fast as one that clang made in the new form.

## Files that other people published

We looked at the 213 `.wasm` files of 83 packages on npm. The core reads 166 of them as they are.

- 13 have old exceptions: translate them.
- 25 want threads. Most of these packages have a second file for one thread; take that. With the define `WASM_ATOMICS` the core loads these 25 as well, and in a small app those that `tools/lower` translated: [atomics.md](atomics.md).
- 9 have both. Translate them.

A file that the core can read may still want functions of its JavaScript. `new Module(file).ImportNames` lists them.
