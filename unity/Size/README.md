# What the package adds to a Unity game

`tools/sizes.py` of the repository builds [the game of this folder](Program.cs) with and without each part and writes the difference into this table, into [`WasmSizes.cs`](../Editor/WasmSizes.cs), which the page *Project Settings > WebAssembly* shows, and into the [documents](../../docs/sizes.md). KB of 1,000 bytes: machine
code and metadata of a game for ARM64 with Android's `-Os`, each zipped, by the il2cpp of Unity 6000.0. Unity's own C++ is not in the numbers.

| Part | Minimal | High |
|---|---:|---:|
| **Full**, which a new project has | 203.5 | 196.4 |
| **Tiny**, for modules from a server | 134.9 | 124.0 |
| Validator | 9.3 | 11.8 |
| SIMD | 9.8 | 10.9 |
| Relaxed SIMD | 1.3 | 0.6 |
| Exceptions | 4.5 | 4.7 |
| Tail calls | 1.1 | 0.2 |
| Typed references | 25.3 | 24.2 |
| Objects | 19.3 | 18.3 |
| Other memories | 2.3 | 1.8 |
| Memory in pieces | 2.2 | 1.3 |
| WASI | 5.2 | 4.4 |
| Saved states | 6.1 | 7.2 |
| Saved starts | 2.7 | 2.4 |
| Pausing | 7.0 | 6.2 |
| Stacks | 6.9 | 7.9 |
| Joining | 5.5 | 6.1 |
| Services | 25.6 | 24.1 |
| Calls of a trap | 4.8 | 3.3 |
| Unity components | 17.0 | 22.0 |
| Modules from a server | 3.9 | 3.8 |
| Kept modules | 4.5 | 3.7 |
| Translated modules | 6.5 | 5.6 |
| Programs for threads | 2.4 | 2.9 |
| The browser's engine | 0.1 | 0.2 |
| Signed modules | 6.4 | 8.9 |
| One class for all guests | 45.4 | 36.2 |
| Plugins for them | 14.2 | 8.0 |
| Scripts for them | 27.4 | 23.6 |
| Component Model | 100.1 | 93.2 |
| Async in components | 22.6 | 18.8 |
| `UnityWebRequest`, for a game that does not use it yet | 135.2 | 231.2 |

Full and Tiny are what the package adds, the component included. A line of a part is what a game saves without it, and for the parts that are not in Full what it pays for them.
The game uses each part that it has. With High a game that does not use a class of the package has nothing of it, so there the lines are the most that a part can weigh. It uses `UnityWebRequest` by itself, as most games do. One that does not also pays the last line for modules from a server, and Unity's C++ behind it: in an APK 550 to 620 KB together.

Read a line as good to about 3 KB: zip packs the whole program again each time.
