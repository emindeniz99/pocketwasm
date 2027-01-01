# What the package adds to a Unity game

`tools/sizes.py` of the repository builds [the game of this folder](Program.cs) with and without each part and writes the difference into this table, into [`WasmSizes.cs`](../Editor/WasmSizes.cs), which the page *Project Settings > WebAssembly* shows, and into the [documents](../../docs/sizes.md). KB of 1,000 bytes: machine
code and metadata of a game for ARM64 with Android's `-Os`, each zipped, by the il2cpp of Unity 6000.0. Unity's own C++ is not in the numbers.

| Part | Minimal | High |
|---|---:|---:|
| **Full**, all of WebAssembly 3.0 | 251.1 | 242.6 |
| **Tiny**, which a new project has | 181.7 | 175.9 |
| Tiny, in a game that asks no server | 150.1 | 142.7 |
| The smallest: that, without all that Tiny has for later | 113.1 | 105.2 |
| Validator | 12.7 | 12.4 |
| SIMD | 13.5 | 12.8 |
| Relaxed SIMD | 1.0 | 0.3 |
| Exceptions | 5.2 | 5.7 |
| Tail calls | 0.7 | 0.0 |
| Typed references | 24.2 | 22.2 |
| Objects | 19.1 | 17.8 |
| Other memories | 2.4 | 1.8 |
| Memory in pieces | 10.8 | 10.0 |
| Translated modules | 8.3 | 8.5 |
| WASI | 4.3 | 6.3 |
| Saved states | 17.4 | 15.6 |
| Saved starts | 8.2 | 7.1 |
| Pausing | 39.9 | 37.6 |
| Stacks | 10.1 | 10.2 |
| Joining | 5.7 | 5.6 |
| Services | 43.7 | 39.4 |
| Files for programs | 11.5 | 11.6 |
| Calls of a trap | 4.8 | 4.5 |
| Faster on phones | 1.3 | 0.8 |
| Unity components | 43.8 | 55.0 |
| Modules from a server | 32.8 | 32.5 |
| Requests of modules | 26.0 | 23.2 |
| Kept modules | 8.5 | 7.2 |
| Programs for threads | 1.4 | 3.1 |
| The browser's engine | 0.2 | 1.1 |
| Signed modules | 6.4 | 9.6 |
| One class for all guests | 57.0 | 50.7 |
| Plugins for them | 22.0 | 14.6 |
| Scripts for them | 32.7 | 30.5 |
| Modules as C# | 7.7 | 3.0 |
| Component Model | 101.5 | 95.5 |
| Async in components | 22.1 | 20.7 |
| `UnityWebRequest`, for a game that does not use it yet | 135.2 | 231.2 |

Full and Tiny are what the package adds, the component included. A line of a part is what a game saves without it, and for the parts that are not in Full what it pays for them.
The game uses each part that it has. With High a game that does not use a class of the package has nothing of it, so there the lines are the most that a part can weigh. It uses `UnityWebRequest` by itself, as most games do. One that does not also pays the last line for modules from a server, and Unity's C++ behind it: in an APK 550 to 620 KB together.

Read a line as good to about 3 KB: zip packs the whole program again each time.
