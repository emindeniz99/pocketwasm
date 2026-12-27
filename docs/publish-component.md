# Publish a component

Convert a component once, on the machine that publishes it. Then the game downloads one ordinary module that is signed. The app has 20 KB of C# that reads the values of any component, or nothing about components when you know the functions while you build it. The file gets smaller too, because names and functions that nobody calls stay out: a component with Python in it goes from 35 MB to 14.

You need Node 18 or newer, clang with lld, and [wasm-tools](https://github.com/bytecodealliance/wasm-tools/releases). `WASM` is your clone of this repository, and `shop.component.wasm` is the plugin of [the page about components](components.md#a-plugin-in-rust).

## Once: a key

```sh run
node $WASM/tools/sign.mjs new-key key.pem
```

It prints the public half for the game. Keep `key.pem` secret and out of the repository.

## For each version: one command

```sh run
node $WASM/plugins/components/publish.mjs -key key.pem shop 3 shop.component.wasm shop.wasm
```

```text
plugins in it: none
C# beside the core: ComponentTasks.cs, ConvertedComponent.cs
the game gives game:shop/host@1.0.0: price
```

Put `shop.wasm` on your server, and raise the number for the next one. The command puts in the plugins for WASI that the component needs, and lets V8 check the result. With `-known` before the key it makes the module for a game that knows the functions, such as one with a class with `[Guest]`. That one is 24 to 30 KB smaller, 18 KB in this case. It says how large the module is, here 48 KB and 19 with gzip, and then what the game needs:

| It says | What to do |
|---|---|
| `ConvertedComponent.cs`, `ComponentTasks.cs`, `WasiHttp.cs` and others | copy these files out of [plugins/components/host](../plugins/components/host) into the game, into the same assembly as the code below. `ConvertedComponent.cs` needs `ComponentTasks.cs` beside it |
| `a class with [Guest] or your own` | after `-known`: [such a class](guests.md#call-what-a-plugin-offers) takes the place of `ConvertedComponent.cs`. A component that gives the game streams or objects of its own cannot do without that file, and the command says so |
| `the game gives` | functions that your C# has to add, by these names. Functions of the interface that the plugin never calls are not in the list |
| `nobody gives` | parts of WASI that this project does not have, such as sockets. With `MissingFunctionsTrap = true` the plugin runs, and calling one of them is an error |

Publish again after you update this project: the C# files and the converter belong together, and a module of another version ends in a reason that says so.

## In the game

Set the define `WASM_SIGNATURES`. `publicKey` is what `new-key` printed.

```csharp
using WasmCore;
using WasmCore.Converted;

FileCheck isOurs = Signature.Of(publicKey);
var loader = new Loader(Application.persistentDataPath, isOurs);
Module module = loader.Find("shop", 3) ?? loader.Keep("shop", 3, Download("shop.wasm"));
var plugin = new ComponentInstance(new ComponentModule(module), game);
```

From here on all is as with [the loader for components](components.md#call-it-from-c): `game` has the functions that the game gives, and `plugin.Call(...)` calls it. With a class with `[Guest]`, and a module made with `-known`, you need only the `Module`, as for any other plugin.

**What the phone keeps is safe:**

- `Keep` writes the new file whole before it takes the place of the old one. When the app ends in the middle, the last good one is still there.
- The signature is checked at each start, not only after the download. A file that somebody changed on the phone counts as none, and the game downloads it again.
- The core checks the module once, in `Keep`. Later starts only compare its sum.

No expert has checked the code for signatures yet. [A SHA-256 in your configuration](use.md#modules-from-a-server) is the other way.

## Components from other people

Let the phone convert only what you cannot convert before, such as a component that a player brings. [The converter](../plugins/components/join/README.md) is a plugin of 82 KB for that, and works in slices of a frame. `ComponentConverter.Keep` and `Find` keep the module in the same way. It has no signature, so check the one of the component first.

[Which published components run](ready-components.md) lists 35 of them, and what eight tools make.
