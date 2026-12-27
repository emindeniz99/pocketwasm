# What the package adds to a Unity game

`tools/sizes.py` of the repository builds [the game of this folder](Program.cs) with and without each part and writes the difference into this table, into [`WasmSizes.cs`](../Editor/WasmSizes.cs), which the page *Project Settings > WebAssembly* shows, and into the [documents](../../docs/sizes.md). KB of 1,000 bytes: machine
code and metadata of a game for ARM64 with Android's `-Os`, each zipped, by the il2cpp of Unity 6000.0. Unity's own C++ is not in the numbers.

| Part | Minimal | High |
|---|---:|---:|
| **Full**, which a new project has | 197.3 | 193.6 |
| **Tiny**, for modules from a server | 117.9 | 110.6 |
| Validator | 11.3 | 12.6 |
| SIMD | 11.4 | 11.9 |
| Relaxed SIMD | 0.8 | 1.3 |
| Exceptions | 3.8 | 5.5 |
| Tail calls | 0.0 | 0.5 |
| Typed references | 24.0 | 22.9 |
| Objects | 18.7 | 18.0 |
| Other memories | 1.6 | 2.2 |
| Memory in pieces | 1.0 | 1.1 |
| WASI | 3.5 | 6.0 |
| Saved states | 6.9 | 9.2 |
| Saved starts | 1.9 | 2.2 |
| Pausing | 9.4 | 10.6 |
| Stacks | 6.6 | 8.2 |
| Joining | 5.1 | 7.1 |
| Services | 15.8 | 15.6 |
| Files for programs | 9.1 | 11.3 |
| Calls of a trap | 3.6 | 4.7 |
| Faster on phones | 0.9 | 0.8 |
| Unity components | 20.1 | 25.2 |
| Modules from a server | 5.0 | 7.5 |
| Kept modules | 4.7 | 5.6 |
| Translated modules | 7.1 | 6.6 |
| Programs for threads | 3.6 | 2.3 |
| The browser's engine | 0.8 | 0.7 |
| Signed modules | 6.9 | 8.6 |
| One class for all guests | 51.7 | 44.7 |
| Plugins for them | 19.7 | 16.7 |
| Scripts for them | 26.5 | 24.7 |
| Component Model | 100.2 | 92.8 |
| Async in components | 21.2 | 20.4 |
| `UnityWebRequest`, for a game that does not use it yet | 135.2 | 231.2 |

Full and Tiny are what the package adds, the component included. A line of a part is what a game saves without it, and for the parts that are not in Full what it pays for them.
The game uses each part that it has. With High a game that does not use a class of the package has nothing of it, so there the lines are the most that a part can weigh. It uses `UnityWebRequest` by itself, as most games do. One that does not also pays the last line for modules from a server, and Unity's C++ behind it: in an APK 550 to 620 KB together.

Read a line as good to about 3 KB: zip packs the whole program again each time.
