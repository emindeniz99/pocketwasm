# What the package adds to a Unity game

`tools/sizes.py` of the repository builds [the game of this folder](Program.cs) with and without each part and writes the difference into this table, into [`WasmSizes.cs`](../Editor/WasmSizes.cs), which the page *Project Settings > WebAssembly* shows, and into the [documents](../../docs/sizes.md). KB of 1,000 bytes: machine
code and metadata of a game for ARM64 with Android's `-Os`, each zipped, by the il2cpp of Unity 6000.0. Unity's own C++ is not in the numbers.

| Part | Minimal | High |
|---|---:|---:|
| **Full**, which a new project has | 197.6 | 192.9 |
| **Tiny**, for modules from a server | 126.3 | 118.0 |
| Validator | 10.6 | 13.3 |
| SIMD | 11.3 | 12.9 |
| Relaxed SIMD | 0.5 | 0.9 |
| Exceptions | 2.7 | 7.2 |
| Tail calls | 0.3 | 0.5 |
| Typed references | 23.6 | 23.5 |
| Objects | 18.1 | 18.1 |
| Other memories | 1.1 | 2.8 |
| Memory in pieces | 0.2 | 1.9 |
| WASI | 4.6 | 6.4 |
| Saved states | 6.4 | 8.6 |
| Saved starts | 1.7 | 3.7 |
| Pausing | 8.9 | 11.4 |
| Stacks | 6.4 | 9.3 |
| Joining | 4.5 | 7.6 |
| Services | 13.6 | 13.2 |
| Calls of a trap | 3.4 | 4.9 |
| Unity components | 23.1 | 26.8 |
| Modules from a server | 5.7 | 8.1 |
| Kept modules | 4.8 | 5.9 |
| Translated modules | 4.0 | 4.4 |
| Programs for threads | 4.0 | 3.2 |
| The browser's engine | 0.7 | 0.4 |
| Signed modules | 7.0 | 8.3 |
| One class for all guests | 49.9 | 39.5 |
| Plugins for them | 15.0 | 9.9 |
| Scripts for them | 29.3 | 26.6 |
| Component Model | 99.1 | 92.8 |
| Async in components | 21.6 | 20.8 |
| `UnityWebRequest`, for a game that does not use it yet | 135.2 | 231.2 |

Full and Tiny are what the package adds, the component included. A line of a part is what a game saves without it, and for the parts that are not in Full what it pays for them.
The game uses each part that it has. With High a game that does not use a class of the package has nothing of it, so there the lines are the most that a part can weigh. It uses `UnityWebRequest` by itself, as most games do. One that does not also pays the last line for modules from a server, and Unity's C++ behind it: in an APK 550 to 620 KB together.

Read a line as good to about 3 KB: zip packs the whole program again each time.
