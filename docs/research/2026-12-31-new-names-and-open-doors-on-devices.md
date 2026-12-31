# The new names and the open doors on devices

2026-12-31, the core under its new name PocketWasm: f8cc49cb. On a Moto G Play 2024 with Android 14 and an iPad Pro 11" with an M5 and iPadOS 27.2.1. Unity 6000.3.27f2, IL2CPP, ARM64, Release, stripping level Minimal where nothing else is said.

**All of it is right on both devices, and nothing crashed.** The two open doors keep what [their page](../open-door.md) promises, with Minimal and with High. The new names cost the start nothing.

| | Moto | iPad |
|---|---|---|
| the whole trial | 23 of 23 parts right | 23 of 23 parts right |
| the app of *Tiny*, and what a server brings later | 52 of 52 right | 52 of 52 right |
| **small door,** Minimal | 152 tests, 0 wrong | 152 tests, 0 wrong |
| small door, High, with the line that keeps the game | 152 tests, 0 wrong | 152 tests, 0 wrong |
| small door, High, without that line | 4 tests, 0 wrong | 4 tests, 0 wrong |
| **large door,** Minimal, with its `link.xml` | 276 tests, 0 wrong | 276 tests, 0 wrong |
| large door, High, with its `link.xml` | 276 tests, 0 wrong | 276 tests, 0 wrong |
| the longest frame of the first start of QuickJS from a file, 2 ms in each frame | 17.8 ms, 17.9 before | 16.7 ms, 16.7 before |

There is no failure to quote.

## The doors

**The tests are those of `test/OpenDoor`,** with the same scripts and the same plugin in Rust, in a player with the real UnityEngine. [make.sh](2026-12-31-new-names-and-open-doors-on-devices/make.sh) writes the project. It has the ticks of a new project and *One class for all guests*, and door, game and tests lie in `Assembly-CSharp`, as when a game copies the sample.

**What had to be other than in the stand-in for Unity,** and is no fault of the door:

- The scene is a real one, and `Music` lies in `DontDestroyOnLoad`.
- What comes after an `await` runs in the next frame. A game that waits for such a `Task` with `Thread.Sleep` or `.Result` on the main thread waits for ever; the tests give frames.
- A coroutine begins at once, and not in the next frame.

**What stripping leaves:**

- **All 19 types of `link.xml` that belong to UnityEngine are there,** with Minimal and with High, and of the 1,065 names that they have in the editor all but 58. Those are no loss: `rigidbody`, `camera` and others that Unity keeps in the editor only to say what is new, and `runInEditMode`.
- **A `Text` that only the scene has, and no C# names,** is found and set with both levels: `door.findAt("Hud/Price", "UnityEngine.UI.Text")`.
- **What the list does not name is mostly gone,** as the page says. Each time the guest got a sentence:

```text
no class UnityEngine.Rigidbody of the game is open or in the app
UnityEngine.Application has no public systemLanguage, or Unity took it out of the app
```

- With High and without the line that keeps the game, `Player.Two`, `Player.Written` and the class `Never` are gone, and a guest hears it in the same way.

**Refusals** come as errors in all runs: wrong values, closed classes, names of ten million letters, a destroyed object, an exception of the game, a call there and back without end.

## The start

One start in each start of the app, five on the Moto and four on the iPad, at 60 frames a second, [as before](2026-12-29-a-start-without-a-stutter-on-a-phone.md). In one frame it takes 86.2 ms on the Moto and 33.3 on the iPad; before 86.3 and 33.3.

`Frames.cs` still had the old names and is repaired. Nothing else on the way needed a change.

## What was not run

- An iPhone, a 32-bit phone, Unity 2022.3 and WebGL with the doors.
- The doors in a whole game with packages of its own, such as TextMeshPro.
- An app with the large door and without `link.xml`.
- Whether `Application.OpenURL` opens nothing was read from the error; nobody looked at the screen.
