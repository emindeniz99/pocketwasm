# A component becomes a module, on the device

`join.wasm` makes one ordinary module of a component and the plugins that it needs. It is a plugin itself, 66 KB (23 with gzip), so a game downloads it with its first component. The game needs no define for components, and nothing about them is in the app unless you want [C# that reads their values](#talk-to-it).

## Use it

`./build.sh join.wasm` makes the converter with clang and lld. `../build.sh wasi2 wasi2.wasm` makes the plugin for WASI 0.2. Copy [host/ComponentConverter.cs](../host/ComponentConverter.cs) and [host/ConvertedComponent.cs](../host/ConvertedComponent.cs) into the game.

```csharp
using WasmCore;
using WasmCore.Converted;

string folder = Application.persistentDataPath;
ComponentModule shop = ComponentConverter.Find(folder, "shop", join, component, wasi2);
if (shop == null)
{
    var converter = new ComponentConverter(join, component, wasi2);
    while (!converter.Run(4))
        yield return null;
    shop = converter.Keep(folder, "shop");
}
```

`Run` stops after about so many milliseconds. `Keep` checks the module and puts it on the disk. `Find` gives it back at the next start, and gives null when the component, a plugin or the converter is another one than last time. Check the signature of a component before, for the module has none.

On the way to the device Node does the same: `node join.mjs join.wasm shop.wasm wasi2.wasm shop.bytes`.

| IL2CPP on x64 | shop in Rust, 77 KB | program in Go, 379 KB |
|---|---:|---:|
| convert | 20 ms | 90 ms |
| check and keep | 4 ms | 9 ms |
| find at the next start | 0.7 ms | 1.8 ms |

A phone takes some three to four times as long. That is an estimate; no phone has run it yet.

## Talk to it

```csharp
var game = new ComponentImports()
    .Add("game:shop/host@1.0.0", "price", c => prices[(string)c[0]])
    .Add("game:shop/host@1.0.0", "log", c => { Debug.Log((string)c[0]); return null; });
var one = new ComponentInstance(shop, game, new Services { Folder = folder + "/shop" });
var offers = (object[])one.Call("game:shop/shop@1.0.0#offers", 3u);
```

The names and the types of values are those of the loader, and [docs/components.md](../../../docs/components.md#call-it-from-c) has them all. This class adds 25 KB to the download of a game, zipped, or 20 without pausing (`WASM_NO_PAUSE`).

A game that knows the few functions of a plugin can go without it. The module has the names that tools for components give: an export `game:shop/shop@1.0.0#buy`, `cabi_realloc` for room, `cabi_post_...` to call after a result was read. Then nothing at all is added.

## What it does not know

It ends with a reason, and `Run` throws it as a `WasmTrap`.

- **Async**: `async` functions with a callback, streams, futures, threads, WASI 0.3. A function whose type is async and that is called the plain way works, and the game can give its result later. [What is missing for the rest](../../../docs/research/2026-12-26-door-for-tasks.md).
- Garbage collection, typed references, memories with 64 bits, shared memories.
- Modules and components as imports from the game.
- In a plugin: atomics, and data whose place is no constant.

Some wrong components are taken: those that break rules about names, versions and which types others may see. What a component can do does not grow by that, because the core checks the module like any other.

## What is different from a component

There is no wall between a program and its plugins. All parts share one memory, so a program with a fault can write into the memory of its WASI plugin. It cannot reach the game.

## How it works

`join.c` goes through the definitions one by one, as `src/WasmCore.Components/Scope.cs` does. It gets a list of the core modules that would run, and of the functions between them. Then it writes them as one module: one list of functions, one table after the other, one memory. Functions that nobody calls stay out.

The memory of the program starts at 0, so nothing in its code changes and the game sees its places. The other memories stand behind it. Each access of a plugin adds where its memory begins, and it moves when the one in front grows.

`runtime.c` copies values from one component to another and keeps the handles of resources. It reads a description of the types, which `join.c` puts behind its data. It is a part like the others, and only there when something uses it.

A second description, in a section with the name `component`, tells `ConvertedComponent.cs` the types of all functions between the game and the component.

## Test it

`test/ComponentConverter/run.sh`, some 90 seconds, on .NET or with `il2cpp`:

- 69 checks of the side of C#: every type, resources of both sides, results that come later, mistakes, a module that lies, two components with a memory each;
- the official tests of the Component Model: 831 of 1,876 commands pass, 720 need async, 325 wrong components are taken;
- a shop beside the same game with the loader, with the same output;
- 62 of 73 programs for WASI 0.2, and one each in Go and C. The loader fails with the same 11;
- 1,500 damaged components: a reason, or a module that is checked like any other.
