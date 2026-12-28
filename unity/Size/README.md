# What the package adds to a Unity game

`tools/sizes.py` of the repository builds [the game of this folder](Program.cs) with and without each part and writes the difference into this table, into [`WasmSizes.cs`](../Editor/WasmSizes.cs), which the page *Project Settings > WebAssembly* shows, and into the [documents](../../docs/sizes.md). KB of 1,000 bytes: machine
code and metadata of a game for ARM64 with Android's `-Os`, each zipped, by the il2cpp of Unity 6000.0. Unity's own C++ is not in the numbers.

| Part | Minimal | High |
|---|---:|---:|
| **Full**, which a new project has | 205.0 | 200.7 |
| **Tiny**, for modules from a server | 143.4 | 132.2 |
| Validator | 8.1 | 9.4 |
| SIMD | 8.5 | 9.2 |
| Relaxed SIMD | 0.4 | 0.0 |
| Exceptions | 3.5 | 3.9 |
| Tail calls | 0.1 | 0.0 |
| Typed references | 22.1 | 22.3 |
| Objects | 13.9 | 15.1 |
| Other memories | 1.3 | 2.0 |
| Memory in pieces | 6.3 | 6.9 |
| Translated modules | 4.6 | 4.6 |
| WASI | 1.8 | 3.5 |
| Saved states | 5.7 | 6.4 |
| Saved starts | 1.4 | 2.8 |
| Pausing | 7.6 | 8.7 |
| Stacks | 6.4 | 7.7 |
| Joining | 4.4 | 5.6 |
| Services | 11.6 | 12.4 |
| Files for programs | 7.0 | 8.5 |
| Calls of a trap | 2.5 | 3.2 |
| Faster on phones | 0.2 | 0.3 |
| Unity components | 17.2 | 23.5 |
| Modules from a server | 4.6 | 5.0 |
| Kept modules | 4.5 | 4.4 |
| Programs for threads | 2.9 | 2.1 |
| The browser's engine | 1.4 | 0.9 |
| Signed modules | 10.2 | 11.1 |
| One class for all guests | 52.5 | 48.4 |
| Plugins for them | 19.5 | 19.1 |
| Scripts for them | 25.8 | 26.7 |
| Fast JavaScript | 201.2 | 205.8 |
| Fast Lua | 172.4 | 179.4 |
| Modules as C# | 13.0 | 4.2 |
| Component Model | 104.0 | 95.3 |
| Async in components | 24.4 | 19.1 |
| `UnityWebRequest`, for a game that does not use it yet | 135.2 | 231.2 |

Full and Tiny are what the package adds, the component included. A line of a part is what a game saves without it, and for the parts that are not in Full what it pays for them.
The game uses each part that it has. With High a game that does not use a class of the package has nothing of it, so there the lines are the most that a part can weigh. It uses `UnityWebRequest` by itself, as most games do. One that does not also pays the last line for modules from a server, and Unity's C++ behind it: in an APK 550 to 620 KB together.

Read a line as good to about 3 KB: zip packs the whole program again each time.
