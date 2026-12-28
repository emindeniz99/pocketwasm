# What the package adds to a Unity game

`tools/sizes.py` of the repository builds [the game of this folder](Program.cs) with and without each part and writes the difference into this table, into [`WasmSizes.cs`](../Editor/WasmSizes.cs), which the page *Project Settings > WebAssembly* shows, and into the [documents](../../docs/sizes.md). KB of 1,000 bytes: machine
code and metadata of a game for ARM64 with Android's `-Os`, each zipped, by the il2cpp of Unity 6000.0. Unity's own C++ is not in the numbers.

| Part | Minimal | High |
|---|---:|---:|
| **Full**, which a new project has | 198.0 | 193.5 |
| **Tiny**, for modules from a server | 118.0 | 110.7 |
| Validator | 11.8 | 12.3 |
| SIMD | 11.1 | 11.8 |
| Relaxed SIMD | 0.5 | 0.7 |
| Exceptions | 3.6 | 5.4 |
| Tail calls | 0.0 | 0.1 |
| Typed references | 23.8 | 22.4 |
| Objects | 19.2 | 17.5 |
| Other memories | 2.5 | 1.8 |
| Memory in pieces | 1.1 | 0.6 |
| WASI | 3.6 | 5.9 |
| Saved states | 7.0 | 8.9 |
| Saved starts | 2.3 | 2.2 |
| Pausing | 10.7 | 9.8 |
| Stacks | 7.0 | 7.8 |
| Joining | 4.7 | 6.7 |
| Services | 16.0 | 15.1 |
| Files for programs | 9.5 | 10.9 |
| Calls of a trap | 4.1 | 4.0 |
| Faster on phones | 0.8 | 0.5 |
| Unity components | 20.7 | 25.0 |
| Modules from a server | 5.6 | 7.1 |
| Kept modules | 5.3 | 5.5 |
| Translated modules | 4.9 | 5.1 |
| Programs for threads | 3.7 | 2.5 |
| The browser's engine | 0.5 | 1.0 |
| Signed modules | 6.4 | 9.0 |
| One class for all guests | 54.2 | 47.6 |
| Plugins for them | 21.2 | 17.5 |
| Scripts for them | 28.6 | 27.2 |
| Component Model | 100.3 | 93.1 |
| Async in components | 21.7 | 20.1 |
| `UnityWebRequest`, for a game that does not use it yet | 135.2 | 231.2 |

Full and Tiny are what the package adds, the component included. A line of a part is what a game saves without it, and for the parts that are not in Full what it pays for them.
The game uses each part that it has. With High a game that does not use a class of the package has nothing of it, so there the lines are the most that a part can weigh. It uses `UnityWebRequest` by itself, as most games do. One that does not also pays the last line for modules from a server, and Unity's C++ behind it: in an APK 550 to 620 KB together.

Read a line as good to about 3 KB: zip packs the whole program again each time.
