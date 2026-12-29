# What the package adds to a Unity game

`tools/sizes.py` of the repository builds [the game of this folder](Program.cs) with and without each part and writes the difference into this table, into [`WasmSizes.cs`](../Editor/WasmSizes.cs), which the page *Project Settings > WebAssembly* shows, and into the [documents](../../docs/sizes.md). KB of 1,000 bytes: machine
code and metadata of a game for ARM64 with Android's `-Os`, each zipped, by the il2cpp of Unity 6000.0. Unity's own C++ is not in the numbers.

| Part | Minimal | High |
|---|---:|---:|
| **Full**, all of WebAssembly 3.0 | 255.6 | 240.7 |
| **Tiny**, which a new project has | 189.7 | 173.9 |
| Tiny, in a game that asks no server | 148.5 | 140.9 |
| The smallest: that, without all that Tiny has for later | 110.8 | 102.8 |
| Validator | 9.1 | 12.3 |
| SIMD | 10.4 | 12.4 |
| Relaxed SIMD | 0.4 | 0.9 |
| Exceptions | 3.8 | 6.9 |
| Tail calls | 0.2 | 0.9 |
| Typed references | 24.0 | 22.5 |
| Objects | 17.1 | 17.3 |
| Other memories | 2.1 | 3.1 |
| Memory in pieces | 8.1 | 10.0 |
| Translated modules | 6.7 | 9.2 |
| WASI | 3.5 | 6.9 |
| Saved states | 14.3 | 15.5 |
| Saved starts | 5.5 | 8.4 |
| Pausing | 37.4 | 37.9 |
| Stacks | 8.0 | 10.4 |
| Joining | 4.0 | 6.8 |
| Services | 39.1 | 39.4 |
| Files for programs | 8.3 | 11.6 |
| Calls of a trap | 4.1 | 5.0 |
| Faster on phones | 0.8 | 1.5 |
| Unity components | 49.0 | 53.8 |
| Modules from a server | 40.0 | 32.9 |
| Requests of modules | 25.9 | 24.3 |
| Kept modules | 16.0 | 8.7 |
| Programs for threads | 1.8 | 3.1 |
| The browser's engine | 1.1 | 0.4 |
| Signed modules | 6.6 | 9.7 |
| One class for all guests | 57.2 | 49.7 |
| Plugins for them | 20.6 | 15.0 |
| Scripts for them | 31.2 | 30.2 |
| Modules as C# | 10.0 | 2.5 |
| Component Model | 104.4 | 96.2 |
| Async in components | 23.0 | 22.1 |
| `UnityWebRequest`, for a game that does not use it yet | 135.2 | 231.2 |

Full and Tiny are what the package adds, the component included. A line of a part is what a game saves without it, and for the parts that are not in Full what it pays for them.
The game uses each part that it has. With High a game that does not use a class of the package has nothing of it, so there the lines are the most that a part can weigh. It uses `UnityWebRequest` by itself, as most games do. One that does not also pays the last line for modules from a server, and Unity's C++ behind it: in an APK 550 to 620 KB together.

Read a line as good to about 3 KB: zip packs the whole program again each time.
