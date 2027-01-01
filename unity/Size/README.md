# What the package adds to a Unity game

`tools/sizes.py` of the repository builds [the game of this folder](Program.cs) with and without each part and writes the difference into this table, into [`WasmSizes.cs`](../Editor/WasmSizes.cs), which the page *Project Settings > WebAssembly* shows, and into the [documents](../../docs/sizes.md). KB of 1,000 bytes: machine
code and metadata of a game for ARM64 with Android's `-Os`, each zipped, by the il2cpp of Unity 6000.0. Unity's own C++ is not in the numbers.

| Part | Minimal | High |
|---|---:|---:|
| **Full**, all of WebAssembly 3.0 | 250.9 | 242.8 |
| **Tiny**, which a new project has | 181.3 | 175.6 |
| Tiny, in a game that asks no server | 150.1 | 142.7 |
| The smallest: that, without all that Tiny has for later | 113.3 | 104.9 |
| Validator | 12.3 | 12.8 |
| SIMD | 13.6 | 12.9 |
| Relaxed SIMD | 1.2 | 0.5 |
| Exceptions | 5.4 | 6.2 |
| Tail calls | 0.8 | 0.4 |
| Typed references | 24.0 | 23.1 |
| Objects | 19.1 | 18.0 |
| Other memories | 2.4 | 2.3 |
| Memory in pieces | 10.8 | 10.5 |
| Translated modules | 8.3 | 8.8 |
| WASI | 3.9 | 6.7 |
| Saved states | 17.6 | 15.9 |
| Saved starts | 8.1 | 7.7 |
| Pausing | 40.1 | 37.9 |
| Stacks | 10.0 | 10.8 |
| Joining | 5.6 | 5.8 |
| Services | 42.7 | 39.7 |
| Files for programs | 11.5 | 11.9 |
| Calls of a trap | 4.8 | 5.3 |
| Faster on phones | 1.3 | 1.1 |
| Unity components | 44.4 | 55.5 |
| Modules from a server | 32.8 | 32.7 |
| Requests of modules | 25.6 | 23.6 |
| Kept modules | 8.3 | 7.5 |
| Programs for threads | 2.2 | 2.6 |
| The browser's engine | 0.7 | 0.5 |
| Signed modules | 6.2 | 9.1 |
| One class for all guests | 57.7 | 51.4 |
| Plugins for them | 22.5 | 15.7 |
| Scripts for them | 33.7 | 31.7 |
| Modules as C# | 7.6 | 2.7 |
| Component Model | 101.5 | 95.2 |
| Async in components | 22.3 | 20.8 |
| `UnityWebRequest`, for a game that does not use it yet | 135.2 | 231.2 |

Full and Tiny are what the package adds, the component included. A line of a part is what a game saves without it, and for the parts that are not in Full what it pays for them.
The game uses each part that it has. With High a game that does not use a class of the package has nothing of it, so there the lines are the most that a part can weigh. It uses `UnityWebRequest` by itself, as most games do. One that does not also pays the last line for modules from a server, and Unity's C++ behind it: in an APK 550 to 620 KB together.

Read a line as good to about 3 KB: zip packs the whole program again each time.
