# What the package adds to a Unity game

`tools/sizes.py` of the repository builds [the game of this folder](Program.cs) with and without each part and writes the difference into this table, into [`WasmSizes.cs`](../Editor/WasmSizes.cs), which the page *Project Settings > WebAssembly* shows, and into the [documents](../../docs/sizes.md). KB of 1,000 bytes: machine
code and metadata of a game for ARM64 with Android's `-Os`, each zipped, by the il2cpp of Unity 6000.0. Unity's own C++ is not in the numbers.

| Part | Minimal | High |
|---|---:|---:|
| **Full**, which a new project has | 242.4 | 225.8 |
| **Tiny**, for modules from a server | 180.6 | 168.0 |
| Validator | 13.6 | 10.4 |
| SIMD | 12.8 | 9.4 |
| Relaxed SIMD | 0.9 | 0.9 |
| Exceptions | 5.5 | 4.3 |
| Tail calls | 0.7 | 0.4 |
| Typed references | 23.5 | 23.6 |
| Objects | 17.9 | 16.1 |
| Other memories | 3.5 | 1.9 |
| Memory in pieces | 7.2 | 4.5 |
| Translated modules | 5.4 | 3.8 |
| WASI | 5.3 | 3.8 |
| Saved states | 10.2 | 6.9 |
| Saved starts | 4.1 | 3.1 |
| Pausing | 47.9 | 36.0 |
| Stacks | 10.4 | 7.0 |
| Joining | 7.3 | 4.1 |
| Services | 54.1 | 42.2 |
| Files for programs | 12.9 | 8.7 |
| Calls of a trap | 7.0 | 3.9 |
| Faster on phones | 1.0 | 1.2 |
| Unity components | 43.5 | 52.8 |
| Modules from a server | 45.8 | 33.4 |
| Requests of modules | 39.7 | 28.0 |
| Kept modules | 7.9 | 5.1 |
| Programs for threads | 3.5 | 3.0 |
| The browser's engine | 0.0 | 0.0 |
| Signed modules | 7.1 | 10.4 |
| One class for all guests | 50.0 | 48.2 |
| Plugins for them | 16.8 | 18.0 |
| Scripts for them | 24.9 | 25.8 |
| Fast JavaScript | 206.9 | 208.3 |
| Fast Lua | 179.5 | 181.4 |
| Modules as C# | 8.7 | 3.3 |
| Component Model | 101.8 | 95.8 |
| Async in components | 23.6 | 19.2 |
| `UnityWebRequest`, for a game that does not use it yet | 135.2 | 231.2 |

Full and Tiny are what the package adds, the component included. A line of a part is what a game saves without it, and for the parts that are not in Full what it pays for them.
The game uses each part that it has. With High a game that does not use a class of the package has nothing of it, so there the lines are the most that a part can weigh. It uses `UnityWebRequest` by itself, as most games do. One that does not also pays the last line for modules from a server, and Unity's C++ behind it: in an APK 550 to 620 KB together.

Read a line as good to about 3 KB: zip packs the whole program again each time.
