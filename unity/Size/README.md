# What the package adds to a Unity game

`tools/sizes.py` of the repository builds [the game of this folder](Program.cs) with and without each part and writes the difference into this table, into [`WasmSizes.cs`](../Editor/WasmSizes.cs), which the page *Project Settings > WebAssembly* shows, and into the [documents](../../docs/sizes.md). KB of 1,000 bytes: machine
code and metadata of a game for ARM64 with Android's `-Os`, each zipped, by the il2cpp of Unity 6000.0. Unity's own C++ is not in the numbers.

| Part | Minimal | High |
|---|---:|---:|
| **Full**, all of WebAssembly 3.0 | 248.9 | 240.7 |
| **Tiny**, which a new project has | 179.1 | 173.9 |
| Tiny, in a game that asks no server | 148.5 | 140.9 |
| The smallest: that, without all that Tiny has for later | 110.8 | 102.8 |
| Validator | 12.2 | 12.3 |
| SIMD | 14.2 | 12.4 |
| Relaxed SIMD | 0.8 | 0.9 |
| Exceptions | 5.4 | 6.9 |
| Tail calls | 0.8 | 0.9 |
| Typed references | 23.8 | 22.5 |
| Objects | 18.3 | 17.3 |
| Other memories | 3.4 | 3.1 |
| Memory in pieces | 10.2 | 10.0 |
| Translated modules | 8.6 | 9.2 |
| WASI | 4.7 | 6.9 |
| Saved states | 17.2 | 15.5 |
| Saved starts | 7.5 | 8.4 |
| Pausing | 40.6 | 37.9 |
| Stacks | 11.4 | 10.4 |
| Joining | 5.9 | 6.8 |
| Services | 43.6 | 39.4 |
| Files for programs | 11.5 | 11.6 |
| Calls of a trap | 5.0 | 5.0 |
| Faster on phones | 1.5 | 1.5 |
| Unity components | 42.3 | 53.8 |
| Modules from a server | 33.3 | 32.9 |
| Requests of modules | 25.8 | 24.3 |
| Kept modules | 9.3 | 8.7 |
| Programs for threads | 1.8 | 3.1 |
| The browser's engine | 0.0 | 0.4 |
| Signed modules | 6.6 | 9.7 |
| One class for all guests | 57.0 | 49.7 |
| Plugins for them | 22.5 | 15.0 |
| Scripts for them | 32.9 | 30.2 |
| Modules as C# | 9.0 | 2.5 |
| Component Model | 100.7 | 96.2 |
| Async in components | 22.2 | 22.1 |
| `UnityWebRequest`, for a game that does not use it yet | 135.2 | 231.2 |

Full and Tiny are what the package adds, the component included. A line of a part is what a game saves without it, and for the parts that are not in Full what it pays for them.
The game uses each part that it has. With High a game that does not use a class of the package has nothing of it, so there the lines are the most that a part can weigh. It uses `UnityWebRequest` by itself, as most games do. One that does not also pays the last line for modules from a server, and Unity's C++ behind it: in an APK 550 to 620 KB together.

Read a line as good to about 3 KB: zip packs the whole program again each time.
