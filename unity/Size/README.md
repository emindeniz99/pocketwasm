# What the package adds to a Unity game

`tools/sizes.py` of the repository builds [the game of this folder](Program.cs) with and without each part and writes the difference into this table, into [`WasmSizes.cs`](../Editor/WasmSizes.cs), which the page *Project Settings > WebAssembly* shows, and into the [documents](../../docs/sizes.md). KB of 1,000 bytes: machine
code and metadata of a game for ARM64 with Android's `-Os`, each zipped, by the il2cpp of Unity 6000.0. Unity's own C++ is not in the numbers.

| Part | Minimal | High |
|---|---:|---:|
| **Full**, all of WebAssembly 3.0 | 360.3 | 361.6 |
| **Tiny**, which a new project has | 181.2 | 176.4 |
| Tiny, in a game that asks no server | 150.7 | 142.4 |
| The smallest: that, without all that Tiny has for later | 113.7 | 106.1 |
| Validator | 11.9 | 13.1 |
| SIMD | 13.2 | 13.3 |
| Relaxed SIMD | 0.2 | 1.5 |
| Exceptions | 4.3 | 6.2 |
| Tail calls | 0.1 | 0.6 |
| Typed references | 23.9 | 22.7 |
| Objects | 19.0 | 18.3 |
| Other memories | 1.9 | 3.1 |
| Memory in pieces | 9.5 | 10.8 |
| Translated modules | 8.3 | 8.5 |
| WASI | 3.3 | 5.7 |
| Saved states | 17.4 | 16.0 |
| Saved starts | 6.8 | 7.6 |
| Pausing | 39.0 | 38.8 |
| Stacks | 9.6 | 10.6 |
| Joining | 4.2 | 6.3 |
| Services | 42.3 | 39.6 |
| Files for programs | 10.7 | 12.3 |
| Sockets | 108.2 | 116.6 |
| Calls of a trap | 4.6 | 5.4 |
| Faster on phones | 0.6 | 1.1 |
| Unity components | 42.5 | 55.3 |
| Modules from a server | 32.9 | 33.0 |
| Requests of modules | 25.8 | 24.4 |
| Kept modules | 8.6 | 7.7 |
| Programs for threads | 2.1 | 2.4 |
| The browser's engine | 0.8 | 0.7 |
| Signed modules | 4.9 | 9.1 |
| One class for all guests | 58.3 | 51.5 |
| Plugins for them | 22.2 | 15.7 |
| Scripts for them | 33.9 | 30.9 |
| Modules as C# | 7.5 | 2.7 |
| Component Model | 104.0 | 96.1 |
| Async in components | 21.8 | 20.8 |
| `UnityWebRequest`, for a game that does not use it yet | 135.2 | 231.2 |

Full and Tiny are what the package adds, the component included. A line of a part is what a game saves without it, and for the parts that are not in Full what it pays for them.
The game uses each part that it has. With High a game that does not use a class of the package has nothing of it, so there the lines are the most that a part can weigh. It uses `UnityWebRequest` by itself, as most games do. One that does not also pays the last line for modules from a server, and Unity's C++ behind it: in an APK 550 to 620 KB together.

Read a line as good to about 3 KB: zip packs the whole program again each time.
