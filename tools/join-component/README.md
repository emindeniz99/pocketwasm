# join-component: a component as one ordinary module

A game that builds its plugins itself can use components without `WASM_COMPONENTS`. This tool makes one module of a component and its plugins, and writes the C# class that the game calls.

| The same game, ARM64, `-Os`, stripping High, zipped | adds |
|---|---:|
| the joined module, with the C# for its two functions | 6.5 KB |
| the component, with the loader without async and without the check | 67.5 KB |

Measured with `test/run.sh size`.

## Use it

```bash
tools/join-component/build.sh out                         # once: needs cargo with the target wasm32-wasip1
plugins/components/build.sh wasi2 out/wasi2.wasm          # WASI 0.2, when the program uses it
node out/join.mjs -cs Shop.cs shop.wasm out/wasi2.wasm shop.bytes
```

After the first line the folder `out` needs only Node 22, on any computer. The tool prints which functions the module wants from the game.

For the interface in [samples/component/wit](../../samples/component/wit/shop.wit) it writes a class `Shop` and an interface `IHost`:

```csharp
class Host : ShopPlugin.IHost
{
    public uint? Price(string item) { return item == "lamp" ? 40u : (uint?)null; }
    public void Log(string text) { Debug.Log(text); }
}

var services = new Services { Folder = Application.persistentDataPath + "/shop" };
var shop = new ShopPlugin.Shop(file.bytes, services.AddTo(new Imports()), new Host());
foreach (ShopPlugin.Offer offer in shop.Offers(3))
    Debug.Log(offer.Name + " " + offer.Price);
```

| In the interface | In C# |
|---|---|
| numbers, `bool`, `string`, `list` | the same, and arrays |
| `char` | `int`, because a `char` of C# is too short for some |
| `record`, `tuple` | a class |
| `variant`, `result` | a class with `Case` or `IsOk`, and a field for each case |
| `option` | `null` when there is nothing |
| `enum`, `flags` | an `enum` |

A `WasmTrap` is the only exception that a module can cause, whatever it gives. One value may take 64 MB.

## What it refuses

It ends with a sentence that says why, and writes no file. [test/refuse.txt](test/refuse.txt) has an example of the first six.

- Async functions, streams and futures.
- Resources between the game and the component. Between a component and its plugin they work.
- Two components that each give the game texts or lists from a memory of their own.
- An `option` directly in an `option`, which C# cannot tell apart.
- Modules with exceptions.
- Maps and lists of a fixed length between the game and the component.
- SIMD or atomics in a plugin. The program may use SIMD when the game's build has it.

## What is different from a component

- **There is no wall between the program and its plugins.** All parts share one memory. A program with a fault can write into the memory of its WASI plugin, and can guess the handles of a resource that is not its own. It still cannot reach the game.
- **A file from a stranger's server needs the loader**, because this tool runs on the developer's machine.
- The methods of the class do not pause. Take the function from `Instance` when a call has to stop at the end of a frame.

## How it works

wasmtime's library `wasmtime-environ` takes the component apart into core modules, and writes the code that copies values between two memories. The tool puts all functions, tables and globals into one list of numbers. [src/runtime.wat](src/runtime.wat) keeps the handles of resources.

The memory of the program starts at 0, so nothing in its code changes and the game sees its places. The other memories stand behind it. Each access of a plugin adds where its memory begins, and it moves when the one in front grows.

The versions in `Cargo.toml` are fixed, because `wasmtime-environ` is made for wasmtime itself and may change with each release.

[Other tools, and why there is one more](../../docs/research/2026-12-26-components.md#the-tool-on-top).

## Test it

`test/run.sh` takes a minute. It runs on the smallest build of the core:

- a shop in Rust beside the same game with the loader, with the same output;
- every type in both directions, and a module that lies about lengths and cases;
- a program in Go and one in C;
- the 73 programs for WASI 0.2 of the official test suite. 62 pass, and the other 11 fail with the loader too.
