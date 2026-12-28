# What the package adds to a Unity game

`tools/sizes.py` of the repository builds [the game of this folder](Program.cs) with and without each part and writes the difference into this table, into [`WasmSizes.cs`](../Editor/WasmSizes.cs), which the page *Project Settings > WebAssembly* shows, and into the [documents](../../docs/sizes.md). KB of 1,000 bytes: machine
code and metadata of a game for ARM64 with Android's `-Os`, each zipped, by the il2cpp of Unity 6000.0. Unity's own C++ is not in the numbers.

| Part | Minimal | High |
|---|---:|---:|
| **Full**, which a new project has | 203.9 | 198.9 |
| **Tiny**, for modules from a server | 139.4 | 129.6 |
| Validator | 9.3 | 10.0 |
| SIMD | 9.8 | 9.2 |
| Relaxed SIMD | 1.0 | 1.0 |
| Exceptions | 4.7 | 4.5 |
| Tail calls | 0.7 | 0.6 |
| Typed references | 24.6 | 22.8 |
| Objects | 17.0 | 16.7 |
| Other memories | 2.4 | 1.8 |
| Memory in pieces | 5.1 | 4.8 |
| Translated modules | 3.8 | 2.9 |
| WASI | 3.8 | 3.7 |
| Saved states | 7.3 | 6.9 |
| Saved starts | 3.3 | 2.4 |
| Pausing | 8.7 | 7.8 |
| Stacks | 7.3 | 7.1 |
| Joining | 5.3 | 5.2 |
| Services | 14.6 | 14.5 |
| Files for programs | 7.9 | 8.7 |
| Calls of a trap | 4.5 | 3.6 |
| Faster on phones | 1.1 | 1.0 |
| Unity components | 21.1 | 25.2 |
| Modules from a server | 5.8 | 6.6 |
| Kept modules | 5.6 | 5.0 |
| Programs for threads | 2.2 | 2.5 |
| The browser's engine | 0.1 | 0.5 |
| Signed modules | 6.7 | 9.9 |
| One class for all guests | 51.3 | 47.5 |
| Plugins for them | 21.3 | 18.9 |
| Scripts for them | 26.3 | 25.7 |
| Fast JavaScript | 204.3 | 206.5 |
| Fast Lua | 175.3 | 181.6 |
| Modules as C# | 9.9 | 3.0 |
| Component Model | 101.3 | 93.8 |
| Async in components | 23.0 | 18.3 |
| `UnityWebRequest`, for a game that does not use it yet | 135.2 | 231.2 |

Full and Tiny are what the package adds, the component included. A line of a part is what a game saves without it, and for the parts that are not in Full what it pays for them.
The game uses each part that it has. With High a game that does not use a class of the package has nothing of it, so there the lines are the most that a part can weigh. It uses `UnityWebRequest` by itself, as most games do. One that does not also pays the last line for modules from a server, and Unity's C++ behind it: in an APK 550 to 620 KB together.

Read a line as good to about 3 KB: zip packs the whole program again each time.
