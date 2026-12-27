# What the package adds to a Unity game

`tools/sizes.py` of the repository builds [the game of this folder](Program.cs) with and without each part and writes the difference into this table, into [`WasmSizes.cs`](../Editor/WasmSizes.cs), which the page *Project Settings > WebAssembly* shows, and into the [documents](../../docs/sizes.md). KB of 1,000 bytes: machine
code and metadata of a game for ARM64 with Android's `-Os`, each zipped, by the il2cpp of Unity 6000.0. Unity's own C++ is not in the numbers.

| Part | Minimal | High |
|---|---:|---:|
| **Full**, which a new project has | 197.7 | 193.5 |
| **Tiny**, for modules from a server | 118.2 | 111.5 |
| Validator | 11.9 | 12.4 |
| SIMD | 11.8 | 11.7 |
| Relaxed SIMD | 1.0 | 1.2 |
| Exceptions | 3.5 | 5.3 |
| Tail calls | 0.2 | 0.4 |
| Typed references | 24.4 | 22.8 |
| Objects | 19.1 | 17.7 |
| Other memories | 2.2 | 2.3 |
| Memory in pieces | 1.1 | 1.1 |
| WASI | 4.3 | 5.5 |
| Saved states | 7.3 | 9.1 |
| Saved starts | 2.3 | 2.4 |
| Pausing | 9.8 | 10.2 |
| Stacks | 7.0 | 8.1 |
| Joining | 5.0 | 6.9 |
| Services | 16.3 | 15.4 |
| Files for programs | 9.3 | 11.3 |
| Calls of a trap | 3.7 | 4.2 |
| Faster on phones | 1.1 | 0.5 |
| Unity components | 20.5 | 25.1 |
| Modules from a server | 5.4 | 7.1 |
| Kept modules | 5.3 | 5.7 |
| Translated modules | 7.1 | 5.9 |
| Programs for threads | 3.4 | 2.5 |
| The browser's engine | 0.6 | 0.6 |
| Signed modules | 6.5 | 9.1 |
| One class for all guests | 51.0 | 45.2 |
| Plugins for them | 19.3 | 16.9 |
| Scripts for them | 26.3 | 25.4 |
| Component Model | 100.2 | 92.9 |
| Async in components | 21.5 | 20.2 |
| `UnityWebRequest`, for a game that does not use it yet | 135.2 | 231.2 |

Full and Tiny are what the package adds, the component included. A line of a part is what a game saves without it, and for the parts that are not in Full what it pays for them.
The game uses each part that it has. With High a game that does not use a class of the package has nothing of it, so there the lines are the most that a part can weigh. It uses `UnityWebRequest` by itself, as most games do. One that does not also pays the last line for modules from a server, and Unity's C++ behind it: in an APK 550 to 620 KB together.

Read a line as good to about 3 KB: zip packs the whole program again each time.
