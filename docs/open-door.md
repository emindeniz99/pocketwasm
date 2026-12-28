# The open door: the whole game for your own plugins

**A plugin or script behind this door can do all that your app can do:** give goods, buy, spend, call your server with the player's session. Give it to plugins that your own team writes, and take only [signed ones](../unity/server.md). For plugins of partners or players write [a class with `[Guest]`](guests.md) that has a few functions.

A plugin of a later day can use only the functions that your game gave on the day of its release. `OpenDoor` finds the rest by name: your classes, their members, private ones too, and the objects of the scene. It uses the reflection of C#.

```js
// An event three years later. Nobody wrote anything for it before the release.
if (app.class('Player').Me.Level >= 5) {
  const shop = app.find('Canvas/Shop');              // also a window that is switched off
  shop.GetComponent(app.class('ShopWindow')).Open('winter');
  app.find('Canvas/Shop/Price', 'Label').text = '3 €';
  shop.transform.localScale = app.make('UnityEngine.Vector3', 1.2, 1.2, 1);
  app.class('Inventory').Add('key', 3);
}
```

**It is a file to copy and has no tick.** A game that does not copy it has 0 KB of it and no such door.

## Build it in

1. Tick *One class for all guests* in *Project Settings > WebAssembly*.
2. Import the sample *Open door* in the Package Manager, or copy [`OpenDoor.cs`](../unity/Samples/OpenDoor/OpenDoor.cs), [`link.xml`](../unity/Samples/OpenDoor/link.xml) and [`Checks.cs`](../src/WasmCore/Checks.cs) into `Assets`.
3. **Edit `link.xml` before you release.** It says what stays in the app for plugins of later, and no download brings the rest.
4. Give the door to your guests:

```csharp
var door = new OpenDoor();              // Assembly-CSharp, and the harmless parts of Unity
door.Closed.Add("Player.Token");        // never these
door.Closed.Add("Wallet");

scripts.Give(door);                                     // JavaScript, Lua, Python
new Instance(plugin, door.AddTo(new Imports(), host));  // Rust, C, C++, Go, Kotlin
```

Your classes stand in an assembly definition? Name it: `new OpenDoor(OpenDoor.Usual().Append("MyGame.Shop").ToArray())`, with a line for it in `link.xml`.

Run [`door.js`](../unity/Samples/OpenDoor/door.js.txt) or [`door.lua`](../unity/Samples/OpenDoor/door.lua.txt) before your scripts. They make `app` of the door, as above. A plugin in Rust takes [`door.rs`](../unity/Samples/OpenDoor/door.rs.txt). The same event in [Lua](../unity/Samples/OpenDoor/later.lua.txt) and [Rust](../unity/Samples/OpenDoor/later.rs.txt) lies beside it.

## What a guest can do

| `app` in JavaScript and Lua | The door itself | |
|---|---|---|
| `app.class("Inventory")` | `typeOf` | a class with its static members, by its whole name |
| `app.find("Canvas/Shop")`, `app.find("", "ShopWindow")` | `find` | an object of the scene, a component of it, or the first component anywhere. Null: there is none |
| `app.make("UnityEngine.Color", 1, 0, 0)` | `make` | a new object |
| `app.array("string", ["a", "b"])` | `makeArray` | a new array |
| `x.Level`, `x.Level = 3`, `x.Open("gems")` | `get`, `set`, `call` | fields, properties, methods |
| `x.callAll("TryTake", "key", 1)` | `callAll` | a method with `ref` or `out`: the result, then those |
| `x.items()`, `x.put(0, "a")` | `items`, `setItem` | what is in an array, a list or a dictionary, up to 10,000 |
| `await x.wait()`, in Lua `x.wait()` | `wait` | the end of a `Task` or of a coroutine that a method gave |
| `const up = app.callback(); player.add_LevelUp(up); await up.wait()` | `callback` | an event of C#, or any parameter that is a function without a result and with up to two arguments. Each call of it is one answer. The last 1,000 are kept |

- **Overloads:** the method that fits best is called. A whole number goes to `int` before `long`, `double` and `float`. Arguments with a default can be left out.
- **An enum is the text of its name,** in both directions.
- **A struct is a copy.** `x.position.x = 3` changes the copy only. Make a new `Vector3` and set `x.position`.
- **An object of a class that is not open** can be held and given back to the game. A guest can neither read nor call anything of it.
- **Generic methods, addresses, `Span`** and operators as `+` are not there. Unity has a `GetComponent(Type)` beside its generic one, and `op_Addition` is a method.
- **Every mistake is an error in the script,** and a `Result` in Rust: a wrong name, a wrong argument, an exception of your method, an object that Unity destroyed.

## What is open, and what is not

`OpenDoor.Usual()` is a list of assemblies and namespaces, and you can change it: it is your file.

- **Open:** all types of `Assembly-CSharp`, private members too. The public members of the namespaces `UnityEngine`, `SceneManagement`, `Events`, `UI`, `EventSystems` and `TMPro`, out of nine assemblies of Unity.
- **Not open:** files, processes, threads, reflection and everything else of `System`, the network, `AndroidJavaObject`, `Application.OpenURL` and `Quit`, and the door itself. `GetType()` belongs to `System.Object`, so a guest gets no `Type` that way either.
- **`Closed` holds for the ways around a member:** `Token`, `get_Token` and the field behind it. A method of yours that gives the token is another way, and only you know it.

The list keeps accidents and curious plugins out. It is no wall against somebody who writes plugins to harm you: your own classes can send requests and give goods.

## What stays in the app

Unity's linker takes out what no code names, and a plugin of next year is no code of today's app. We gave it a small game with the real UnityEngine of Unity 6000.0, with *Strip Engine Code*. The table has the public methods that stay:

| *Managed Stripping Level* | the game's own, of 6 | `UnityEngine.CoreModule`, of 6,424 | the same with `link.xml` |
|---|---:|---:|---:|
| Minimal, Low | 6 | 918 | 1,191 |
| Medium | 4 | 913 | 1,191 |
| High | 4 | 891 | 1,169 |

- **Your own code stays with Minimal and Low.** With Medium and High the line `<assembly fullname="Assembly-CSharp" preserve="all"/>` keeps it.
- **Of Unity's engine you lose most at every level.** Without `link.xml` the test game had no `PlayerPrefs.GetInt` and no `Time.timeScale` to set. The sample's list has what nearly every event wants. It also names the types that you may add: camera, sprites, materials, animation, sound.
- **`link.xml` and not `[Preserve]`:** the attribute works only on code that you can edit, and you would need it on each member.
- **Try it in a release build.** The editor and Mono strip nothing, so a missing member shows only on the device. Write a script that names what you count on, such as `app.class("UnityEngine.Time").timeScale`, and run it there: what is gone is an error with its name.

| What it adds to the app, ARM64, zipped, as in an APK | Minimal, Unity's default | High |
|---|---:|---:|
| `OpenDoor.cs` alone | 72 KB | 153 KB |
| your own code, kept whole | 0, it stays anyway | +38 KB for our small game, more for a large one |
| lists and dictionaries | +10 KB | +10 KB |
| 19 types of Unity, and with High the whole of Unity UI | +82 KB | +104 KB |
| **all of it, `link.xml` as it is** | **165 KB** | **305 KB** |
| the 13 larger types that its comment names, not in it | about +340 KB | |
| all of `UnityEngine.CoreModule`, not in it | +2,100 KB | +2,200 KB |

**What you can leave out of the list,** measured with Minimal by taking it out alone: `Object` 18 KB, `Transform` and `RectTransform` 15, the scenes 14, the four structs 14, `GameObject` with `Component` and `MonoBehaviour` 12, `Canvas` 5. No line of it weighs most, and your own functions still work without any of them.

High shows more because it had taken more out before. The game is [a small one](../test/OpenDoor/strip/Game.cs) with a script engine; a real one uses part of it already. Unity's own C++, which *Strip Engine Code* makes smaller, is not in the numbers.

## What it costs to call

| One call, IL2CPP on a PC | |
|---|---:|
| `Inventory.Add` from C# itself | 0.06 µs |
| over a kept `MethodInfo` | 0.2 to 0.3 µs |
| over a `MethodInfo` that is looked for each time | 2.1 µs |
| over the door, from C# | 3.3 µs |
| from JavaScript or Lua over a class with `[Guest]` | 1.6 to 2.4 µs |
| the same as `bag.Add("key", 1)` over the door | 50 to 85 µs |
| that with *Fast JavaScript* or *Fast Lua* | 8 to 14 µs |

The door keeps what it found, so a wrong name costs no search. Its call takes longer than the one through reflection because it compares each argument with each overload. In a script most of the time goes into the records with five fields that carry a value. A call leaves some 400 bytes of garbage in C#. **An event with a hundred calls does not notice. For something in each frame give a class with `[Guest]`.** The first use takes 5 ms.

## Where it runs

All 375 tests pass on .NET, on Mono as the editor has it, and as IL2CPP programs for x64 with each of the four stripping levels. In a WebGL build in Chromium 373 pass. The other two count garbage and were left out: a page collects it between two frames, and the test is one. **No phone and no whole Unity project has run it yet.** Unity 2022.3 was not tried either. A callback that gets a struct needs an IL2CPP that runs generic code nobody compiled, as 6000.0 does.

**In WebGL** Unity leaves out the checks for null in your code. So a method of yours that would end in a `NullReferenceException` elsewhere goes on with a wrong value there.

[What was measured, and what came out on the way](research/2026-12-28-the-open-door.md)
