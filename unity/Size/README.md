# What the package adds to a Unity game

`tools/sizes.py` of the repository builds [the game of this folder](Program.cs) with and without each part and writes the difference into this table, into [`WasmSizes.cs`](../Editor/WasmSizes.cs), which the page *Project Settings > WebAssembly* shows, and into the [documents](../../docs/sizes.md). KB of 1,000 bytes: machine
code and metadata of a game for ARM64 with Android's `-Os`, each zipped, by the il2cpp of Unity 6000.0. Unity's own C++ is not in the numbers.

| Part | Minimal | High |
|---|---:|---:|
| **Full**, which a new project has | 205.4 | 200.8 |
| **Tiny**, for modules from a server | 142.9 | 132.4 |
| Validator | 9.0 | 9.9 |
| SIMD | 9.1 | 10.1 |
| Relaxed SIMD | 0.6 | 0.4 |
| Exceptions | 3.3 | 4.0 |
| Tail calls | 0.5 | 0.4 |
| Typed references | 22.7 | 22.6 |
| Objects | 14.4 | 16.0 |
| Other memories | 1.8 | 1.9 |
| Memory in pieces | 6.8 | 6.7 |
| Translated modules | 5.1 | 4.8 |
| WASI | 2.4 | 3.7 |
| Saved states | 6.4 | 6.6 |
| Saved starts | 2.0 | 2.9 |
| Pausing | 8.2 | 9.0 |
| Stacks | 6.9 | 7.5 |
| Joining | 4.9 | 5.8 |
| Services | 12.0 | 12.7 |
| Files for programs | 7.4 | 8.4 |
| Calls of a trap | 3.3 | 3.5 |
| Faster on phones | 0.4 | 0.7 |
| Unity components | 18.4 | 24.7 |
| Modules from a server | 4.6 | 5.3 |
| Kept modules | 4.7 | 4.5 |
| Programs for threads | 2.2 | 2.0 |
| The browser's engine | 0.4 | 0.2 |
| Signed modules | 9.9 | 10.6 |
| One class for all guests | 52.0 | 47.9 |
| Plugins for them | 19.9 | 18.9 |
| Scripts for them | 25.7 | 26.3 |
| Fast JavaScript | 201.7 | 206.1 |
| Fast Lua | 172.7 | 179.8 |
| Modules as C# | 12.6 | 4.2 |
| Component Model | 103.3 | 94.6 |
| Async in components | 24.3 | 18.4 |
| `UnityWebRequest`, for a game that does not use it yet | 135.2 | 231.2 |

Full and Tiny are what the package adds, the component included. A line of a part is what a game saves without it, and for the parts that are not in Full what it pays for them.
The game uses each part that it has. With High a game that does not use a class of the package has nothing of it, so there the lines are the most that a part can weigh. It uses `UnityWebRequest` by itself, as most games do. One that does not also pays the last line for modules from a server, and Unity's C++ behind it: in an APK 550 to 620 KB together.

Read a line as good to about 3 KB: zip packs the whole program again each time.
