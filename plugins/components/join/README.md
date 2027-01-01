# A component becomes a module, on the device

`join.wasm` makes one ordinary module of a component and the plugins that it needs. It is a plugin itself, 82 KB (32 with gzip), so a game downloads it with its first component. The game needs no define for components, and nothing about them is in the app unless you want [C# that reads their values](#talk-to-it).

## Use it

The converter lies in [made/join.wasm](../made), and the plugin for WASI 0.2 in `made/wasi2.wasm`. After a change of their sources `node ../made/made.mjs` makes them anew with clang, lld and wasm-tools. Copy [host/ComponentConverter.cs](../host/ComponentConverter.cs) and [host/ConvertedComponent.cs](../host/ConvertedComponent.cs) into the game, in Unity with [Checks.cs](../../../src/PocketWasm/Checks.cs).

```csharp
using PocketWasm;
using PocketWasm.Converted;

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

`Run` stops after about so many milliseconds. `Keep` checks the module and puts it on the disk, whole, before it takes the place of the last one. `Find` gives it back at the next start, and gives null when the component, a plugin or the converter is another one than last time. Check the signature of a component before, for the module has none.

**For your own components do this before the phone gets them.** [One command](../../../docs/publish-component.md) converts, checks and signs. `node join.mjs join.wasm shop.wasm wasi2.wasm shop.bytes` only converts.

| IL2CPP on x64 | shop in Rust, 77 KB | program in Go, 379 KB |
|---|---:|---:|
| convert | 25 ms | 95 ms |
| check and keep | 4 ms | 9 ms |
| find at the next start | 0.7 ms | 1.8 ms |

A phone takes some three to four times as long. That is an estimate; no phone has run it yet.

## Talk to it

```csharp
var game = new ComponentImports()
    .Add("game:shop/host@1.0.0", "price", c => prices[(string)c[0]])
    .Add("game:shop/host@1.0.0", "log", c => { Debug.Log((string)c[0]); return null; });
var one = new ComponentInstance(shop, game, new Services { Files = new Module(filesFile), Folder = folder + "/shop" });
var offers = (object[])one.Call("game:shop/shop@1.0.0#offers", 3u);
```

In a Unity app files need [the tick *Files for programs*](../../../unity/settings.md#files-of-a-program), which *Full* and *Tiny* have; a component without files takes `new Services()`.

The names and the types of values are those of the loader, and [docs/components.md](../../../docs/components.md#call-it-from-c) has them all. This class adds 20 KB to the download of a game, zipped, with everything: async, streams, resources, programs. It runs on slices and [stacks](../../../docs/stacks.md) of the core, which are 10 to 11 KB more in a game that did not use them before; with `WASM_NO_PAUSE` or `WASM_NO_STACKS` it is not there. [What of it has to be C#, and what the module does](../../../docs/research/2026-12-27-values-in-the-module.md).

A call costs 3 µs on a computer, and 8 more for each function of the game that it calls, because values go through a list on their way. That is nothing for a shop and too much for a function that runs a thousand times in a frame. For those take the way that follows.

### Without this class

A game that knows the functions of a plugin when it is built can go without the class, and then nothing about components is in the app. Say so when you convert: `node join.mjs --known join.wasm ...`, or `IsKnown = true` in `ComponentConverter`, and take `Result`. The converted module looks like one from wit-bindgen that never was a component:

| | Name in the module |
|---|---|
| a function of the game | module `game:shop/host@1.0.0`, function `price` |
| the end of an object of the game | the same module, `[resource-drop]hero` |
| a function of the plugin | `game:shop/shop@1.0.0#buy` |
| room for what the game gives | `cabi_realloc` |
| to call after a result was read | `cabi_post_game:shop/shop@1.0.0#buy` |

Values lie as the canonical ABI says, and a handle for an object of the game is the number that the game gave. So a C# class with `[Guest]` can give the imports, and one with `[GuestExports("game:shop/shop@1.0.0")]` calls the functions of the plugin. A source generator writes the code of both: [docs/guests.md](../../../docs/guests.md). `test/ComponentConverter/guests.sh` makes components of the guests in Rust and C of `test/Guests`, converts them, and runs all checks of that test, also those of an interface that a guest offers.

Some components need the class after all, and the converter says so in a reason: one that shares a resource of the game between two of its parts, that gives a resource of its own or a stream to the game, or in which two parts with a memory each call the game.

## Async, streams and WASI 0.3

The converter puts the tasks, streams and futures of the standard into the module, as WebAssembly. They stand on the [stacks](../../../docs/stacks.md) of the core. `WASM_NO_STACKS` and `WASM_NO_PAUSE` take those out, and all of this with them.

**A program for WASI 0.3, or an async function whose types the game knows, needs no C# of components at all.** Convert it with `--known`, and call it as any function that takes its time:

```csharp
var store = new Store();
Imports imports = new Stacks(store).AddTo(services.AddTo(new Imports()));
var program = new Instance(new Module(converted), imports, store);
Execution run = program.Begin("wasi:cli/run@0.3.0#run");
while (!run.Run(100000))
    yield return null;
Debug.Log(run.Results[0]);    // 0: it ended well
```

- **The result is numbers**, all that the canonical ABI has for it: a pair gives two, and `result<u32, error>` gives 0 or 1 and then the value. An async function that gives a text or a list needs `ConvertedComponent.cs`, and the converter says so: its memory is the component's again as soon as it gave them. A function without async gives a place in the memory, as above.
- **A function of the game may take its time** with `c.Later()`. Other calls can begin meanwhile. The one that began last ends first, unless you set `Store.AnyOrder`. With that, call the module only while its open calls say `IsWaiting`: a slice can end in the middle of its work.
- **What a call leaves behind** goes on during the next call. `program.Begin("all tasks")` goes on with it when there is no next one, and ends when nobody waits for the game any more.

`ComponentInstance` is for all other types: `Call`, `Begin`, `Stop` and `ComponentStream` are those of the loader. The converter and `ConvertedComponent.cs` belong together: a module that another version of `join.wasm` made ends in a reason that says so.

| In a game that already runs a module in slices and has stacks | adds, zipped |
|---|---:|
| a program for WASI 0.3, or functions whose types the game knows | nothing |
| functions with values of any type, with `ConvertedComponent.cs` | 20 KB |
| the loader with async, without a validator | 88 KB |

ARM64, `-Os`, stripping level High, measured with `bench/converter.sh`; the loader with `bench/size.sh`.

`WasiConfig.cs`, `WasiKeyValue.cs` and `WasiLogging.cs` work here as well, and so do the classes `WasiHttp` and `UnityHttp` of the package. For HTTP give `http.AddTo(services.AddTo(new Imports()))` to the instance.

## What it does not know

It ends with a reason, and `Run` throws it as a `WasmTrap`.

- Garbage collection, typed references, memories with 64 bits, shared memories.
- Modules and components as imports from the game.
- In a plugin: atomics, and data whose place is no constant.

Streams of resources, streams of streams and error contexts cannot go between the game and the component. The rest of such a component works: a function of the game that has one in it is a trap when the component calls it, and a function of the component is not there.

### Components from strangers

A component ends in a reason, in a module that the core refuses, or in a module that harms nobody but itself. These are the ways to the game that the converter and the C# class close:

- `resource.new` for a resource of the game, which would make a handle for an object that the component never got.
- A function with the name `[resource-drop]...`, which would end an object of the game twice.
- Types that are more than 100 deep, which would use up the stack of the game's thread.
- Functions for memory and for the time after a result whose types are not those of the standard.
- A value of more than 64 MB, or many lists that lie in the same place.
- A file that takes for ever: `MaxSteps`, by its size.
- An exception that leaves a component, data outside of its memory.
- A module that no converter made, or whose functions lie. C# believes no number that comes from the module: values that are none, more of them than bytes, lists in lists without end, a call or an object that is not there. All end in one reason.
- An object of the game in the place of another type, or one that ends while a function of the game still has it. A resource of one component in another one.
- Work and memory in C#: texts and lists for the game cost fuel, and the arguments of calls that wait and the objects that a component holds count against `Limits.Bytes`.
- Components that call each other through C#, each a few times: all of a thread share 62 turns.

Of the wrong components in the official tests 296 are still taken. They break these rules, and what they do to a game is nothing:

| Rule | How many, about |
|---|---:|
| names: letters, versions, the same one twice | 150 |
| a type or function whose type nobody outside can name | 90 |
| two resources that should be the same one. Handles are checked when they are used, by the resource that made them | 25 |
| tables, memories and types of modules with other limits than announced. The core checks the code itself | 15 |
| maps with a handle or a number with a point as key, options that stand twice | 15 |

## What is different from a component

There is no wall between a program and its plugins. All parts share one memory, so a program with a fault can write into the memory of its WASI plugin. It cannot reach the game.

## How it works

`join.c` goes through the definitions one by one, as `src/PocketWasm.Components/Scope.cs` does. It gets a list of the core modules that would run, and of the functions between them. Then it writes them as one module: one list of functions, one table after the other, one memory. Functions that nobody calls stay out.

The memory of the program starts at 0, so nothing in its code changes and the game sees its places. The other memories stand behind it. Each access of a plugin adds where its memory begins, and it moves when the one in front grows.

`runtime.c` copies values from one component to another and keeps the handles of resources. `tasks.c` has the tasks, sets, threads, streams and futures: each task has a stack of its own, and a scheduler resumes the one that can go on. The runtime reads a description of the types, which `join.c` puts behind its data. It is a part like the others, and only there when something uses it.

C# never goes into the module by itself, for a slice can end inside of a component's allocator. It writes down what it wants: a new call, the values of a stream, an answer, the end of a resource. The module asks for that between two turns. One function of the game, `ask` of the module `component`, is the whole door, and the first number says what the module asks. A component without async functions goes through the same scheduler, which then lets the newest call go on first.

`game.c` walks along the types of the functions between the game and the component. It writes each value as a kind, eight bytes and what follows, and `ConvertedComponent.cs` reads that list without knowing any type. The other way round C# writes such a list, and the module checks it against the type and puts it in its place. So layouts, encodings of texts, the checks and the names of cases are in the module, which comes from your server, and not in the app.

## Test it

`test/ComponentConverter/run.sh`, some 90 seconds, on .NET or with `il2cpp`:

- 137 checks of the side of C#: every type, texts in three encodings, resources of both sides, loans of the game's objects between two components, results that come later, mistakes, two components with a memory each, and 15,000 calls of modules whose description of types is damaged;
- a shop beside the same game with the loader, with the same output;
- 62 of 73 programs for WASI 0.2, and one each in Go and C. The loader fails with the same 11;
- 1,500 damaged components: a reason, or a module that is checked like any other.

`test/ComponentConverter/tasks.sh`, some two minutes, does it with async, on .NET or with `il2cpp`:

- 1,575 of the 1,876 commands pass, in one go and in slices of 7 steps. 5 are left out: garbage collection, 64-bit memories;
- 84 of 104 programs for WASI 0.2 and 0.3. The loader fails with the same 20;
- 2,736 programs at random with streams, futures, sets, tasks and threads, against the loader;
- `wasi:http` 0.2 and 0.3, with the rules and a server;
- functions that take threads, tasks or streams without end, and 3,000 damaged components and modules.

`test/Faults/converter.py` plants 33 faults in `join.c`, `runtime.c` and `game.c`, one by one, and these tests notice each. With `random 250` it changes 250 small things. `test/Published/run.sh` runs [components that others published](../../../docs/ready-components.md).

[test/AttackJoin](../../../test/AttackJoin/README.md) attacks it with odd, large and damaged components, and asks wasmtime who is right. [test/AttackTasks](../../../test/AttackTasks/README.md) attacks the side of C#: answers in any order, slices of any size, many calls, streams and components at a time, with the loader as judge.
