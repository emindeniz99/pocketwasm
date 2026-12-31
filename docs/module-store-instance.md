# Module, Store, Instance

Three words that the rest of these pages use. In Unity the component *WebAssembly* makes all three for you, so you meet them when you write C# of your own.

| | What it is | In a game |
|---|---|---|
| **Module** | the file `plugin.wasm`, read and checked. It never changes | the rules of a board game |
| **Store** | a room with limits: so much memory, so many steps for a call | a table |
| **Instance** | the module at work, with its memory and its variables | one round of the game, on that table |

```text
plugin.wasm ──► Module ──┬──► Instance one, in a Store of its own: count = 3
                         │
                         └──► Instance two, in a Store of its own: count = 1
```

One file, two instances that know nothing of each other. `count` of this plugin adds 1 to a variable and gives it back:

```csharp
var module = new Module(file);    // reads and checks: the slow part, once for each file
var limits = new Limits { Fuel = 5_000_000, Bytes = 4 << 20 };    // steps for each call, and bytes in all
var one = new Instance(module, imports, new Store(limits));
var two = new Instance(module, imports, new Store(limits));
one.Call("count");
one.Call("count");
long first = one.Call("count"), second = two.Call("count");    // 3 and 1
```

`imports` are the functions of your game that the module may call. It reaches nothing else of your game.

## What belongs to whom

| You want | It belongs to |
|---|---|
| to keep a downloaded file ready, so that its next start is quick | the `Module`: it also keeps the translated code. Hold on to it |
| to use it on several threads | the `Module`, by all at the same time. A `Store`, with all that is in it, by one thread at a time |
| the score that the plugin counts, its texts and lists | the `Instance` |
| to save and load that | the `Instance`: `Save` and `Restore` |
| to say how much memory and how many steps a plugin may take | the `Store`, by its `Limits` |
| to end a plugin and get its memory back | the `Store`: forget it and its instances. .NET does the rest |

## Three rules

1. **One `Module` for each file, for as long as you may need it.** Reading and checking the file is the slow part.
2. **One `Store` for each plugin.** Then a mistake in one stops no other. [One store or many](stores.md) has the reasons.
3. **After an error in the middle of a call make a new `Instance`,** or go back to a saved state. The old one may stand between two steps of its work.

Next: [How to use it](use.md).
