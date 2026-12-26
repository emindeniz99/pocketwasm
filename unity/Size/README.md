# What the package adds to a Unity game

`tools/sizes.py` of the repository builds [the game of this folder](Program.cs) with and without each part and writes the difference into this table, into [`WasmSizes.cs`](../Editor/WasmSizes.cs), which the page *Project Settings > WebAssembly* shows, and into the [documents](../../docs/sizes.md). KB of 1,000 bytes: machine
code and metadata of a game for ARM64 with Android's `-Os`, each zipped, by the il2cpp of Unity 6000.0. Unity's own C++ is not in the numbers.

| Part | Minimal | High |
|---|---:|---:|
| **Full**, which a new project has | 192.7 | 187.7 |
| **Tiny**, for modules from a server | 125.7 | 116.2 |
| Validator | 11.6 | 12.8 |
| SIMD | 12.5 | 11.9 |
| Relaxed SIMD | 0.5 | 1.4 |
| Exceptions | 3.5 | 6.9 |
| Tail calls | 0.5 | 1.0 |
| Typed references | 22.7 | 24.4 |
| Objects | 17.7 | 18.2 |
| Other memories | 1.3 | 3.4 |
| Memory in pieces | 1.3 | 3.4 |
| WASI | 3.4 | 7.1 |
| Saved states | 7.3 | 9.3 |
| Saved starts | 1.1 | 4.2 |
| Pausing | 11.7 | 11.5 |
| Stacks | 3.1 | 4.9 |
| Joining | 3.9 | 8.2 |
| Services | 24.1 | 24.8 |
| Calls of a trap | 4.7 | 5.8 |
| Modules from a server | 2.8 | 4.6 |
| Kept modules | 3.3 | 4.2 |
| Programs for threads | 4.1 | 3.7 |
| Signed modules | 7.9 | 9.0 |
| Component Model | 97.3 | 91.9 |
| Async in components | 23.0 | 22.0 |
| `UnityWebRequest`, for a game that does not use it yet | 135.2 | 231.2 |

Full and Tiny are what the package adds, the component included. A line of a part is what a game saves without it, and for the parts that are not in Full what it pays for them.
The game uses each part that it has. With High a game that does not use a class of the package has nothing of it, so there the lines are the most that a part can weigh. It uses `UnityWebRequest` by itself, as most games do. One that does not also pays the last line for modules from a server, and Unity's C++ behind it: on a phone 620 KB together.

Read a line as good to about 3 KB: zip packs the whole program again each time.
