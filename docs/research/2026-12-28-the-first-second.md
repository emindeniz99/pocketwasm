# The first second of an event, and what stays in memory

2026-12-28, the core at 5bda35bfb, on a Moto G Play 2024 with Android 14. Unity 6000.3.27f2, IL2CPP, ARM64, Release, stripping level Minimal. [The night on a phone](2026-12-28-a-night-on-a-phone.md) left two questions open: the first event after a start holds the app for a second, and Unity's memory grows by 47 KB an hour with the events.

**Both come from `OnGUI`, the old windows of Unity, with which the demo game draws.** The engine, the scripts and the class `UnityGame` have no part in them. With Unity UI the first window took 67 ms, and its texts left nothing.

## 1. The first second

Five starts of the app for each row, the median of the longest frame:

| | longest frame, ms |
|---|---:|
| the first event, as in the night | **819** |
| `OnGUI` draws a label and a button first, without any event | 852 |
| the first event after that | **50** |
| the same, and another thread has prepared the script | **33** |
| the same event again, or another one | 17 |
| a first window of Unity UI: a canvas, a button, a text | 67 |

**`OnGUI` costs this once in each start of the app.** One that draws nothing takes 485 ms, and the first label after it 301 ms. In a development build the thread of the game waited 976 of 986 ms for the thread that talks to the graphics chip, inside of Unity's own marker `GUI.Repaint`. That is one start.

**What is ours takes 34 ms together,** the event `wheel` with 95 KB:

| The step | ms |
|---|---:|
| the files and what the player has | 2.4 |
| the module: read and checked | 5.2 |
| `NAME.json` | 1.6 |
| `EventHost` | 5.2 |
| `JzScript`: the instance, and the types of its functions | 6.4 |
| all functions translated | 7.1 |
| `host.Begin` | 1.2 |
| `start()` of the script | 4.7 |

The same event a second time takes 4 ms. With another thread that prepares it, some 12 ms of the first start go to that thread, but `start()` takes 17 ms instead of 5. Why was not looked for.

[A live game](../live-game.md) says how a game gets all of it behind its loading screen.

## 2. What stays in Unity's memory

Each part alone, four rounds of 50, with a new scene after each tenth one. Bytes that stay in Unity's own memory for each time, one number for each round:

| | bytes each time |
|---|---:|
| the five events by turns | 419, 267, 225, −2,219 |
| the same in another start | 420, 289, 233, 344 |
| **the same, `OnGUI` draws nothing** | **27, 2, 328, 0** |
| **the same, no pictures** | **27, −17, 17, 0** |
| the same, no sounds and effects | 252, 225, 429, 225 |
| the same, none of the three | 27, 0, 0, 0 |
| a picture of the app, loaded and dropped | 28, −10,272, 1, 0 |
| a picture made of a file, and destroyed | 32, 10, 0, 20 |
| `OnGUI` draws a picture of the app | 31, 1,024, 0, 0 |
| a sound, there | 27, 0, 164, 0 |
| a sound, not there | 27, 0, 0, 0 |
| an effect, there | 33, 0, 0, 4 |
| an effect, not there | 27, 0, 0, 0 |
| a warning with its stack | 27, 0, 0, 0 |
| `OnGUI` draws the same label | 28, 0, 41, 0 |
| `OnGUI` draws another label each time | 3,418, −782, 3,327, 3,573 |

One large number among zeros is something that Unity makes or frees once. What counts is a row that has them in each round.

**It is what `OnGUI` keeps of what it drew.** The events leave something only when it draws their windows with pictures. The same pictures, loaded and not drawn, leave nothing: they come from the app, and `UnityGame` destroys those that it made of a file.

**For texts it has no end.** A label with another text each time, 48,000 texts long: Unity's memory grew by 8 bytes for each and the C library's by 19, evenly from the 6,000th text to the last. It did not come back when nobody drew any more. A text of Unity UI, changed 6,000 times, left nothing after the first thousand.

For a game this is little: 47 KB an hour in the night, with an event each minute. Nothing was repaired, because nothing of ours is left over. A picture that is drawn alone leaves nothing, but the five events with theirs do: which of `OnGUI`'s stores holds them was not looked for.

---

[First.cs](2026-12-28-the-first-second/First.cs) is the app. [make.sh](2026-12-28-the-first-second/make.sh) writes its project, with stopwatches and switches in the copies of `DemoGame.cs` and `UnityGame.cs` ([marks.py](2026-12-28-the-first-second/marks.py)), and [first.sh](2026-12-28-the-first-second/first.sh) starts it anew each time. [table.py](2026-12-28-the-first-second/table.py) makes the medians.

**What this does not say:** nothing about UI Toolkit or TextMesh Pro, which were not tried, about iOS, or about a phone with OpenGL ES.
