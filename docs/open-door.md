# The open door: classes of the game by their names

**A plugin or script behind this door can do what your app can do:** give goods, buy, call your server with the player's session. Give it to plugins that your own team writes, and take only [signed ones](../unity/server.md). For plugins of others there is [a class with `[Guest]`](guests.md).

It is for what nobody foresaw. For what you do foresee, a method of the game is better: one with `[Guest]` is checked by the compiler and ten times as fast, and [a mark](repairs.md) lets a script answer for a function that is wrong.

## Which one

| | Small | Large |
|---|---|---|
| reaches | public members of your own classes, components in the scene | also private members, UnityEngine, lists and dictionaries |
| can also | | make objects, wait for a `Task` or a coroutine, hear events of C# |
| before the release | nothing, with *Managed Stripping Level* Minimal or Low | **a list, `link.xml`, of what stays of Unity.** What is not in it no plugin finds later |
| in the app with Minimal, Unity's default | 16 KB | 52 KB, and 140 with the list |
| with High | 15 KB, and 46 when your own code is kept | 53 KB, and 198 with the list |

**Take the small one,** and give the game methods for waiting and for Unity. Take the large one when your events need what no method of the game gives, and somebody of your team looks after the list. A game that copies neither pays nothing.

The large door is the small one and a second file. A script or plugin for the small one runs on it without a change, so a later app can go from one to the other.

## The small door

1. Tick *One class for all guests*, and import the sample *Open door, small*, or copy [`OpenDoor.cs`](../unity/Samples/OpenDoor/OpenDoor.cs) into `Assets`.
2. Give it to your guests. It opens the assembly that the file is in; for others write `new OpenDoor(typeof(Player).Assembly, typeof(Shop).Assembly)`.

```csharp
scripts.Add(new OpenDoor());                                     // JavaScript, Lua, Python
new Instance(plugin, new OpenDoor().AddTo(new Imports(), host));  // Rust, C, C++, Go, Kotlin
```

3. With Medium or High, Unity takes out what no code of today calls. Keep your code with a file `Assets/link.xml`: `<linker><assembly fullname="Assembly-CSharp" preserve="all"/></linker>`.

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

`get`, `set` and `call` are a few lines to run before your scripts: [JavaScript](../unity/Samples/OpenDoor/door.js.txt), [Lua](../unity/Samples/OpenDoor/door.lua.txt). A plugin in Rust takes [these](../unity/Samples/OpenDoor/door.rs.txt). The same event lies beside them.

- **Values** are numbers, texts, yes or no, null, enums by their names, and objects.
- **Of two methods with one name and as many arguments** none is called. Arguments with a default have to be there.
- **Each mistake is an error with a sentence,** in Rust a `Result`: a member that Unity took out, a number that does not fit, an object that Unity destroyed, an exception of your method. In a WebGL build Unity leaves out the checks for null in your code, so there such a mistake in your method is no exception.
- **A struct is a copy,** and setting a field of it is an error. A plugin in Rust that gives an object to the game gives it away, and gets it again with `get`.
- **A call** from a script takes 40 to 70 µs on a PC, a read 10 to 14, where a class with `[Guest]` takes 2.

## What the large door has more

Import the sample *Open door, large* in place of the small one. By hand, put [`OpenDoorMore.cs`](../unity/Samples/OpenDoorLarge/OpenDoorMore.cs) and [`link.xml`](../unity/Samples/OpenDoorLarge/link.xml) beside `OpenDoor.cs`. **Go through `link.xml` before you release:** Unity takes out six of seven methods of its own engine at every level, and no download brings one back. It names what nearly every event wants, and in a comment 13 larger types that you may add.

```js
// What only the large door can: Unity itself, an object of its own, an event of the game, and a purchase that takes a while.
const player = get(door.typeOf('Player'), 'Me');
const shop = door.findAt('Canvas/Shop');
set(get(shop, 'transform'), 'localScale', make('UnityEngine.Vector3', 1.5, 1.5, 1));
const up = door.callback();
call(player, 'add_LevelUp', up);
(async () => {
  const bought = await wait(call(player, 'Ask'));
  const level = await wait(up);
  set(player, 'Title', `bought ${bought}, level ${level}`);
})();
```

| [More lines](../unity/Samples/OpenDoorLarge/more.js.txt) for scripts, [in Lua too](../unity/Samples/OpenDoorLarge/more.lua.txt) | |
|---|---|
| `door.findAt("Canvas/Shop", "ShopWindow")` | an object by its place in the scene, or a component of it |
| `make("UnityEngine.Color", 1, 0, 0)`, `array("string", ["a"])` | a new object, a new array |
| `items(list)`, `list.setItem(0, put("a"))` | what is in an array, a list or a dictionary, up to 10,000 |
| `callAll(thing, "TryTake", "key", 1)` | a method with `ref` or `out`: the result, then those |
| `wait(thing)` | the end of a `Task` or of a coroutine that a method gave |
| `door.callback()` | goes where the game wants a function without a result and with up to two arguments, also to `add_LevelUp`. Each call of it is one answer for `wait` |

- **Of several methods** the one that fits best is called, private ones too, and arguments with a default can be left out. Two that fit as well are an error.
- **Close what no plugin shall touch:** `door.Closed.Add("Player.Token")` or `door.Closed.Add("Wallet")`. It holds for `get_Token` and the field behind it. A method of yours that gives the token is another way, and only you know it.
- **Closed from the start:** files, processes, reflection, the network, `AndroidJavaObject`, `Application.OpenURL` and `Quit`. The list keeps accidents out. It is no wall against somebody who writes plugins to harm you.
- **Generic methods, functions with a result and new lists** are not there.

Both doors [ran on an Android phone and an iPad](research/2026-12-31-new-names-and-open-doors-on-devices.md), with Minimal and with High. [What was measured](research/2026-12-28-the-open-door.md)
