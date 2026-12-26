# What the package adds to a Unity game

`tools/sizes.py` of the repository builds [the game of this folder](Program.cs) with and without each part and writes the difference into this table, into [`WasmSizes.cs`](../Editor/WasmSizes.cs), which the page *Project Settings > WebAssembly* shows, and into the [documents](../../docs/sizes.md). KB of 1,000 bytes: machine
code and metadata of a game for ARM64 with Android's `-Os`, each zipped, by the il2cpp of Unity 6000.0. Unity's own C++ is not in the numbers.

| Part | Minimal | High |
|---|---:|---:|
| **Full**, which a new project has | 199.7 | 194.1 |
| **Tiny**, for modules from a server | 130.2 | 121.2 |
| Validator | 11.0 | 11.7 |
| SIMD | 10.3 | 12.5 |
| Relaxed SIMD | 0.3 | 1.3 |
| Exceptions | 3.5 | 5.3 |
| Tail calls | 0.5 | 0.9 |
| Typed references | 25.0 | 24.3 |
| Objects | 20.1 | 19.4 |
| Other memories | 1.6 | 2.1 |
| Memory in pieces | 2.2 | 1.9 |
| WASI | 4.4 | 5.3 |
| Saved states | 6.3 | 8.1 |
| Saved starts | 3.8 | 2.6 |
| Pausing | 6.7 | 6.4 |
| Stacks | 7.1 | 7.9 |
| Joining | 4.1 | 7.1 |
| Services | 25.0 | 25.0 |
| Calls of a trap | 4.8 | 4.3 |
| Modules from a server | 3.5 | 4.5 |
| Kept modules | 3.7 | 4.1 |
| Translated modules | 1.7 | 1.2 |
| Objects of C# for them | 3.2 | 2.0 |
| Programs for threads | 3.5 | 2.4 |
| Signed modules | 6.1 | 8.8 |
| Component Model | 96.9 | 91.4 |
| Async in components | 20.5 | 20.9 |
| `UnityWebRequest`, for a game that does not use it yet | 135.2 | 231.2 |

Full and Tiny are what the package adds, the component included. A line of a part is what a game saves without it, and for the parts that are not in Full what it pays for them.
The game uses each part that it has. With High a game that does not use a class of the package has nothing of it, so there the lines are the most that a part can weigh. It uses `UnityWebRequest` by itself, as most games do. One that does not also pays the last line for modules from a server, and Unity's C++ behind it: on a phone 620 KB together.

Read a line as good to about 3 KB: zip packs the whole program again each time.
