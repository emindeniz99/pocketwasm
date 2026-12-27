# What the package adds to a Unity game

`tools/sizes.py` of the repository builds [the game of this folder](Program.cs) with and without each part and writes the difference into this table, into [`WasmSizes.cs`](../Editor/WasmSizes.cs), which the page *Project Settings > WebAssembly* shows, and into the [documents](../../docs/sizes.md). KB of 1,000 bytes: machine
code and metadata of a game for ARM64 with Android's `-Os`, each zipped, by the il2cpp of Unity 6000.0. Unity's own C++ is not in the numbers.

| Part | Minimal | High |
|---|---:|---:|
| **Full**, which a new project has | 197.5 | 192.9 |
| **Tiny**, for modules from a server | 117.8 | 110.6 |
| Validator | 11.5 | 12.1 |
| SIMD | 11.8 | 11.8 |
| Relaxed SIMD | 0.8 | 0.7 |
| Exceptions | 3.7 | 4.3 |
| Tail calls | 1.0 | 0.4 |
| Typed references | 23.9 | 22.4 |
| Objects | 19.6 | 17.7 |
| Other memories | 2.2 | 2.5 |
| Memory in pieces | 1.1 | 0.7 |
| WASI | 3.8 | 6.0 |
| Saved states | 6.7 | 9.2 |
| Saved starts | 2.3 | 2.4 |
| Pausing | 9.7 | 9.6 |
| Stacks | 7.1 | 7.4 |
| Joining | 6.0 | 7.2 |
| Services | 16.0 | 14.8 |
| Files for programs | 9.2 | 10.7 |
| Calls of a trap | 4.3 | 4.8 |
| Faster on phones | 1.4 | 0.4 |
| Unity components | 21.2 | 25.2 |
| Modules from a server | 5.9 | 6.5 |
| Kept modules | 5.8 | 6.1 |
| Translated modules | 5.1 | 5.1 |
| Programs for threads | 3.3 | 2.3 |
| The browser's engine | 0.5 | 0.9 |
| Signed modules | 6.7 | 9.1 |
| One class for all guests | 52.7 | 45.6 |
| Plugins for them | 19.2 | 14.9 |
| Scripts for them | 29.7 | 27.5 |
| Component Model | 98.8 | 93.2 |
| Async in components | 20.8 | 20.3 |
| `UnityWebRequest`, for a game that does not use it yet | 135.2 | 231.2 |

Full and Tiny are what the package adds, the component included. A line of a part is what a game saves without it, and for the parts that are not in Full what it pays for them.
The game uses each part that it has. With High a game that does not use a class of the package has nothing of it, so there the lines are the most that a part can weigh. It uses `UnityWebRequest` by itself, as most games do. One that does not also pays the last line for modules from a server, and Unity's C++ behind it: in an APK 550 to 620 KB together.

Read a line as good to about 3 KB: zip packs the whole program again each time.
