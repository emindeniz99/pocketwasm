# What the package adds to a Unity game

`tools/sizes.py` of the repository builds [the game of this folder](Program.cs) with and without each part and writes the difference into this table, into [`WasmSizes.cs`](../Editor/WasmSizes.cs), which the page *Project Settings > WebAssembly* shows, and into the [documents](../../docs/sizes.md). KB of 1,000 bytes: machine
code and metadata of a game for ARM64 with Android's `-Os`, each zipped, by the il2cpp of Unity 6000.0. Unity's own C++ is not in the numbers.

| Part | Minimal | High |
|---|---:|---:|
| **Full**, which a new project has | 201.9 | 197.2 |
| **Tiny**, for modules from a server | 138.4 | 127.4 |
| Validator | 10.6 | 10.2 |
| SIMD | 10.2 | 9.9 |
| Relaxed SIMD | 1.1 | 0.7 |
| Exceptions | 4.5 | 3.8 |
| Tail calls | 0.5 | 0.2 |
| Typed references | 24.5 | 23.2 |
| Objects | 17.3 | 16.5 |
| Other memories | 2.4 | 1.4 |
| Memory in pieces | 4.9 | 4.7 |
| Translated modules | 4.1 | 3.4 |
| WASI | 3.7 | 3.9 |
| Saved states | 6.1 | 6.4 |
| Saved starts | 3.0 | 2.3 |
| Pausing | 8.9 | 8.1 |
| Stacks | 7.1 | 6.7 |
| Joining | 5.6 | 5.2 |
| Services | 15.1 | 14.9 |
| Files for programs | 8.3 | 8.9 |
| Calls of a trap | 4.5 | 3.6 |
| Faster on phones | 1.4 | 0.4 |
| Unity components | 20.8 | 24.8 |
| Modules from a server | 6.2 | 5.9 |
| Kept modules | 6.0 | 4.9 |
| Programs for threads | 2.2 | 3.0 |
| The browser's engine | 0.8 | 0.7 |
| Signed modules | 6.1 | 9.7 |
| One class for all guests | 51.6 | 47.0 |
| Plugins for them | 20.8 | 18.6 |
| Scripts for them | 26.3 | 26.2 |
| Fast JavaScript | 172.9 | 173.7 |
| Fast Lua | 176.8 | 182.3 |
| Modules as C# | 8.0 | 3.3 |
| Component Model | 101.2 | 93.2 |
| Async in components | 23.0 | 18.3 |
| `UnityWebRequest`, for a game that does not use it yet | 135.2 | 231.2 |

Full and Tiny are what the package adds, the component included. A line of a part is what a game saves without it, and for the parts that are not in Full what it pays for them.
The game uses each part that it has. With High a game that does not use a class of the package has nothing of it, so there the lines are the most that a part can weigh. It uses `UnityWebRequest` by itself, as most games do. One that does not also pays the last line for modules from a server, and Unity's C++ behind it: in an APK 550 to 620 KB together.

Read a line as good to about 3 KB: zip packs the whole program again each time.
