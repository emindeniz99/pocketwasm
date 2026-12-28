# What the package adds to a Unity game

`tools/sizes.py` of the repository builds [the game of this folder](Program.cs) with and without each part and writes the difference into this table, into [`WasmSizes.cs`](../Editor/WasmSizes.cs), which the page *Project Settings > WebAssembly* shows, and into the [documents](../../docs/sizes.md). KB of 1,000 bytes: machine
code and metadata of a game for ARM64 with Android's `-Os`, each zipped, by the il2cpp of Unity 6000.0. Unity's own C++ is not in the numbers.

| Part | Minimal | High |
|---|---:|---:|
| **Full**, all of WebAssembly 3.0 | 227.6 | 222.7 |
| **Tiny**, which a new project has | 169.8 | 164.2 |
| Tiny, in a game that asks no server | 140.6 | 130.2 |
| The smallest: that, without all that Tiny has for later | 105.0 | 100.0 |
| Validator | 10.1 | 10.9 |
| SIMD | 9.7 | 10.8 |
| Relaxed SIMD | 0.4 | 0.6 |
| Exceptions | 4.3 | 5.1 |
| Tail calls | 0.6 | 0.4 |
| Typed references | 23.2 | 23.4 |
| Objects | 17.2 | 17.8 |
| Other memories | 2.0 | 2.1 |
| Memory in pieces | 4.8 | 5.1 |
| Translated modules | 3.9 | 4.4 |
| WASI | 4.1 | 4.4 |
| Saved states | 6.9 | 8.1 |
| Saved starts | 2.3 | 2.9 |
| Pausing | 31.8 | 30.9 |
| Stacks | 6.6 | 7.5 |
| Joining | 4.3 | 5.2 |
| Services | 36.9 | 37.5 |
| Files for programs | 8.4 | 9.7 |
| Calls of a trap | 4.2 | 4.6 |
| Faster on phones | 1.6 | 0.8 |
| Unity components | 31.0 | 48.6 |
| Modules from a server | 29.0 | 29.9 |
| Requests of modules | 24.1 | 23.8 |
| Kept modules | 5.5 | 5.4 |
| Programs for threads | 3.2 | 2.6 |
| The browser's engine | 0.5 | 0.0 |
| Signed modules | 6.4 | 9.2 |
| One class for all guests | 52.4 | 48.3 |
| Plugins for them | 20.8 | 18.5 |
| Scripts for them | 25.9 | 26.4 |
| Fast JavaScript | 205.1 | 209.3 |
| Fast Lua | 178.1 | 181.9 |
| Modules as C# | 9.3 | 1.9 |
| Component Model | 104.4 | 94.3 |
| Async in components | 22.8 | 19.5 |
| `UnityWebRequest`, for a game that does not use it yet | 135.2 | 231.2 |

Full and Tiny are what the package adds, the component included. A line of a part is what a game saves without it, and for the parts that are not in Full what it pays for them.
The game uses each part that it has. With High a game that does not use a class of the package has nothing of it, so there the lines are the most that a part can weigh. It uses `UnityWebRequest` by itself, as most games do. One that does not also pays the last line for modules from a server, and Unity's C++ behind it: in an APK 550 to 620 KB together.

Read a line as good to about 3 KB: zip packs the whole program again each time.
