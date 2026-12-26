# What the package adds to a Unity game

`tools/sizes.py` of the repository builds [the game of this folder](Program.cs) with and without each part and writes the difference into this table, into [`WasmSizes.cs`](../Editor/WasmSizes.cs), which the page *Project Settings > WebAssembly* shows, and into the [documents](../../docs/sizes.md). KB of 1,000 bytes: machine
code and metadata of a game for ARM64 with Android's `-Os`, each zipped, by the il2cpp of Unity 6000.0. Unity's own C++ is not in the numbers.

| Part | Minimal | High |
|---|---:|---:|
| **Full**, which a new project has | 195.6 | 189.2 |
| **Tiny**, for modules from a server | 126.5 | 117.7 |
| Validator | 13.8 | 13.9 |
| SIMD | 13.0 | 13.1 |
| Relaxed SIMD | 1.5 | 0.7 |
| Exceptions | 5.1 | 6.5 |
| Tail calls | 1.0 | 0.3 |
| Typed references | 24.6 | 24.0 |
| Objects | 19.2 | 18.1 |
| Other memories | 2.7 | 2.9 |
| Memory in pieces | 2.5 | 2.4 |
| WASI | 7.0 | 5.6 |
| Saved states | 9.0 | 9.6 |
| Saved starts | 3.5 | 3.3 |
| Pausing | 12.0 | 10.9 |
| Stacks | 4.1 | 5.7 |
| Joining | 5.3 | 8.2 |
| Services | 26.4 | 25.3 |
| Calls of a trap | 6.6 | 6.5 |
| Modules from a server | 4.2 | 5.1 |
| Kept modules | 5.2 | 4.9 |
| Programs for threads | 2.9 | 3.3 |
| The browser's engine | 0.5 | 0.9 |
| Signed modules | 5.9 | 8.6 |
| Component Model | 94.6 | 91.9 |
| Async in components | 22.3 | 22.5 |
| `UnityWebRequest`, for a game that does not use it yet | 135.2 | 231.2 |

Full and Tiny are what the package adds, the component included. A line of a part is what a game saves without it, and for the parts that are not in Full what it pays for them.
The game uses each part that it has. With High a game that does not use a class of the package has nothing of it, so there the lines are the most that a part can weigh. It uses `UnityWebRequest` by itself, as most games do. One that does not also pays the last line for modules from a server, and Unity's C++ behind it: on a phone 620 KB together.

Read a line as good to about 3 KB: zip packs the whole program again each time.
