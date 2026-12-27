# What the package adds to a Unity game

`tools/sizes.py` of the repository builds [the game of this folder](Program.cs) with and without each part and writes the difference into this table, into [`WasmSizes.cs`](../Editor/WasmSizes.cs), which the page *Project Settings > WebAssembly* shows, and into the [documents](../../docs/sizes.md). KB of 1,000 bytes: machine
code and metadata of a game for ARM64 with Android's `-Os`, each zipped, by the il2cpp of Unity 6000.0. Unity's own C++ is not in the numbers.

| Part | Minimal | High |
|---|---:|---:|
| **Full**, which a new project has | 196.2 | 189.3 |
| **Tiny**, for modules from a server | 124.3 | 114.9 |
| Validator | 13.2 | 12.2 |
| SIMD | 12.4 | 12.6 |
| Relaxed SIMD | 1.1 | 0.8 |
| Exceptions | 5.2 | 6.3 |
| Tail calls | 0.5 | 0.6 |
| Typed references | 25.3 | 24.1 |
| Objects | 19.3 | 18.3 |
| Other memories | 1.9 | 3.3 |
| Memory in pieces | 1.4 | 1.4 |
| WASI | 6.0 | 6.7 |
| Saved states | 8.2 | 9.7 |
| Saved starts | 3.1 | 3.1 |
| Pausing | 12.0 | 10.2 |
| Stacks | 8.7 | 9.7 |
| Joining | 7.5 | 9.1 |
| Services | 14.9 | 12.0 |
| Calls of a trap | 5.2 | 5.4 |
| Unity components | 23.5 | 26.6 |
| Modules from a server | 7.5 | 7.5 |
| Kept modules | 6.3 | 7.2 |
| Translated modules | 4.2 | 3.5 |
| Programs for threads | 3.6 | 3.4 |
| The browser's engine | 0.3 | 0.2 |
| Signed modules | 6.5 | 9.4 |
| One class for all guests | 47.0 | 38.8 |
| Plugins for them | 13.1 | 8.7 |
| Scripts for them | 28.5 | 26.1 |
| Component Model | 97.5 | 93.4 |
| Async in components | 22.8 | 21.6 |
| `UnityWebRequest`, for a game that does not use it yet | 135.2 | 231.2 |

Full and Tiny are what the package adds, the component included. A line of a part is what a game saves without it, and for the parts that are not in Full what it pays for them.
The game uses each part that it has. With High a game that does not use a class of the package has nothing of it, so there the lines are the most that a part can weigh. It uses `UnityWebRequest` by itself, as most games do. One that does not also pays the last line for modules from a server, and Unity's C++ behind it: on a phone 620 KB together.

Read a line as good to about 3 KB: zip packs the whole program again each time.
