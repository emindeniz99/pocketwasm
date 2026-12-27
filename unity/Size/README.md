# What the package adds to a Unity game

`tools/sizes.py` of the repository builds [the game of this folder](Program.cs) with and without each part and writes the difference into this table, into [`WasmSizes.cs`](../Editor/WasmSizes.cs), which the page *Project Settings > WebAssembly* shows, and into the [documents](../../docs/sizes.md). KB of 1,000 bytes: machine
code and metadata of a game for ARM64 with Android's `-Os`, each zipped, by the il2cpp of Unity 6000.0. Unity's own C++ is not in the numbers.

| Part | Minimal | High |
|---|---:|---:|
| **Full**, which a new project has | 203.3 | 196.5 |
| **Tiny**, for modules from a server | 131.2 | 122.8 |
| Validator | 9.2 | 11.2 |
| SIMD | 9.6 | 10.6 |
| Relaxed SIMD | 1.0 | 0.2 |
| Exceptions | 3.7 | 4.6 |
| Tail calls | 0.2 | 0.4 |
| Typed references | 24.8 | 23.6 |
| Objects | 18.8 | 17.9 |
| Other memories | 2.1 | 2.0 |
| Memory in pieces | 1.4 | 0.5 |
| WASI | 5.2 | 4.6 |
| Saved states | 6.3 | 7.0 |
| Saved starts | 2.7 | 2.1 |
| Pausing | 8.2 | 9.1 |
| Stacks | 6.9 | 7.0 |
| Joining | 5.5 | 5.9 |
| Services | 15.3 | 14.2 |
| Files for programs | 8.2 | 8.8 |
| Calls of a trap | 4.9 | 4.8 |
| Faster on phones | 0.8 | 0.3 |
| Unity components | 24.7 | 26.8 |
| Modules from a server | 6.3 | 6.0 |
| Kept modules | 5.7 | 5.4 |
| Translated modules | 5.9 | 4.1 |
| Programs for threads | 2.6 | 2.6 |
| The browser's engine | 0.2 | 0.3 |
| Signed modules | 6.9 | 8.6 |
| One class for all guests | 50.0 | 42.3 |
| Plugins for them | 15.0 | 11.5 |
| Scripts for them | 29.6 | 28.1 |
| Component Model | 101.7 | 94.3 |
| Async in components | 23.3 | 19.4 |
| `UnityWebRequest`, for a game that does not use it yet | 135.2 | 231.2 |

Full and Tiny are what the package adds, the component included. A line of a part is what a game saves without it, and for the parts that are not in Full what it pays for them.
The game uses each part that it has. With High a game that does not use a class of the package has nothing of it, so there the lines are the most that a part can weigh. It uses `UnityWebRequest` by itself, as most games do. One that does not also pays the last line for modules from a server, and Unity's C++ behind it: in an APK 550 to 620 KB together.

Read a line as good to about 3 KB: zip packs the whole program again each time.
