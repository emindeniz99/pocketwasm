# What the package adds to a Unity game

`tools/sizes.py` of the repository builds [the game of this folder](Program.cs) with and without each part and writes the difference into this table, into [`WasmSizes.cs`](../Editor/WasmSizes.cs), which the page *Project Settings > WebAssembly* shows, and into the [documents](../../docs/sizes.md). KB of 1,000 bytes: machine
code and metadata of a game for ARM64 with Android's `-Os`, each zipped, by the il2cpp of Unity 6000.0. Unity's own C++ is not in the numbers.

| Part | Minimal | High |
|---|---:|---:|
| **Full**, which a new project has | 195.6 | 191.4 |
| **Tiny**, for modules from a server | 114.2 | 106.6 |
| Validator | 12.8 | 12.9 |
| SIMD | 12.9 | 12.8 |
| Relaxed SIMD | 1.3 | 0.8 |
| Exceptions | 5.1 | 6.3 |
| Tail calls | 0.3 | 0.9 |
| Typed references | 24.1 | 23.8 |
| Objects | 18.8 | 18.2 |
| Other memories | 2.6 | 3.1 |
| Memory in pieces | 0.9 | 1.8 |
| WASI | 4.8 | 7.4 |
| Saved states | 9.1 | 10.7 |
| Saved starts | 3.0 | 3.6 |
| Pausing | 11.9 | 11.2 |
| Stacks | 8.7 | 9.5 |
| Joining | 7.4 | 9.3 |
| Services | 16.3 | 15.9 |
| Files for programs | 11.5 | 11.7 |
| Calls of a trap | 6.0 | 6.3 |
| Unity components | 21.0 | 25.8 |
| Modules from a server | 7.4 | 8.1 |
| Kept modules | 6.4 | 7.6 |
| Translated modules | 6.3 | 5.7 |
| Programs for threads | 3.2 | 2.5 |
| The browser's engine | 0.1 | 0.5 |
| Signed modules | 6.2 | 8.4 |
| One class for all guests | 51.1 | 43.6 |
| Plugins for them | 18.4 | 13.6 |
| Scripts for them | 28.1 | 27.1 |
| Component Model | 97.0 | 92.9 |
| Async in components | 21.7 | 21.5 |
| `UnityWebRequest`, for a game that does not use it yet | 135.2 | 231.2 |

Full and Tiny are what the package adds, the component included. A line of a part is what a game saves without it, and for the parts that are not in Full what it pays for them.
The game uses each part that it has. With High a game that does not use a class of the package has nothing of it, so there the lines are the most that a part can weigh. It uses `UnityWebRequest` by itself, as most games do. One that does not also pays the last line for modules from a server, and Unity's C++ behind it: in an APK 550 to 620 KB together.

Read a line as good to about 3 KB: zip packs the whole program again each time.
