# What the package adds to a Unity game

`tools/sizes.py` of the repository builds [the game of this folder](Program.cs) with and without each part and writes the difference into this table, into [`WasmSizes.cs`](../Editor/WasmSizes.cs), which the page *Project Settings > WebAssembly* shows, and into the [documents](../../docs/sizes.md). KB of 1,000 bytes: machine
code and metadata of a game for ARM64 with Android's `-Os`, each zipped, by the il2cpp of Unity 6000.0. Unity's own C++ is not in the numbers.

| Part | Minimal | High |
|---|---:|---:|
| **Full**, which a new project has | 197.9 | 193.6 |
| **Tiny**, for modules from a server | 117.7 | 111.1 |
| Validator | 12.0 | 12.3 |
| SIMD | 11.6 | 11.6 |
| Relaxed SIMD | 1.3 | 1.0 |
| Exceptions | 3.9 | 4.5 |
| Tail calls | 0.7 | 0.1 |
| Typed references | 23.9 | 22.3 |
| Objects | 19.8 | 17.5 |
| Other memories | 2.5 | 1.9 |
| Memory in pieces | 1.6 | 1.0 |
| WASI | 4.3 | 5.8 |
| Saved states | 7.5 | 8.9 |
| Saved starts | 2.6 | 1.8 |
| Pausing | 10.2 | 10.2 |
| Stacks | 7.5 | 8.2 |
| Joining | 5.3 | 6.7 |
| Services | 16.5 | 15.1 |
| Files for programs | 10.0 | 11.0 |
| Calls of a trap | 4.6 | 4.1 |
| Faster on phones | 1.4 | 0.5 |
| Unity components | 21.3 | 24.9 |
| Modules from a server | 5.8 | 7.0 |
| Kept modules | 5.3 | 5.8 |
| Translated modules | 4.9 | 4.9 |
| Programs for threads | 3.1 | 2.6 |
| The browser's engine | 0.4 | 0.8 |
| Signed modules | 6.1 | 9.3 |
| One class for all guests | 54.0 | 47.5 |
| Plugins for them | 20.9 | 17.2 |
| Scripts for them | 28.9 | 27.3 |
| Component Model | 99.9 | 92.9 |
| Async in components | 21.8 | 20.6 |
| `UnityWebRequest`, for a game that does not use it yet | 135.2 | 231.2 |

Full and Tiny are what the package adds, the component included. A line of a part is what a game saves without it, and for the parts that are not in Full what it pays for them.
The game uses each part that it has. With High a game that does not use a class of the package has nothing of it, so there the lines are the most that a part can weigh. It uses `UnityWebRequest` by itself, as most games do. One that does not also pays the last line for modules from a server, and Unity's C++ behind it: in an APK 550 to 620 KB together.

Read a line as good to about 3 KB: zip packs the whole program again each time.
