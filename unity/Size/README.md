# What the package adds to a Unity game

`tools/sizes.py` of the repository builds [the game of this folder](Program.cs) with and without each part and writes the difference into this table, into [`WasmSizes.cs`](../Editor/WasmSizes.cs), which the page *Project Settings > WebAssembly* shows, and into the [documents](../../docs/sizes.md). KB of 1,000 bytes: machine
code and metadata of a game for ARM64 with Android's `-Os`, each zipped, by the il2cpp of Unity 6000.0. Unity's own C++ is not in the numbers.

| Part | Minimal | High |
|---|---:|---:|
| **Full**, all of WebAssembly 3.0 | 230.6 | 224.1 |
| **Tiny**, which a new project has | 172.2 | 167.5 |
| Tiny, in a game that asks no server | 143.6 | 133.3 |
| The smallest: that, without all that Tiny has for later | 104.5 | 98.1 |
| Validator | 9.2 | 9.1 |
| SIMD | 9.8 | 9.8 |
| Relaxed SIMD | 0.9 | 0.5 |
| Exceptions | 4.2 | 3.7 |
| Tail calls | 0.8 | 0.4 |
| Typed references | 25.0 | 22.4 |
| Objects | 17.3 | 16.3 |
| Other memories | 2.2 | 1.2 |
| Memory in pieces | 7.5 | 6.2 |
| Translated modules | 5.8 | 5.4 |
| WASI | 3.9 | 3.2 |
| Saved states | 7.4 | 6.7 |
| Saved starts | 2.8 | 2.0 |
| Pausing | 33.0 | 30.8 |
| Stacks | 7.7 | 7.1 |
| Joining | 5.2 | 3.8 |
| Services | 36.9 | 35.7 |
| Files for programs | 8.7 | 7.8 |
| Calls of a trap | 4.3 | 3.1 |
| Faster on phones | 1.1 | 0.4 |
| Unity components | 31.3 | 47.1 |
| Modules from a server | 29.1 | 28.2 |
| Requests of modules | 24.2 | 22.9 |
| Kept modules | 5.2 | 4.8 |
| Programs for threads | 1.6 | 2.4 |
| The browser's engine | 0.3 | 0.8 |
| Signed modules | 7.1 | 11.0 |
| One class for all guests | 51.4 | 49.3 |
| Plugins for them | 21.8 | 18.5 |
| Scripts for them | 25.9 | 26.7 |
| Fast JavaScript | 204.7 | 206.7 |
| Fast Lua | 178.2 | 181.1 |
| Modules as C# | 10.2 | 3.7 |
| Component Model | 103.3 | 95.1 |
| Async in components | 23.8 | 19.1 |
| `UnityWebRequest`, for a game that does not use it yet | 135.2 | 231.2 |

Full and Tiny are what the package adds, the component included. A line of a part is what a game saves without it, and for the parts that are not in Full what it pays for them.
The game uses each part that it has. With High a game that does not use a class of the package has nothing of it, so there the lines are the most that a part can weigh. It uses `UnityWebRequest` by itself, as most games do. One that does not also pays the last line for modules from a server, and Unity's C++ behind it: in an APK 550 to 620 KB together.

Read a line as good to about 3 KB: zip packs the whole program again each time.
