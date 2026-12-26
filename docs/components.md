# Components: plugins with texts, lists and records

A module of WebAssembly knows numbers and its own memory. A component is a file with modules in it that also says which types its functions take: texts, lists, records, results, resources, streams. The [Component Model](https://github.com/WebAssembly/component-model) is the standard for it, and compilers for WASI 0.2 and 0.3 make such files.

Take components when plugins come from several languages, when a plugin has more than a few functions, or when a program needs WASI 0.2 or 0.3. A plain module is smaller, starts faster and needs none of this.

Set the define `WASM_COMPONENTS` to have them; in Unity it is the tick *Component Model* in *Project Settings > WebAssembly*. Without it a game gets nothing of this: the compiled library is the same file, byte for byte. With it a phone downloads up to 95 KB more, zipped:

| Defines beside `WASM_COMPONENTS` | adds | |
|---|---:|---|
| none | 95 KB | everything on this page |
| `WASM_NO_ASYNC` | 76 KB | no `async func`, streams, futures and threads. WASI 0.2 needs none of them, WASI 0.3 does. Your own functions can still give their results later. In Unity it is the tick *Async in components* |
| `WASM_NO_ASYNC` and `WASM_NO_VALIDATOR` | 61 KB | for files that you checked yourself, such as with `wasm-tools validate`. A wrong one can give wrong results, and still cannot leave its memory |

For ARM64, with `-Os` and the stripping level High ([docs/sizes.md](sizes.md)).

## A plugin in Rust

[samples/component](../samples/component) has all of this, and `run.sh` runs it. First write down what the game gives and what the plugin gives, in a file `wit/shop.wit`:

```wit
package game:shop@1.0.0;

interface host {
    log: func(text: string);
    price: func(item: string) -> option<u32>;
}

interface shop {
    record offer { name: string, price: u32, tags: list<string> }
    variant answer { sold(u32), refused(string) }
    offers: func(level: u32) -> list<offer>;
    buy: func(name: string, gold: u32) -> answer;
}

world plugin {
    import host;
    export shop;
}
```

The crate [wit-bindgen](https://github.com/bytecodealliance/wit-bindgen) makes Rust types of it:

```rust
wit_bindgen::generate!({ path: "../wit", world: "plugin" });
use exports::game::shop::shop::{Answer, Guest, Offer};
use game::shop::host;

struct Plugin;
export!(Plugin);

impl Guest for Plugin {
    fn offers(level: u32) -> Vec<Offer> { /* ... */ }
    fn buy(name: String, gold: u32) -> Answer {
        match host::price(&name) {
            None => Answer::Refused(format!("no {name} here")),
            Some(price) if price > gold => Answer::Refused("too little gold".to_string()),
            Some(price) => Answer::Sold(gold - price),
        }
    }
}
```

```sh
cargo build --release --target wasm32-unknown-unknown
wasm-tools component new target/wasm32-unknown-unknown/release/shop.wasm -o shop.component.wasm
```

With this target the plugin needs only what your game gives it. `--target wasm32-wasip2` makes a component in one step, but Rust's library then asks for WASI, so you have to give it that too (below).

In JavaScript: `npx jco componentize shop.js --wit wit -n plugin --disable all -o shop.component.wasm`. The file is 11 MB (3.8 MB with gzip), because a JavaScript engine is in it. [QuickJS as a module](../README.md) is far smaller when you write the glue yourself.

## Call it from C#

```csharp
using WasmCore;

var imports = new ComponentImports()
    .Add("game:shop/host@1.0.0", "log", c => { Debug.Log((string)c[0]); return null; })
    .Add("game:shop/host@1.0.0", "price", c => prices.TryGetValue((string)c[0], out uint price) ? (object)price : null);
var plugin = new ComponentInstance(new ComponentFile(file), imports);

foreach (object[] offer in (object[])plugin.Call("game:shop/shop@1.0.0#offers", 3u))
    Show((string)offer[0], (uint)offer[1]);
var answer = (Case)plugin.Call("game:shop/shop@1.0.0#buy", "sword", 30u);
if (answer.Name == "sold") gold = (uint)answer.Value;
```

A function has the name of its interface, `#` and its own name; one that stands in the world itself has only its own name. `plugin.Has(name)` says whether it is there. Versions that work together are the same: a plugin that wants `@1.0.0` takes what you gave as `@1.2.0`, and `0.2.3` goes with `0.2.12`.

| Type in the interface | In C# |
|---|---|
| `bool`, `u8` to `u64`, `s8` to `s64`, `f32`, `f64` | `bool`, `byte` to `ulong`, `sbyte` to `long`, `float`, `double`: exactly this type, so write `3u` for a `u32` |
| `char`, `string` | `int`, `string` |
| `list` of numbers | an array such as `byte[]` or `uint[]` |
| any other `list`, `record`, `tuple` | `object[]`, the fields of a record in the order of the interface |
| `option<T>` | the value or `null`. An `option` in an `option` is a `Case`, "some" or "none" |
| `variant`, `enum`, `result` | `Case`, with `Name`, `Index` and `Value`. Make one by name, `new Case("sold", 5u)`, or with `Case.Ok(x)` and `Case.Error(x)` |
| `flags` | `uint`, the first flag is bit 0 |
| a resource of the component | `ComponentResource`. It is yours until you pass it on as `own` or call `plugin.Drop(it)`, which is an error while a call has it on loan. One that the component only lent you (`borrow`) is good until your function gives its result |
| a resource of your game | your own object. `imports.AddResource(interface, name, dropped)` tells you when the component lets go of it |
| `stream`, `future` | `ComponentStream`, with `Read`, `Write` and `Close`; nothing in it waits |

When you give a wrong type or too few arguments, you get an `ArgumentException`.

## Functions that take their time

An `async func` of an interface can wait for a download, and the plugin goes on with other things meanwhile. In C# say that the result comes later:

```csharp
imports.Add("game:shop/downloads@1.0.0", "load", c => { StartDownload((string)c[0], page => c.Done(Case.Ok(page))); return c.Later(); });
```

`Done` may come from another thread. Call a function that can take long, or that waits, with `Begin`, and go on in each frame:

```csharp
ComponentCall call = plugin.Begin("game:shop/news@1.0.0#headlines", new object[] { addresses });
while (!call.RunFor(2)) yield return null;   // two milliseconds in each frame
Show((object[])call.Result);
```

- `call.IsWaiting` says that nothing can go on before a `Done` comes.
- Several calls may be open at a time. They take turns, and no thread of the system is needed, so this works in a browser.
- `Call` runs to the end at once. It throws when the plugin has to wait for C#.
- A plugin can leave work behind when a function returns, such as a stream that it still writes. Any later call does some of it; `plugin.Run(steps)` does only that.
- For a parameter that is a stream, `plugin.Stream(name, 0, out writer)` makes one. For a result, `c.Stream(-1, out writer)` does in your own function.

## Programs that need WASI

Two plugins of this repository make WASI out of the class `Services`, so your game needs no code for it and can download them: [plugins/components](../plugins/components/README.md).

```csharp
var services = new Services { Arguments = new[] { "report", "2026" }, Folder = folder, Write = (stream, bytes) => Show(bytes) };
ComponentInstance program = ComponentInstance.Start(services, new ComponentFile(file), new[] { new ComponentFile(wasi2) });
int code = program.RunProgram();
services.Close();
```

| World | With | |
|---|---|---|
| `wasi:cli/command@0.2`, up to 0.2.12 | `wasi2.wasm`, 41 KB (11 KB with gzip) | cli, clocks, random, filesystem, io |
| `wasi:cli/command@0.3`, up to 0.3.3 | `wasi3.wasm`, 34 KB (10 KB) | the same without io, with async and streams |
| both in one program | both, in one array | a program for 0.3 with a library for 0.2 |
| `wasi:sockets`, `wasi:http` | nothing yet | give their functions in C#, or set `MissingFunctionsTrap` for a program that names them and does not call them |

There are no links between files, no terminal and no time zone. [The page about files](../plugins/wasi/README.md) says what a program can reach.

A sleep ends at once when you give no `Sleep`, because nothing may hold up the game. To let a program sleep, give one and use `Begin`:

```csharp
services.Sleep = (call, nanoseconds) => { Pending later = call.Wait(); After(nanoseconds, () => later.Done()); };
ComponentCall run = program.Begin(program.RunName);
```

A program that ends itself early throws a `WasmTrap` with `Kind == TrapKind.Exit` and the number in `Code`. `RunProgram` does that part for you.

## Strangers' components

- A wrong or damaged file ends in a `WasmTrap`, as with modules. `new ComponentFile(bytes, maxBytes: ...)` limits what the lists of a small file with millions of parts may take.
- `new Limits { Fuel = ..., Bytes = ... }` in a `Store` counts for all modules, tasks and handles of the components in it. Work that a value makes, such as a copy of a text, takes fuel too.
- **After an error nothing in that store runs any more**, because nobody knows in which state the component stopped. Give each stranger a store of its own; `Start` makes one.
- The same holds for an exception of your own function, which passes through the component unchanged.
- C# and a component can call each other 62 times inside of each other with the usual `Limits.Nesting` of 250: each time takes about 2 KB of the thread's stack.
- Types may stand in each other 100 deep, as in wasmtime.
- What the type of an export leaves out is not there, for C# and for other components.
- When a function of yours does work whose size the component chose, call `c.Spend(steps)`.

## What is not there

- A generator that makes C# classes of an interface. You write names and casts by hand.
- Saved states of components, and components that `tools/to-csharp` turned into C#.
- The parts of the proposal that are not in WASI 0.3: values as imports, shared memory, and the way for objects of garbage collection.
- `WASM_NO_PAUSE` together with `WASM_COMPONENTS` does not compile.

The official tests of the Component Model at commit `5a1a972d` pass, all 1,876 commands in 81 files, on .NET, Mono and il2cpp. `test/Components/run.sh` and `test/ComponentPrograms/run.sh` run them, [the research note](research/2026-12-26-components.md) has what else was tried.
