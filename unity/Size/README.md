# What the package adds to a Unity game

`tools/sizes.py` of the repository builds [the game of this folder](Program.cs) with and without each part and writes the difference into this table, into [`WasmSizes.cs`](../Editor/WasmSizes.cs), which the page *Project Settings > WebAssembly* shows, and into the [documents](../../docs/sizes.md). KB of 1,000 bytes: machine
code and metadata of a game for ARM64 with Android's `-Os`, each zipped, by the il2cpp of Unity 6000.0. Unity's own C++ is not in the numbers.

| Part | Minimal | High |
|---|---:|---:|
| **Full**, all of WebAssembly 3.0 | 240.6 | 233.2 |
| **Tiny**, which a new project has | 175.7 | 170.3 |
| Tiny, in a game that asks no server | 144.6 | 136.6 |
| The smallest: that, without all that Tiny has for later | 105.3 | 98.9 |
| Validator | 11.5 | 10.2 |
| SIMD | 12.9 | 10.1 |
| Relaxed SIMD | 1.1 | 0.9 |
| Exceptions | 8.0 | 5.3 |
| Tail calls | 1.5 | 0.8 |
| Typed references | 23.4 | 20.8 |
| Objects | 17.0 | 14.6 |
| Other memories | 4.5 | 2.7 |
| Memory in pieces | 10.2 | 8.1 |
| Translated modules | 9.7 | 7.0 |
| WASI | 6.6 | 4.9 |
| Saved states | 13.4 | 11.7 |
| Saved starts | 7.1 | 5.0 |
| Pausing | 38.2 | 35.6 |
| Stacks | 10.4 | 9.1 |
| Joining | 8.1 | 5.2 |
| Services | 40.0 | 36.6 |
| Files for programs | 11.0 | 9.6 |
| Calls of a trap | 7.3 | 5.0 |
| Faster on phones | 2.6 | 0.7 |
| Unity components | 34.5 | 46.8 |
| Modules from a server | 33.6 | 30.8 |
| Requests of modules | 24.4 | 23.7 |
| Kept modules | 9.3 | 5.7 |
| Programs for threads | 2.6 | 3.1 |
| The browser's engine | 0.5 | 0.9 |
| Signed modules | 7.8 | 12.0 |
| One class for all guests | 51.3 | 48.9 |
| Plugins for them | 18.2 | 16.3 |
| Scripts for them | 27.5 | 26.9 |
| Fast JavaScript | 205.3 | 209.6 |
| Fast Lua | 180.5 | 182.5 |
| Modules as C# | 11.2 | 2.7 |
| Component Model | 103.5 | 97.5 |
| Async in components | 25.2 | 21.4 |
| `UnityWebRequest`, for a game that does not use it yet | 135.2 | 231.2 |

Full and Tiny are what the package adds, the component included. A line of a part is what a game saves without it, and for the parts that are not in Full what it pays for them.
The game uses each part that it has. With High a game that does not use a class of the package has nothing of it, so there the lines are the most that a part can weigh. It uses `UnityWebRequest` by itself, as most games do. One that does not also pays the last line for modules from a server, and Unity's C++ behind it: in an APK 550 to 620 KB together.

Read a line as good to about 3 KB: zip packs the whole program again each time.
