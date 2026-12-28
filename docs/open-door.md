# The open door: classes of the game by their names

**A plugin or script behind this door can do what the classes of your game can do:** give goods, buy, call your server with the player's session. Give it to plugins that your own team writes, and take only [signed ones](../unity/server.md). For plugins of others there is [a class with `[Guest]`](guests.md).

It is for what nobody foresaw. For what you do foresee, a method of the game is better: one with `[Guest]` is checked by the compiler and ten times as fast, and [a mark](repairs.md) lets a script answer for a function that is wrong.

```js
// An event three years later. Nobody wrote anything for it before the release.
const player = get(door.typeOf('Player'), 'Me');
if (get(player, 'Level') >= 5) {
  const shop = door.find('ShopWindow');          // also a window that is switched off
  call(shop, 'Open', 'winter');
  set(get(shop, 'Price'), 'Text', '3 €');
  call(door.typeOf('Inventory'), 'Add', 'key', 3);
}
```

## Build it in

1. Tick *One class for all guests*, and copy [`OpenDoor.cs`](../unity/Samples/OpenDoor/OpenDoor.cs) into `Assets`, or import the sample *Open door*.
2. Give it to your guests. It opens the assembly that the file is in; for others write `new OpenDoor(typeof(Player).Assembly, typeof(Shop).Assembly)`.

```csharp
scripts.Give(new OpenDoor());                                     // JavaScript, Lua, Python
new Instance(plugin, new OpenDoor().AddTo(new Imports(), host));  // Rust, C, C++, Go, Kotlin
```

3. With *Managed Stripping Level* Medium or High, Unity takes out what no code of today calls. Keep your code with a file `Assets/link.xml`: `<linker><assembly fullname="Assembly-CSharp" preserve="all"/></linker>`. Minimal, the default, and Low keep it anyway.

`get`, `set` and `call` are six lines to run before your scripts: [JavaScript](../unity/Samples/OpenDoor/door.js.txt), [Lua](../unity/Samples/OpenDoor/door.lua.txt). A plugin in Rust takes [these](../unity/Samples/OpenDoor/door.rs.txt). The same event lies beside them.

## What it can, and what it cannot

- **It can** find a class, or a component in the scene, and read, set and call its public members. Numbers, texts, yes or no, null, enums by their names, and objects go in and out.
- **It cannot** reach UnityEngine, .NET or private members, wait for a `Task` or a coroutine, hear an event of C#, or make an object or a list. Give the game a method for what an event needs of these.
- **Of two methods with one name and as many arguments** none is called. Arguments with a default have to be there.
- **Each mistake is an error with a sentence,** in Rust a `Result`: a member that Unity took out, a number that does not fit, an object that Unity destroyed, an exception of your method. In a WebGL build Unity leaves out the checks for null in your code, so there such a mistake in your method is no exception.
- **A struct is a copy,** and setting a field of it is an error. A plugin in Rust that gives an object to the game gives it away, and gets it again with `get`.

| | Minimal | High |
|---|---:|---:|
| in the app, ARM64, zipped | 16 KB | 14 KB |
| the same with the `link.xml`, for [a small game](../test/OpenDoor/size/Game.cs) | | 44 KB |

A call from a script takes 40 to 60 µs on a PC, a read 10, where a class with `[Guest]` takes 2. A game without the file has nothing of it. No phone and no whole Unity project has run it yet. [What was measured, and the larger door that was not taken](research/2026-12-28-the-open-door.md)
