# What the package adds to a Unity game

`tools/sizes.py` of the repository builds [the game of this folder](Program.cs) with and without each part and writes the difference into this table, into [`WasmSizes.cs`](../Editor/WasmSizes.cs), which the page *Project Settings > WebAssembly* shows, and into the [documents](../../docs/sizes.md). KB of 1,000 bytes: machine
code and metadata of a game for ARM64 with Android's `-Os`, each zipped, by the il2cpp of Unity 6000.0. Unity's own C++ is not in the numbers.

| Part | Minimal | High |
|---|---:|---:|
| **Full**, which a new project has | 189.4 | 181.4 |
| **Tiny**, for modules from a server | 118.9 | 110.1 |
| Validator | 12.3 | 11.0 |
| SIMD | 12.6 | 10.0 |
| Relaxed SIMD | 0.7 | 1.1 |
| Exceptions | 6.4 | 6.0 |
| Tail calls | 0.8 | 0.4 |
| Typed references | 25.6 | 24.4 |
| Objects | 19.2 | 17.8 |
| Other memories | 3.5 | 2.5 |
| Memory in pieces | 3.1 | 1.6 |
| WASI | 7.6 | 7.1 |
| Saved states | 10.1 | 7.7 |
| Saved starts | 4.3 | 3.2 |
| Pausing | 9.8 | 7.3 |
| Stacks | 9.6 | 7.3 |
| Joining | 8.2 | 7.1 |
| Services | 12.3 | 10.9 |
| Calls of a trap | 6.8 | 4.7 |
| Unity components | 18.0 | 20.6 |
| Modules from a server | 6.4 | 4.9 |
| Kept modules | 5.9 | 4.5 |
| Translated modules | 5.8 | 5.4 |
| Programs for threads | 4.3 | 4.5 |
| The browser's engine | 0.1 | 0.6 |
| Signed modules | 6.7 | 11.9 |
| One class for all guests | 44.2 | 40.1 |
| Plugins for them | 10.4 | 9.6 |
| Scripts for them | 27.2 | 24.9 |
| Component Model | 97.9 | 94.7 |
| Async in components | 23.8 | 20.5 |
| `UnityWebRequest`, for a game that does not use it yet | 135.2 | 231.2 |

Full and Tiny are what the package adds, the component included. A line of a part is what a game saves without it, and for the parts that are not in Full what it pays for them.
The game uses each part that it has. With High a game that does not use a class of the package has nothing of it, so there the lines are the most that a part can weigh. It uses `UnityWebRequest` by itself, as most games do. One that does not also pays the last line for modules from a server, and Unity's C++ behind it: on a phone 620 KB together.

Read a line as good to about 3 KB: zip packs the whole program again each time.
