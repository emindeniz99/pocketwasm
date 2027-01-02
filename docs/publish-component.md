# Publish a component

Convert a component once, on the machine that publishes it. Then the game downloads one ordinary module that is signed, and nothing about components has to be in the app, or 20 KB for functions of any type. The file gets smaller too, because names and functions that nobody calls stay out: a component with Python in it goes from 35 MB to 14.

You need Node 18 or newer and nothing else, on every system. `WASM` is your clone of this repository, and `shop.component.wasm` is the plugin of [Write a component](write-component.md).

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
C# beside the core: ConvertedComponent.cs
the game gives game:shop/host@1.0.0: price
```

Put `shop.wasm` on your server, and raise the number for the next one. The command puts in the plugins for WASI that the component needs, and lets V8 check the result. It says how large the module is, here 48 KB and 19 with gzip, and then what the game needs:

| It says | What to do |
|---|---|
| `ConvertedComponent.cs`, `WasiKeyValue.cs` and others | copy these files out of [plugins/components/host](../plugins/components/host) into the game, into the same assembly as the code below. |
| `it can ask servers` | nothing: at first it may ask any over https. For a component of strangers write a list into *Servers* of the component, or into `HttpRules.Hosts` |
| `it can connect to servers` | the app needs [the tick *Sockets*](sockets.md). In .NET give the class `Sockets`. The same list says to which |
| `the game gives` | functions that your C# has to add, by these names. Functions of the interface that the plugin never calls are not in the list |
| `nobody gives` | parts of WASI that this project does not have, such as sockets of 0.2. With `MissingFunctionsTrap = true` the plugin runs, and calling one of them is an error |

**When you know the functions while you build the game,** put `-known` before the other arguments. Then the module needs no `ConvertedComponent.cs`, and [a class with `[Guest]`](compiled-plugins.md#call-what-a-plugin-offers) calls it, as long as its functions take types that such a class knows and do not wait for a server. A few components cannot go this way, such as a web server, and the command says why.

Publish again after you update this project: the C# files and the converter belong together, and a module of another version ends in a reason that says so.

## In the game

Set the define `WASM_SIGNATURES`. `publicKey` is what `new-key` printed.

```csharp
using PocketWasm;
using PocketWasm.Converted;

var loader = new Loader(Application.persistentDataPath, Signature.Of(publicKey));
byte[] file = null;
Module module = loader.Find("shop", 3) ?? loader.Read("shop", 3, file = Download("shop.wasm"));
var plugin = new ComponentInstance(new ComponentModule(module), game);
if (file != null)
    loader.Keep("shop", 3, file);    // only one that started
```

From here on all is as with [the loader for components](components.md#call-it-from-c): `game` has the functions that the game gives, and `plugin.Call(...)` calls it. After `-known` you need only the `Module`, as for any other plugin. One with async functions wants the [stacks](stacks.md) of the core too: `new Stacks(store).AddTo(imports)`. [More about them](../plugins/components/join/README.md#async-streams-and-wasi-03).

**What the phone keeps is safe:**

- `Keep` writes the new file whole, and the version before stays beside it. When the app ends in the middle, the last good one is still there. When version 3 does not start, `loader.Find("shop", 0, 2)` gives the one before.
- The signature is checked at each start, not only after the download. A file that somebody changed on the phone counts as none, and the game downloads it again.
- The core checks a module when it comes. Later starts only compare its sum.

No expert has checked the code for signatures yet. [A SHA-256 in your configuration](use.md#modules-from-a-server) is the other way.

## Components from other people

Let the phone convert only what you cannot convert before, such as a component that a player brings. [The converter](../plugins/components/join/README.md) is a plugin of 82 KB for that, and works in slices of a frame. `ComponentConverter.Keep` and `Find` keep the module in the same way. It has no signature, so check the one of the component first.

[Which published components run](ready-components.md) lists 35 of them, and what eight tools make.
