# tools/lower: modules of WebAssembly 3.0 for a small app

An app can leave out garbage collection, exceptions, SIMD and the like, and its download gets some 40 KB smaller. This tool changes a module that needs them into one that does not. Run it where you publish your modules: you translate a plugin in Kotlin once, and the phones get the finished file.

| IL2CPP on x64, `-O3` | the core's own objects, ms | translated, ms | times as slow |
|---|---:|---:|---:|
| Kotlin | 97 | 130 | 1.3 |
| OCaml | 53 | 67 | 1.3 |
| MoonBit | 28 | 36 | 1.3 |
| Java (TeaVM) | 54 | 66 | 1.2 |
| Dart | 84 | 143 | 1.7 |
| 2 million small objects and nothing else | 157 | 378 | 2.4 |

**On a cheap phone Kotlin is 1.5 times as slow, and it stops for longer.** On a Moto G Play 2024 the longest pause for the collector was 35 ms with 1,000 objects that stay, and 143 ms with 10,000; the core's own took 0.7 and 7.7. A frame has 16.7. So translate plugins that are called now and then, and give the core its own objects when a plugin makes many in each frame. [How a frame looks there](../../docs/research/2026-12-26-what-a-frame-holds.md#kotlin-the-cores-own-collector-and-toolslower).

Each language ran the same program, which counts and sorts words. The numbers are the best of 30 runs on 2026-12-26. [How it works, vectors, and the other way that we tried](../../docs/research/2026-12-26-lowering.md).

## Do you need it?

Not for these: Rust, Go, TinyGo, Zig, AssemblyScript, QuickJS, and C or C++ without exceptions, `setjmp` and `-msimd128`. Their modules run on the smallest core as they are. Ask the tool when you are not sure: it says `needs nothing` and copies the file.

You need it for Kotlin, Java, Dart, OCaml, MoonBit with `wasm-gc`, C++ with exceptions, C with `setjmp`, and files that somebody else built with SIMD, several memories or addresses of 64 bits. It takes [old exceptions](../../docs/languages.md#old-exceptions) too.

An app that has these parts anyway runs such a module faster without the tool.

[From the source to a call in the game](../../docs/languages.md#from-the-source-to-a-call-in-the-game) shows the whole way for Kotlin, Java, Dart, OCaml and MoonBit. A program in Dart takes no arguments in a small app: give them to it with a function of the game.

## Translate

You need Node 18, and once cargo with the target `wasm32-unknown-unknown`:

```sh
tools/lower/build.sh out
```

```sh
node out/lower.mjs -map plugin.wasm small.wasm
```

It takes a quarter of a second for Kotlin's 195 KB, and the same file comes out each time. Sign or check the new file, not the old one.

- **`-map`** writes `small.wasm.map`. Keep it beside `plugin.wasm`: [tools/where.mjs](../where.mjs) then leads from a trap in the new file to the place in the old one, and to the line of the source when that has a map of its own. The names of functions stay in the module, so `Report()` says the same as before.
- **`-room 64`** sets how many megabytes each memory of the module may grow to when it needs objects or has several memories. Without it that is 32. The room counts against `Limits.Bytes`, and takes no memory in the phone until somebody writes there.
- **`-hide`** takes a module whose memories the game cannot all see. Without it the tool refuses one that exports its second memory.

## In the game

Kotlin and the others with objects want one line. It needs the define `WASM_LOWERED`, 2 KB of a download (ARM64, `-Os`), and memory in pieces, which `WASM_NO_PIECES` takes out:

```csharp
Imports imports = Lowered.AddTo(new Imports());
```

Exceptions, SIMD, tail calls and memories alone want nothing.

**An object of the module is a number for C#.** The module's collector sees what its running functions hold, also those of paused calls. It cannot see your variables. Tell it what you keep between two calls:

```csharp
long hero = plugin.Call("hero");
long held = plugin.Call("lower.hold", hero);    // keep this number too
plugin.Call("rename", hero);
plugin.Call("lower.release", held);
```

**An object of C# goes in and out as in a large app.** `store.Reference(sword)` gives the number for an `externref`, and `store.Object(number)` the object. It stays as long as the module has the number in a variable, a global or a table. `Save` refuses a state with such a number in it.

An object that a module turned into an `externref` lives as long as its instance. Objects of your game are not touched by this: a class with `[Guest]` gives the module numbers, which are no references.

**Give a module of strangers a store of its own**, as always. The collector reads the registers of all calls in a store, so it would see numbers of its neighbours.

### On the phone

`lower.wasm` runs on the smallest core too, for a game that lets its players load modules. It is 296 KB zipped, and takes 160 to 840 ms for a file of 30 to 200 KB on the machine of the table above. A Moto G Play 2024 takes 0.8 s for 119 KB and 1.3 s for 194 KB, and makes the same file.

```csharp
static byte[] Lower(byte[] tool, byte[] module)
{
	var one = new Instance(new Module(tool), null, new Store(new Limits { Bytes = 256 << 20, Fuel = 50000000 + 3000L * module.Length }));
	ReadOnlySpan<byte> At(long two) => one.Memory.Read(one.Memory.ReadInt((int)two), one.Memory.ReadInt((int)two + 4));
	try
	{
		one.Memory.Write((int)one.Call("room", module.Length), module);
		return At(one.Call("lower", module.Length, 512, 0, 0)).ToArray();    // 512 pages are the 32 MB of -room
	}
	catch (WasmTrap e) when (e.Kind == TrapKind.Trap)
	{
		throw new WasmTrap(e.Kind, Encoding.UTF8.GetString(At(one.Call("said"))), e);
	}
}
```

## What it cannot do

| | |
|---|---|
| Two modules that share objects, exceptions, a global with a reference, or one of several memories | an exception that leaves its module is a trap; the others do not fit together |
| A game that takes an exception as a value, or gives one | refused |
| Atomic instructions | refused. [`WASM_ATOMICS`](../../docs/atomics.md) runs them |
| Memories of more than 4 GB together | refused |
| A tail call in a circle through a table that changes while the module runs | becomes a call, and needs depth |
| Another type for a function of the game | the module cannot notice it when both types look the same without objects |

## Tests

`test/Lower/run.sh` runs the official tests on a core without any of these parts, after the tool translated them: 60,772 pass. 93 fail for a reason that stands in `known.txt`, most of them because two modules share a memory or a type, and 200 were left out because the tool refuses their module. It also compares random modules with V8, and damages modules. `test/Lower/faults.py` plants 58 faults in the tool, its collector and `Lowered.cs`, and a test notices each.
