# What the package adds to a Unity game

`tools/sizes.py` of the repository builds [the game of this folder](Program.cs) with and without each part and writes the difference into this table, into [`WasmSizes.cs`](../Editor/WasmSizes.cs), which the page *Project Settings > WebAssembly* shows, and into the [documents](../../docs/sizes.md). KB of 1,000 bytes: machine
code and metadata of a game for ARM64 with Android's `-Os`, each zipped, by the il2cpp of Unity 6000.0. Unity's own C++ is not in the numbers.

| Part | Minimal | High |
|---|---:|---:|
| **Full**, which a new project has | 201.0 | 194.4 |
| **Tiny**, for modules from a server | 120.7 | 111.9 |
| Validator | 10.5 | 11.6 |
| SIMD | 10.6 | 12.0 |
| Relaxed SIMD | 0.8 | 0.1 |
| Exceptions | 4.2 | 5.0 |
| Tail calls | 0.2 | 0.1 |
| Typed references | 25.2 | 23.5 |
| Objects | 20.2 | 18.3 |
| Other memories | 3.1 | 1.8 |
| Memory in pieces | 1.1 | 0.5 |
| WASI | 5.1 | 5.0 |
| Saved states | 6.5 | 8.1 |
| Saved starts | 2.9 | 2.3 |
| Pausing | 9.9 | 8.9 |
| Stacks | 7.0 | 7.9 |
| Joining | 5.2 | 6.8 |
| Services | 16.4 | 14.5 |
| Files for programs | 9.6 | 9.3 |
| Calls of a trap | 4.8 | 4.0 |
| Faster on phones | 0.8 | 0.3 |
| Unity components | 24.7 | 26.8 |
| Modules from a server | 6.5 | 6.5 |
| Kept modules | 5.6 | 5.2 |
| Translated modules | 4.1 | 4.5 |
| Programs for threads | 3.5 | 3.0 |
| The browser's engine | 0.6 | 0.9 |
| Signed modules | 5.6 | 9.2 |
| One class for all guests | 51.7 | 46.3 |
| Plugins for them | 19.1 | 16.1 |
| Scripts for them | 28.7 | 27.3 |
| Component Model | 99.6 | 93.5 |
| Async in components | 22.2 | 19.8 |
| `UnityWebRequest`, for a game that does not use it yet | 135.2 | 231.2 |

Full and Tiny are what the package adds, the component included. A line of a part is what a game saves without it, and for the parts that are not in Full what it pays for them.
The game uses each part that it has. With High a game that does not use a class of the package has nothing of it, so there the lines are the most that a part can weigh. It uses `UnityWebRequest` by itself, as most games do. One that does not also pays the last line for modules from a server, and Unity's C++ behind it: in an APK 550 to 620 KB together.

Read a line as good to about 3 KB: zip packs the whole program again each time.
