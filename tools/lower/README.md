# tools/lower: modules of WebAssembly 3.0 for a small app

An app can leave out garbage collection, exceptions, SIMD and the like, and its download gets some 40 KB smaller. This tool changes a module that needs them into one that does not. Run it where you publish your modules: you translate a plugin in Kotlin once, and the phones get the finished file.

| IL2CPP on x64, `-O3` | the core's own objects, ms | translated, ms | times as slow |
|---|---:|---:|---:|
| Kotlin | 97 | 116 | 1.2 |
| OCaml | 50 | 62 | 1.2 |
| MoonBit | 29 | 36 | 1.2 |
| Java (TeaVM) | 54 | 57 | 1.1 |
| Dart | 82 | 114 | 1.4 |
| 2 million small objects and nothing else | 146 | 204 | 1.4 |

**On a cheap phone a small game in Kotlin took 1.2 to 1.5 times as long in a frame.** The collector stopped it for up to 35 ms there with 1,000 objects that stay. Since then C# collects, and on the machine of this table that pause went from 6 to 0.2 ms. The phone has not run the new one yet. [How a frame looks there](../../docs/research/2026-12-26-what-a-frame-holds.md#kotlin-the-cores-own-collector-and-toolslower)

Each language ran the same program, which counts and sorts words. The numbers are the best of 60 runs on 2026-12-26, translated on a core without the parts that the tool replaces. [How it works, vectors, and the other way that we tried](../../docs/research/2026-12-26-lowering.md).

## Do you need it?

Ask the tool: it says `needs nothing` and copies a file that runs as it is. Languages with objects of their own need it for an app with *Tiny*, and so do C++ with exceptions, programs for threads, and files that somebody else built with SIMD, several memories or addresses of 64 bits. Most others do not. [What each language needs](../../docs/languages.md#what-each-needs-in-your-app) has all of them. The tool takes [old exceptions](../../docs/languages.md#old-exceptions) too, which no app runs itself.

An app that has these parts anyway runs such a module faster without the tool.

[From the source to a call in the game](../../docs/languages.md#from-the-source-to-a-call-in-the-game) shows the whole way for Kotlin, Java, Dart, OCaml and MoonBit. A program in Dart takes no arguments in a small app: give them to it with a function of the game.

**Scala.js stays out.** Its compiler writes functions in JavaScript for each program, and somebody would have to write them again in C#, for an app with or without a collector.

## From a Kotlin file to a call in the game

You need Java 17 or newer, Node 18, the .NET SDK 10, and cargo with the target `wasm32-unknown-unknown`. `WASM` is your clone of this repository. Once:

```sh run
npm install kotlin-compiler@2.5.0
curl -fsSLo stdlib.klib https://maven-central.storage-download.googleapis.com/maven2/org/jetbrains/kotlin/kotlin-stdlib-wasm-wasi/2.5.0/kotlin-stdlib-wasm-wasi-2.5.0.klib
$WASM/tools/lower/build.sh lower
```

The plugin asks the game for the coins, keeps a list of objects, and throws an exception:

```kotlin shop.kt
import kotlin.wasm.WasmExport
import kotlin.wasm.WasmImport

@WasmImport("game", "coins")
external fun coins(): Int

class Offer(val name: String, val price: Int)

val offers = mutableListOf(Offer("sword", 120), Offer("shield", 80), Offer("potion", 15))

/** The dearest offer that the player can pay, or 0. */
@WasmExport
fun best(): Int = offers.filter { it.price <= coins() }.maxByOrNull { it.price }?.price ?: 0

@WasmExport
fun raise(percent: Int): Int = try {
    require(percent >= 0) { "only up" }
    for (i in offers.indices) offers[i] = Offer(offers[i].name, offers[i].price * (100 + percent) / 100)
    offers.size
} catch (e: IllegalArgumentException) {
    -1
}
```

Three commands for each new version. Kotlin makes a library first, then the module, and the last line translates it:

```sh run
kotlinc="bash node_modules/kotlin-compiler/bin/kotlinc-wasm -Xwasm-target=wasm-wasi -opt-in=kotlin.wasm.ExperimentalWasmInterop -libraries stdlib.klib -ir-output-name shop"
$kotlinc -ir-output-dir library shop.kt
$kotlinc -Xir-produce-js -Xinclude=library/shop.klib -Xir-dce -ir-output-dir module
node lower/lower.mjs module/shop.wasm shop.wasm
```

A game in .NET that calls it:

```sh run
dotnet new console -o game
dotnet add game reference $WASM/src/PocketWasm/PocketWasm.csproj
```

```csharp game/Program.cs
using PocketWasm;

int coins = 100;
Imports imports = Lowered.AddTo(new Imports()).Add("game", "coins", ":i", c => coins);
// Kotlin wants some random bytes for its maps. A game that has the class Wasi says new Wasi().AddTo(imports, module) here.
imports.Add("wasi_snapshot_preview1", "random_get", "ii:i", c =>
{
    c.Spend(c.Int(1));
    var bytes = new byte[c.Int(1)];
    new Random().NextBytes(bytes);
    c.Memory.Write(c.Int(0), bytes);
    return 0;
});
var shop = new Instance(new Module(File.ReadAllBytes("shop.wasm")), imports);
Console.WriteLine($"best: {shop.Call("best")}");
Console.WriteLine($"raised: {shop.Call("raise", 50)}, best: {shop.Call("best")}");
Console.WriteLine($"lower: {shop.Call("raise", -5)}");
```

`Ticks` builds the core without garbage collection, typed references, exceptions and SIMD, as a small app has it:

```sh run
dotnet run --project game "-p:Ticks=WASM_NO_GC%3BWASM_NO_FUNCTION_REFERENCES%3BWASM_NO_EXCEPTIONS%3BWASM_NO_SIMD%3BWASM_NO_RELAXED_SIMD"
```

```text
best: 80
raised: 3, best: 22
lower: -1
```

**In Unity** put the new `shop.wasm` below `Assets`, or on your server. In *Project Settings > WebAssembly* *Tiny* has all that it needs but WASI, for the random bytes and `println`: take that tick, or put WASI into the plugin with [`alone.mjs`](../../plugins/languages/README.md#a-plugin-that-needs-no-c-from-here) before you translate it. The component does the rest, and you call it:

```csharp
plugin.Imports.Add("game", "coins", ":i", c => coins);      // in Awake
int best = (int)plugin.Call("best");                        // when the module has started
```

## The command

You need Node 18, and once cargo with the target `wasm32-unknown-unknown`:

```sh
tools/lower/build.sh out
```

```sh
node out/lower.mjs -map plugin.wasm small.wasm
```

**`-for "$PARTS"`** makes it for one app, whose [`Module.Parts`](../../docs/doors.md#what-the-app-says-of-itself) is that text. What this app runs itself stays: Kotlin for *Full* comes out as it was. When the app lacks anything that the file uses, all of it is translated. So a program for threads becomes an ordinary module for *Full* too. An app without a part that the new file wants ends in an error such as `this app has no lower`.

It takes a quarter of a second for Kotlin's 195 KB, and the same file comes out each time. Sign or check the new file, not the old one.

- **`-map`** writes `small.wasm.map`. Keep it beside `plugin.wasm`: [tools/where.mjs](../where.mjs) then leads from a trap in the new file to the place in the old one, and to the line of the source when that has a map of its own. The names of functions stay in the module, so `Report()` says the same as before.
- **`-room 64`** sets how many megabytes each memory of the module may grow to when it needs objects or has several memories. Without it that is 4 in front of objects and 32 in front of another memory. Languages with objects use their memory only for texts that go in and out and for files: give a plugin that reads a file of 10 MB `-room 16`. The room counts against `Limits.Bytes`, and takes no memory in the phone until somebody writes there.
- **`-hide`** takes a module that offers things which the game cannot see: a second memory, a table of objects, a function that takes an exception. `wasm-merge` leaves such exports behind. Without `-hide` the tool refuses the module and says which it is.

- **`-memory`** lets a module bring the memory that it would import. Programs for threads import theirs, and then the game has to make it: with this option it does not. The start of a thread, `wasi.thread-spawn`, gives -1 then without a function of the game, so the program does the work itself or says that it cannot. Leave it out when the game runs the threads, because they are instances that share the memory.

### Two modules that belong together

Two translated modules cannot catch each other's exceptions or read each other's objects. Make one of them first, with `wasm-merge` of [Binaryen](https://github.com/WebAssembly/binaryen). The names behind the files are those by which they import each other:

```sh
wasm-merge -all --disable-custom-descriptors base.wasm base plugin.wasm plugin -o both.wasm
node out/lower.mjs both.wasm small.wasm
```

### Programs for threads

Atomic instructions become ordinary ones, because a store runs one thing at a time, and a shared memory becomes one that is not shared. Locks, `Once` and counters then cost the app nothing. An address that is not a multiple of its size is a trap, as the proposal says.

**Waiting is the one thing that a module cannot do itself**: it cannot stop its own call, and has no clock. So `memory.atomic.wait` that really has to wait, and `memory.atomic.notify` in a memory that others see, call the game's function `lower.wait`. `Lowered.AddTo` gives it. What such a call does is the same as in an app with `WASM_ATOMICS`: [who wakes it, and what happens without `Begin`](../../docs/atomics.md). `wasi.thread-spawn` says that no thread starts, unless the game gives its own function.

For the component of the Unity package, translate with `-memory`, and call what may wait with `plugin.Begin`.

### Stack switching

`cont.new`, `resume`, `suspend` and the others become calls of the [six functions of `Stacks`](../../docs/stacks.md), which every app has that does not set `WASM_NO_STACKS`. The component of the Unity package gives them to a module that wants them, and another game with `new Stacks(store).AddTo(imports)`. No compiler made these instructions in December 2026.

An exception that leaves a translated module ends in the trap `unreachable`, and its lines begin with `lower.uncaught_exception`. A plugin with [your class in Kotlin](../../docs/compiled-plugins.md#kotlin) says its words too: the tool knows the import `guest.again` and the function `guest_words` of `guest.kt`.

## In the game

Kotlin and the others with objects want one line, which the component of the Unity package has. It is 8 KB of a download (ARM64, `-Os`, stripping High and Minimal), which `WASM_NO_LOWERED` takes out. `WASM_NO_PIECES` takes it out too, for it needs memory in pieces:

```csharp
Imports imports = Lowered.AddTo(new Imports());
```

Exceptions, SIMD, tail calls and memories alone want nothing. A program for threads wants the line only when it can wait.

**An object of the module is a number for C#.** The module's collector sees what its running functions hold, also those of paused calls. It cannot see your variables, nor the arguments of a call from `Begin` that did not run yet. Tell it what you keep between two calls:

```csharp
long hero = plugin.Call("hero");
long held = plugin.Call("lower.hold", hero);    // keep this number too
plugin.Call("rename", hero);
plugin.Call("lower.release", held);
```

**An object of C# goes in and out as in a large app.** `store.Reference(sword)` gives the number for an `externref`, and `store.Object(number)` the object. It stays as long as the module has the number in a variable, a global or a table. `Save` refuses a state with such a number in it.

Do not make C# of a translated module's objects: [tools/to-csharp](../to-csharp/README.md) leaves each function of such a module to the interpreter, because the collector does not see variables of C#.

An object that a module turned into an `externref` lives as long as its instance. The game gets a number for it that only the same instance can turn back; `store.Object` gives null. Objects of your game are not touched by this: a class with `[Guest]` gives the module numbers, which are no references.

**A collection stops the module for a moment**, about 0.2 ms with 1,000 objects that stay and 1.5 with 10,000 on the machine of the table above, and some five times as long on a cheap phone. It comes after each megabyte of new objects. While a loading screen is up you can have it at once: `plugin.Call("lower.collect")`.

**Give a module of strangers a store of its own**, as always. The collector reads the registers of all calls in a store, so a hostile module can find out numbers that its neighbours hold. [One store or many](../../docs/stores.md) has the rest.

### On the phone

`lower.wasm` runs on the smallest core too, for a game that lets its players load modules. It is 340 KB zipped, and takes 40 to 470 ms for a file of 12 to 284 KB on the machine of the table above. A Moto G Play 2024 took 0.8 s for 119 KB and 1.3 s for 194 KB with the tool of the day before, which was 15% slower, and made the same file. Translate a file once and keep it.

`CARGO_PROFILE_RELEASE_OPT_LEVEL=3 tools/lower/build.sh out` makes a tool that takes a quarter less time and is 459 KB zipped.

```csharp
static byte[] Lower(byte[] tool, byte[] module)
{
	var one = new Instance(new Module(tool), null, new Store(new Limits { Bytes = 256 << 20, Fuel = 50000000 + 3000L * module.Length }));
	ReadOnlySpan<byte> At(long two) => one.Memory.Read(one.Memory.ReadInt((int)two), one.Memory.ReadInt((int)two + 4));
	try
	{
		one.Memory.Write((int)one.Call("room", module.Length), module);
		return At(one.Call("lower", module.Length, 0, 0, 0)).ToArray();    // -room in pages of 64 KB, 0 for the usual; 1 for -hide and 2 for -memory; no map
	}
	catch (WasmTrap e) when (e.Kind == TrapKind.Trap)
	{
		throw new WasmTrap(e.Kind, Encoding.UTF8.GetString(At(one.Call("said"))), e);
	}
}
```

## What it cannot do

Every other module of WebAssembly 3.0 can come to a small app, and so can one with threads, stack switching, wide arithmetic, compact imports, pages of 1 byte or `memory.discard`. An app that is in the shops needs nothing new for the rows that say "not built": a later version of the tool can do them.

| What | Why | What to do |
|---|---|---|
| Two modules that share objects, exceptions, continuations, a constant with a reference, or one of several memories | each has its own numbers for them | [make one module of them](#two-modules-that-belong-together) before |
| A function for the game that takes or gives an exception | the game has no such value | `-hide` leaves the function out |
| More than 4 GB of memory | no phone has it, and the core neither | |
| `func.new`, which makes functions while the module runs | not built: no compiler writes it. An app of today has what it takes: [`wasm.join`](../../docs/doors.md#webassembly-that-a-plugin-makes) takes the new bytes with a module around them that the tool knows before. The bytes themselves nobody translates, so they have to be what the app runs, with one memory and without objects | call `wasm.join`, or the define `WASM_PROPOSALS` in an app with objects |
| A component | it is several modules and a list of what goes where | [make one module of it](../../docs/publish-component.md) before |
| A vector that the game gives as a global | the core of a small app has no vectors | give it in the memory |
| Custom descriptors, half precision and other proposals | the core does not have them either | |
| A table or a filled array of exceptions, an exception that carries another one | not built: no compiler makes them | |
| Stack switching beside a table that the module imports | not built: `Stacks` looks into the first table, and that is the imported one | export the table instead |
| A table with more than 100,000 first values that are not null, or more than 65,536 variables with objects | not built: nobody had one | |

Two things come out a little different:

- A tail call in a circle through a table that the module writes to becomes a call, and needs depth.
- When a module says another type for a function of the game, nobody notices it when both types look the same without objects.

## Tests

`test/Lower/run.sh` runs the official tests, and those of the core itself, on a core without any of these parts, after the tool translated them: 62,091 pass. 106 fail for a reason that stands in `known.txt`, most of them because two modules share a memory or a type, and 216 were left out because the tool refuses their module. It also compares random modules with V8, and damages modules. `test/Lower/faults.py` plants 110 faults in the tool and in its side of C#, and a test notices each.
