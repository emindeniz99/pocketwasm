# What the package adds to a Unity game

`tools/sizes.py` of the repository builds [the game of this folder](Program.cs) with and without each part and writes the difference into this table, into [`WasmSizes.cs`](../Editor/WasmSizes.cs), which the page *Project Settings > WebAssembly* shows, and into the [documents](../../docs/sizes.md). KB of 1,000 bytes: machine
code and metadata of a game for ARM64 with Android's `-Os`, each zipped, by the il2cpp of Unity 6000.0. Unity's own C++ is not in the numbers.

| Part | Minimal | High |
|---|---:|---:|
| **Full**, which a new project has | 198.1 | 193.3 |
| **Tiny**, for modules from a server | 117.8 | 110.6 |
| Validator | 11.8 | 12.1 |
| SIMD | 11.9 | 11.5 |
| Relaxed SIMD | 0.8 | 1.1 |
| Exceptions | 3.6 | 4.6 |
| Tail calls | 0.5 | 0.3 |
| Typed references | 23.9 | 22.5 |
| Objects | 19.5 | 17.5 |
| Other memories | 2.4 | 2.0 |
| Memory in pieces | 1.4 | 1.1 |
| WASI | 4.0 | 5.9 |
| Saved states | 7.5 | 9.0 |
| Saved starts | 2.8 | 2.1 |
| Pausing | 9.7 | 10.5 |
| Stacks | 7.8 | 7.6 |
| Joining | 5.0 | 6.8 |
| Services | 16.5 | 15.2 |
| Files for programs | 9.8 | 11.0 |
| Calls of a trap | 4.7 | 4.3 |
| Faster on phones | 1.6 | 0.7 |
| Unity components | 20.8 | 25.1 |
| Modules from a server | 6.0 | 7.0 |
| Kept modules | 5.6 | 5.9 |
| Translated modules | 5.1 | 5.1 |
| Programs for threads | 3.4 | 2.6 |
| The browser's engine | 0.8 | 1.0 |
| Signed modules | 6.1 | 8.9 |
| One class for all guests | 54.0 | 47.5 |
| Plugins for them | 20.8 | 17.2 |
| Scripts for them | 28.9 | 27.6 |
| Fast JavaScript | 172.9 | 173.7 |
| Fast Lua | 176.8 | 182.3 |
| Modules as C# | 7.5 | 2.7 |
| Component Model | 99.9 | 93.0 |
| Async in components | 21.5 | 20.5 |
| `UnityWebRequest`, for a game that does not use it yet | 135.2 | 231.2 |

Full and Tiny are what the package adds, the component included. A line of a part is what a game saves without it, and for the parts that are not in Full what it pays for them.
The game uses each part that it has. With High a game that does not use a class of the package has nothing of it, so there the lines are the most that a part can weigh. It uses `UnityWebRequest` by itself, as most games do. One that does not also pays the last line for modules from a server, and Unity's C++ behind it: in an APK 550 to 620 KB together.

Read a line as good to about 3 KB: zip packs the whole program again each time.
