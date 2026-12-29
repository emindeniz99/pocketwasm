# What the package adds to a Unity game

`tools/sizes.py` of the repository builds [the game of this folder](Program.cs) with and without each part and writes the difference into this table, into [`WasmSizes.cs`](../Editor/WasmSizes.cs), which the page *Project Settings > WebAssembly* shows, and into the [documents](../../docs/sizes.md). KB of 1,000 bytes: machine
code and metadata of a game for ARM64 with Android's `-Os`, each zipped, by the il2cpp of Unity 6000.0. Unity's own C++ is not in the numbers.

| Part | Minimal | High |
|---|---:|---:|
| **Full**, all of WebAssembly 3.0 | 247.9 | 240.5 |
| **Tiny**, which a new project has | 178.7 | 174.1 |
| Tiny, in a game that asks no server | 148.7 | 141.0 |
| The smallest: that, without all that Tiny has for later | 110.5 | 102.8 |
| Validator | 14.0 | 12.5 |
| SIMD | 14.8 | 12.5 |
| Relaxed SIMD | 1.0 | 1.0 |
| Exceptions | 6.1 | 6.9 |
| Tail calls | 0.9 | 0.7 |
| Typed references | 23.9 | 22.4 |
| Objects | 18.1 | 16.7 |
| Other memories | 4.0 | 4.0 |
| Memory in pieces | 10.2 | 10.5 |
| Translated modules | 9.4 | 9.7 |
| WASI | 6.1 | 7.0 |
| Saved states | 16.6 | 15.6 |
| Saved starts | 7.7 | 8.6 |
| Pausing | 41.5 | 38.3 |
| Stacks | 10.5 | 10.6 |
| Joining | 6.2 | 7.7 |
| Services | 42.2 | 39.5 |
| Files for programs | 12.0 | 11.5 |
| Calls of a trap | 5.7 | 5.8 |
| Faster on phones | 1.5 | 1.2 |
| Unity components | 41.8 | 53.2 |
| Modules from a server | 32.8 | 33.1 |
| Requests of modules | 25.1 | 24.4 |
| Kept modules | 8.4 | 8.5 |
| Programs for threads | 2.7 | 2.1 |
| The browser's engine | 0.8 | 0.1 |
| Signed modules | 6.4 | 9.5 |
| One class for all guests | 56.7 | 49.0 |
| Plugins for them | 21.2 | 14.7 |
| Scripts for them | 32.3 | 29.7 |
| Modules as C# | 9.0 | 2.8 |
| Component Model | 100.7 | 95.8 |
| Async in components | 21.6 | 21.8 |
| `UnityWebRequest`, for a game that does not use it yet | 135.2 | 231.2 |

Full and Tiny are what the package adds, the component included. A line of a part is what a game saves without it, and for the parts that are not in Full what it pays for them.
The game uses each part that it has. With High a game that does not use a class of the package has nothing of it, so there the lines are the most that a part can weigh. It uses `UnityWebRequest` by itself, as most games do. One that does not also pays the last line for modules from a server, and Unity's C++ behind it: in an APK 550 to 620 KB together.

Read a line as good to about 3 KB: zip packs the whole program again each time.
