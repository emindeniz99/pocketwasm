# What the package adds to a Unity game

`tools/sizes.py` of the repository builds [the game of this folder](Program.cs) with and without each part and writes the difference into this table, into [`WasmSizes.cs`](../Editor/WasmSizes.cs), which the page *Project Settings > WebAssembly* shows, and into the [documents](../../docs/sizes.md). KB of 1,000 bytes: machine
code and metadata of a game for ARM64 with Android's `-Os`, each zipped, by the il2cpp of Unity 6000.0. Unity's own C++ is not in the numbers.

| Part | Minimal | High |
|---|---:|---:|
| **Full**, all of WebAssembly 3.0 | 249.0 | 240.8 |
| **Tiny**, which a new project has | 178.9 | 174.1 |
| Tiny, in a game that asks no server | 148.4 | 141.1 |
| The smallest: that, without all that Tiny has for later | 111.3 | 103.2 |
| Validator | 12.8 | 12.4 |
| SIMD | 13.9 | 12.2 |
| Relaxed SIMD | 1.1 | 0.5 |
| Exceptions | 5.6 | 6.9 |
| Tail calls | 0.9 | 0.7 |
| Typed references | 23.9 | 22.4 |
| Objects | 18.4 | 17.0 |
| Other memories | 3.2 | 3.0 |
| Memory in pieces | 10.6 | 9.9 |
| Translated modules | 8.8 | 9.4 |
| WASI | 4.6 | 6.6 |
| Saved states | 17.2 | 15.4 |
| Saved starts | 8.1 | 8.6 |
| Pausing | 40.3 | 37.7 |
| Stacks | 11.0 | 10.1 |
| Joining | 6.1 | 6.3 |
| Services | 43.6 | 39.3 |
| Files for programs | 11.5 | 11.6 |
| Calls of a trap | 5.2 | 5.0 |
| Faster on phones | 1.4 | 1.2 |
| Unity components | 42.5 | 53.8 |
| Modules from a server | 33.6 | 32.1 |
| Requests of modules | 25.8 | 23.9 |
| Kept modules | 9.3 | 8.5 |
| Programs for threads | 1.9 | 2.8 |
| The browser's engine | 0.1 | 0.3 |
| Signed modules | 6.7 | 9.7 |
| One class for all guests | 56.9 | 49.9 |
| Plugins for them | 22.4 | 15.4 |
| Scripts for them | 32.7 | 30.4 |
| Modules as C# | 9.0 | 2.1 |
| Component Model | 100.3 | 96.1 |
| Async in components | 21.2 | 22.4 |
| `UnityWebRequest`, for a game that does not use it yet | 135.2 | 231.2 |

Full and Tiny are what the package adds, the component included. A line of a part is what a game saves without it, and for the parts that are not in Full what it pays for them.
The game uses each part that it has. With High a game that does not use a class of the package has nothing of it, so there the lines are the most that a part can weigh. It uses `UnityWebRequest` by itself, as most games do. One that does not also pays the last line for modules from a server, and Unity's C++ behind it: in an APK 550 to 620 KB together.

Read a line as good to about 3 KB: zip packs the whole program again each time.
