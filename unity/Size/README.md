# What the package adds to a Unity game

`tools/sizes.py` of the repository builds [the game of this folder](Program.cs) with and without each part and writes the difference into this table, into [`WasmSizes.cs`](../Editor/WasmSizes.cs), which the page *Project Settings > WebAssembly* shows, and into the [documents](../../docs/sizes.md). KB of 1,000 bytes: machine
code and metadata of a game for ARM64 with Android's `-Os`, each zipped, by the il2cpp of Unity 6000.0. Unity's own C++ is not in the numbers.

| Part | Minimal | High |
|---|---:|---:|
| **Full**, all of WebAssembly 3.0 | 230.6 | 224.0 |
| **Tiny**, which a new project has | 172.3 | 167.5 |
| Tiny, in a game that asks no server | 143.6 | 133.5 |
| The smallest: that, without all that Tiny has for later | 105.0 | 100.0 |
| Validator | 9.3 | 9.0 |
| SIMD | 9.8 | 9.7 |
| Relaxed SIMD | 1.0 | 0.5 |
| Exceptions | 4.2 | 3.6 |
| Tail calls | 0.6 | 0.1 |
| Typed references | 24.9 | 22.3 |
| Objects | 17.3 | 16.4 |
| Other memories | 2.2 | 1.0 |
| Memory in pieces | 7.5 | 6.0 |
| Translated modules | 6.1 | 5.4 |
| WASI | 4.0 | 3.0 |
| Saved states | 7.4 | 6.6 |
| Saved starts | 2.8 | 1.8 |
| Pausing | 33.0 | 30.7 |
| Stacks | 7.8 | 7.1 |
| Joining | 5.2 | 3.8 |
| Services | 37.0 | 35.6 |
| Files for programs | 9.2 | 7.8 |
| Calls of a trap | 4.3 | 2.8 |
| Faster on phones | 1.1 | 0.4 |
| Unity components | 31.4 | 47.0 |
| Modules from a server | 29.1 | 28.0 |
| Requests of modules | 24.6 | 22.8 |
| Kept modules | 5.3 | 4.6 |
| Programs for threads | 1.3 | 2.8 |
| The browser's engine | 0.3 | 0.8 |
| Signed modules | 7.2 | 11.1 |
| One class for all guests | 51.5 | 49.5 |
| Plugins for them | 22.0 | 18.4 |
| Scripts for them | 26.0 | 26.7 |
| Fast JavaScript | 204.8 | 206.6 |
| Fast Lua | 178.3 | 181.1 |
| Modules as C# | 10.1 | 3.8 |
| Component Model | 103.1 | 95.3 |
| Async in components | 23.5 | 19.1 |
| `UnityWebRequest`, for a game that does not use it yet | 135.2 | 231.2 |

Full and Tiny are what the package adds, the component included. A line of a part is what a game saves without it, and for the parts that are not in Full what it pays for them.
The game uses each part that it has. With High a game that does not use a class of the package has nothing of it, so there the lines are the most that a part can weigh. It uses `UnityWebRequest` by itself, as most games do. One that does not also pays the last line for modules from a server, and Unity's C++ behind it: in an APK 550 to 620 KB together.

Read a line as good to about 3 KB: zip packs the whole program again each time.
