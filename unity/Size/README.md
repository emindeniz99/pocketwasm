# What the package adds to a Unity game

`tools/sizes.py` of the repository builds [the game of this folder](Program.cs) with and without each part and writes the difference into this table, into [`WasmSizes.cs`](../Editor/WasmSizes.cs), which the page *Project Settings > WebAssembly* shows, and into the [documents](../../docs/sizes.md). KB of 1,000 bytes: machine
code and metadata of a game for ARM64 with Android's `-Os`, each zipped, by the il2cpp of Unity 6000.0. Unity's own C++ is not in the numbers.

| Part | Minimal | High |
|---|---:|---:|
| **Full**, which a new project has | 200.2 | 194.6 |
| **Tiny**, for modules from a server | 130.5 | 122.7 |
| Validator | 8.5 | 12.8 |
| SIMD | 9.7 | 11.6 |
| Relaxed SIMD | 0.6 | 0.5 |
| Exceptions | 3.8 | 4.9 |
| Tail calls | 0.2 | 0.6 |
| Typed references | 23.8 | 24.3 |
| Objects | 18.8 | 19.4 |
| Other memories | 1.4 | 1.8 |
| Memory in pieces | 1.4 | 2.1 |
| WASI | 3.8 | 5.3 |
| Saved states | 5.1 | 7.3 |
| Saved starts | 1.8 | 3.0 |
| Pausing | 6.0 | 6.4 |
| Stacks | 6.0 | 8.3 |
| Joining | 4.9 | 5.8 |
| Services | 23.8 | 24.7 |
| Calls of a trap | 3.6 | 3.7 |
| Unity components | 17.7 | 21.4 |
| Modules from a server | 3.5 | 3.5 |
| Kept modules | 3.5 | 3.6 |
| Programs for threads | 3.4 | 2.3 |
| Signed modules | 6.0 | 8.9 |
| One class for all guests | 43.2 | 35.3 |
| Plugins for them | 11.7 | 8.0 |
| Scripts for them | 26.1 | 23.5 |
| Component Model | 96.9 | 91.5 |
| Async in components | 18.9 | 20.1 |
| `UnityWebRequest`, for a game that does not use it yet | 135.2 | 231.2 |

Full and Tiny are what the package adds, the component included. A line of a part is what a game saves without it, and for the parts that are not in Full what it pays for them.
The game uses each part that it has. With High a game that does not use a class of the package has nothing of it, so there the lines are the most that a part can weigh. It uses `UnityWebRequest` by itself, as most games do. One that does not also pays the last line for modules from a server, and Unity's C++ behind it: on a phone 620 KB together.

Read a line as good to about 3 KB: zip packs the whole program again each time.
