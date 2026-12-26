# What the package adds to a Unity game

`ticks.sh` builds a game with and without each part and writes the difference into this table and into [`WasmSizes.cs`](../Editor/WasmSizes.cs), which the page *Project Settings > WebAssembly* shows. KB of 1,000 bytes: machine
code and metadata of a game for ARM64 with Android's `-Os`, each zipped, by the il2cpp of Unity 6000.0. Unity's own C++ is not in the numbers.

| Part | Minimal | High |
|---|---:|---:|
| **Full**, which a new project has | 133.2 | 127.1 |
| **Small** | 72.0 | 61.8 |
| Validator | 10.5 | 11.9 |
| SIMD | 11.2 | 9.8 |
| Relaxed SIMD | 2.2 | 1.3 |
| Exceptions | 3.7 | 6.6 |
| Tail calls | 1.1 | 1.8 |
| Typed references | 23.7 | 24.1 |
| Objects | 17.4 | 18.2 |
| WASI | 7.2 | 7.8 |
| Saved states | 7.0 | 7.5 |
| Pausing | 5.1 | 4.8 |
| Modules from a server | 3.9 | 6.3 |
| Kept modules | 3.3 | 3.1 |
| Signed modules | 7.7 | 8.1 |
| `UnityWebRequest`, for a game that does not use it yet | 37.8 | 44.9 |

Full and Small are what the package adds, the component included. A line of a part is what a game saves without it, and for signed modules what it pays for them. The game uses
`UnityWebRequest` by itself, as most games do. One that does not also pays the last line for modules from a server, and Unity's C++ behind it: on a phone 620 KB together.

Read a line as good to about 3 KB: zip packs the whole program again each time. In a trial with another game around it the exceptions weighed 4 KB and not 1.
