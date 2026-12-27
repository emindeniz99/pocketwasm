# What the package adds to a Unity game

`tools/sizes.py` of the repository builds [the game of this folder](Program.cs) with and without each part and writes the difference into this table, into [`WasmSizes.cs`](../Editor/WasmSizes.cs), which the page *Project Settings > WebAssembly* shows, and into the [documents](../../docs/sizes.md). KB of 1,000 bytes: machine
code and metadata of a game for ARM64 with Android's `-Os`, each zipped, by the il2cpp of Unity 6000.0. Unity's own C++ is not in the numbers.

| Part | Minimal | High |
|---|---:|---:|
| **Full**, which a new project has | 197.8 | 191.8 |
| **Tiny**, for modules from a server | 126.7 | 117.4 |
| Validator | 10.7 | 12.3 |
| SIMD | 11.5 | 11.9 |
| Relaxed SIMD | 0.5 | 1.2 |
| Exceptions | 3.4 | 5.8 |
| Tail calls | 0.1 | 0.4 |
| Typed references | 23.3 | 24.6 |
| Objects | 19.4 | 18.6 |
| Other memories | 1.3 | 2.5 |
| Memory in pieces | 1.1 | 1.0 |
| WASI | 4.9 | 6.8 |
| Saved states | 6.8 | 8.6 |
| Saved starts | 2.6 | 2.4 |
| Pausing | 10.4 | 11.2 |
| Stacks | 7.3 | 8.2 |
| Joining | 5.2 | 7.8 |
| Services | 13.4 | 12.3 |
| Calls of a trap | 3.7 | 4.9 |
| Unity components | 22.9 | 27.3 |
| Modules from a server | 5.7 | 7.0 |
| Kept modules | 5.2 | 6.2 |
| Translated modules | 2.8 | 3.4 |
| Programs for threads | 3.8 | 3.9 |
| The browser's engine | 0.8 | 0.8 |
| Signed modules | 6.8 | 9.1 |
| One class for all guests | 49.0 | 39.1 |
| Plugins for them | 14.1 | 8.7 |
| Scripts for them | 29.4 | 26.3 |
| Component Model | 99.9 | 93.3 |
| Async in components | 21.7 | 21.0 |
| `UnityWebRequest`, for a game that does not use it yet | 135.2 | 231.2 |

Full and Tiny are what the package adds, the component included. A line of a part is what a game saves without it, and for the parts that are not in Full what it pays for them.
The game uses each part that it has. With High a game that does not use a class of the package has nothing of it, so there the lines are the most that a part can weigh. It uses `UnityWebRequest` by itself, as most games do. One that does not also pays the last line for modules from a server, and Unity's C++ behind it: in an APK 550 to 620 KB together.

Read a line as good to about 3 KB: zip packs the whole program again each time.
