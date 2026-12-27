# What the package adds to a Unity game

`tools/sizes.py` of the repository builds [the game of this folder](Program.cs) with and without each part and writes the difference into this table, into [`WasmSizes.cs`](../Editor/WasmSizes.cs), which the page *Project Settings > WebAssembly* shows, and into the [documents](../../docs/sizes.md). KB of 1,000 bytes: machine
code and metadata of a game for ARM64 with Android's `-Os`, each zipped, by the il2cpp of Unity 6000.0. Unity's own C++ is not in the numbers.

| Part | Minimal | High |
|---|---:|---:|
| **Full**, which a new project has | 203.6 | 196.2 |
| **Tiny**, for modules from a server | 131.2 | 122.8 |
| Validator | 9.8 | 10.6 |
| SIMD | 9.6 | 9.8 |
| Relaxed SIMD | 1.0 | 0.1 |
| Exceptions | 3.8 | 4.6 |
| Tail calls | 0.1 | 0.1 |
| Typed references | 25.6 | 23.4 |
| Objects | 18.4 | 17.6 |
| Other memories | 2.4 | 1.0 |
| Memory in pieces | 1.7 | 0.1 |
| WASI | 5.2 | 4.8 |
| Saved states | 6.6 | 6.7 |
| Saved starts | 2.6 | 2.3 |
| Pausing | 8.5 | 8.4 |
| Stacks | 7.0 | 6.5 |
| Joining | 5.4 | 6.0 |
| Services | 14.8 | 13.4 |
| Files for programs | 8.3 | 8.1 |
| Calls of a trap | 4.8 | 4.2 |
| Faster on phones | 1.0 | 0.2 |
| Unity components | 24.4 | 26.1 |
| Modules from a server | 5.7 | 5.5 |
| Kept modules | 5.9 | 4.7 |
| Translated modules | 5.9 | 4.1 |
| Programs for threads | 2.7 | 2.7 |
| The browser's engine | 0.4 | 0.2 |
| Signed modules | 6.1 | 9.3 |
| One class for all guests | 51.2 | 47.5 |
| Plugins for them | 18.6 | 16.6 |
| Scripts for them | 28.0 | 27.2 |
| Component Model | 102.1 | 94.2 |
| Async in components | 24.1 | 19.1 |
| `UnityWebRequest`, for a game that does not use it yet | 135.2 | 231.2 |

Full and Tiny are what the package adds, the component included. A line of a part is what a game saves without it, and for the parts that are not in Full what it pays for them.
The game uses each part that it has. With High a game that does not use a class of the package has nothing of it, so there the lines are the most that a part can weigh. It uses `UnityWebRequest` by itself, as most games do. One that does not also pays the last line for modules from a server, and Unity's C++ behind it: in an APK 550 to 620 KB together.

Read a line as good to about 3 KB: zip packs the whole program again each time.
