# A new version while the old one is in use

2026-12-27, on the core at `6135e837`, where [the attack on the guests](2026-12-27-guests-attack.md) is repaired already. A game with live events gets version 2 of a plugin or script each week. Version 1 has open calls then, holds objects of C#, waits for answers and has a state that was remembered. What does a developer read, does it work, what stays, and how does the game go back?

The tests are `update` and `component` of [test/AttackGuests2](../../test/AttackGuests2/README.md): 58 checks with .NET 10, and 7 of them fail, with 5 causes. I changed nothing in `src`, `plugins` or `unity`.

**In short:** a new instance beside the old one works, and nothing of the old one stays. No page says so. Going back does not work: the bad version has pushed the good one off the device.

**Repaired on the same day: 2, 4 and 5.** An engine keeps a sum of all types and members, `Use` compares it, and `SavedStart` with `scripts.Use` as its last argument starts anew by itself. A `GuestHost` refuses a second instance. A whole number of Lua or Python is a `long`. [The page](../guests.md#give-it-to-scripts) has all three.

## What the pages say

Three sentences, on three pages: "A new version begins from nothing, unless the game gives you a function to save" ([rust-plugin.md](../rust-plugin.md)), "A new version waits for the next start" ([programmer.md](../../tools/scripts/docs/programmer.md), for events in TypeScript), and how to take a version back in the loader ([use.md](../use.md#modules-from-a-server)). [guests.md](../guests.md) says nothing. So somebody with `[Guest]` tries one of these:

| They try | What happens |
|---|---|
| a new `Store`, `GuestHost` or `ScriptHost`, and instance | works, see below |
| `scripts.Run(version2)` in the engine that is there | JavaScript: `SyntaxError: redeclaration of 'price'` for each `const` and `let`. Lua runs it, and functions that version 2 no longer has are there still |
| the old `ScriptHost` with a new instance | an error that says what to do: "make a new object for another one" |
| the old `GuestHost` with a new instance | goes on without a word: fault 4 |
| the old `Store` | works. While a call of version 1 stands in the middle, an error that says so |
| the memory of version 1 for version 2, `Instance.Continue` | an error: "the state is not one of this module" |

## What broke, worst first

**1. In Unity a team cannot take a bad version back.** The component keeps a file before it starts it, and at the next start it takes what is kept before it asks the server:

1. Version 1 runs. The team sends version 3 and raises *Lowest Version* to 3. Version 3 ends in a trap at its start.
2. The team puts version 1 back on the server and *Lowest Version* back to 1.
3. The player starts the game: the server is asked 0 times, version 3 is started again, and nothing runs. So it is at each start after that.

The way out today is to send version 1 again as version 4. Nothing says so. A repair: keep the file when the module has started, and ask the server when the kept one does not start (`WasmBehaviour.cs`, `Download`). A field for the highest version would do for a team what `last` does in the loader.

**2. An app update makes scripts call other methods.** A member has a number, and a saved state has these numbers in it. The next version of the app has one more method above `Pay`:

```csharp
public string Gift(int gold) { ... }   // new
public string Pay(int price) { ... }
```

A state from before goes on with `scripts.Use(Instance.Continue(state, module, imports))`. The script says `game.pay(30)`, C# runs `Gift(30)`, and the player has 130 gold in place of 70. Both engines, and no error. A `SavedStart` goes the same way when nobody raised its version. Its page asks for that when "the functions of the game change", and here one forgotten number gives gold away. The engine keeps the text with all types and members, so `Use` could compare a sum of it and refuse the state.

**3. Version 1 is gone from the device before anybody knows whether version 2 starts.** The page writes

```csharp
Module plugin = loader.Find("event", 2) ?? loader.Keep("event", 2, file);
```

and starts it after that. `Keep` deletes the file of version 1. When version 2 ends at its start and there is no network, `loader.Find("event", 1, 1)` gives null, and the player has no plugin. This order works, and the page could show it:

```csharp
Module next = loader.Read("event", 2, file);
var plugin = new Instance(next, imports);   // and its first call
loader.Keep("event", 2, file);              // only now
```

**4. A `GuestHost` takes a second instance.** Version 2 can use the objects of version 1 by their numbers then, and what version 1 held stays until the limit of 10,000 is reached. `ScriptHost` refuses this. The summary of the class says "each instance has one of its own", and the page does not.

**5. A whole number becomes a fraction on its way to version 2, in Lua.** `v2.Call("load", v1.Call("save"))` is the simple way to hand a state over. A whole number of a script is a `double` in C#, so 42 comes back as 42.0, and `"gold " .. state.gold` says "gold 42.0". JavaScript has no such difference.

## What held

- **Side by side.** With a store and a host for each version, version 2 answers at once while a call of version 1 waits and another one stands in the middle. Each gets its own answers, and `IsWaiting` of the old host says when version 1 is done.
- **Nothing stays.** 20 old versions that a game let go of, with open calls, heroes, a remembered state and windows that never close: at most the last one is alive, though the game still has all windows. For plugins, JavaScript and Lua.
- **A version that ends at its start** throws from its first call. Version 1 plays on, with its open question.
- **A state through C#.** Texts, lists, objects in objects, a hero, null and 2^60 come over whole. Version 2 can have more fields, and a plugin can go back with the state of version 2.
- **A new version in the middle of a call of the old one,** when a script or plugin asks the game for it.
- **A script of version 1 that runs for ever** after the change goes back to its own remembered state. Version 2 sees nothing of it.
- **`SavedStart` with another module** starts anew, and so it does on the way back.
- **1,000 updates in one store.** Their memory is counted together, though, and nothing gives it back.

## What a page should say

1. Make a new store, host and instance for version 2, and give them the same object of the game.
2. Ask version 1 for its state with a function of yours, and hand it to version 2. Both should live with fields that they do not know.
3. Call `Update` of the old host until its `IsWaiting` is false, or let go of it. A loop such as `while (!call.RunFor(2)) host.Update()` needs the old host in a variable of its own: with a field that has the new one by then, the old call waits for ever.
4. Close the windows that version 1 opened. C# cannot tell the game that nobody waits for them any more.
5. Start version 2 before you keep its file, and keep version 1 until then.
6. Change the number of each saved start with each version of the app that changes a class with `[Guest]`.

## Not tried

IL2CPP and Mono for these tests, a class with `[GuestExports]` on a plugin that lacks a function, Unity itself, and an update of a component of the Component Model. That nothing stays is measured with the collector of .NET.
