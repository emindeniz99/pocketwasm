# What the package adds to a Unity game

`tools/sizes.py` of the repository builds [the game of this folder](Program.cs) with and without each part and writes the difference into this table, into [`WasmSizes.cs`](../Editor/WasmSizes.cs), which the page *Project Settings > WebAssembly* shows, and into the [documents](../../docs/sizes.md). KB of 1,000 bytes: machine
code and metadata of a game for ARM64 with Android's `-Os`, each zipped, by the il2cpp of Unity 6000.0. Unity's own C++ is not in the numbers.

| Part | Minimal | High |
|---|---:|---:|
| **Full**, which a new project has | 200.4 | 194.7 |
| **Tiny**, for modules from a server | 130.2 | 122.7 |
| Validator | 9.3 | 12.2 |
| SIMD | 9.7 | 11.9 |
| Relaxed SIMD | 0.3 | 0.2 |
| Exceptions | 3.9 | 5.2 |
| Tail calls | 0.7 | 0.4 |
| Typed references | 23.8 | 24.3 |
| Objects | 19.0 | 19.5 |
| Other memories | 1.9 | 2.0 |
| Memory in pieces | 1.7 | 1.8 |
| WASI | 3.7 | 4.8 |
| Saved states | 5.1 | 7.5 |
| Saved starts | 2.2 | 2.9 |
| Pausing | 6.3 | 5.9 |
| Stacks | 6.6 | 8.4 |
| Joining | 4.8 | 5.6 |
| Services | 23.7 | 24.6 |
| Calls of a trap | 4.0 | 4.0 |
| Unity components | 17.3 | 21.4 |
| Modules from a server | 3.4 | 3.5 |
| Kept modules | 3.6 | 3.3 |
| Programs for threads | 3.5 | 2.5 |
| The browser's engine | 0.6 | 0.2 |
| Signed modules | 6.3 | 8.4 |
| Component Model | 99.3 | 92.5 |
| Async in components | 21.4 | 19.7 |
| `UnityWebRequest`, for a game that does not use it yet | 135.2 | 231.2 |

Full and Tiny are what the package adds, the component included. A line of a part is what a game saves without it, and for the parts that are not in Full what it pays for them.
The game uses each part that it has. With High a game that does not use a class of the package has nothing of it, so there the lines are the most that a part can weigh. It uses `UnityWebRequest` by itself, as most games do. One that does not also pays the last line for modules from a server, and Unity's C++ behind it: on a phone 620 KB together.

Read a line as good to about 3 KB: zip packs the whole program again each time.
