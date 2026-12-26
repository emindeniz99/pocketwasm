# What the package adds to a Unity game

`ticks.sh` builds a game with and without each part and writes the difference into this table and into [`WasmSizes.cs`](../Editor/WasmSizes.cs), which the page *Project Settings > WebAssembly* shows. KB of 1,000 bytes: machine
code and metadata of a game for ARM64 with Android's `-Os`, each zipped, by the il2cpp of Unity 6000.0. Unity's own C++ is not in the numbers.

| Part | Minimal | High |
|---|---:|---:|
| **Full**, which a new project has | 152.0 | 136.9 |
| **Small** | 81.5 | 69.2 |
| Validator | 11.9 | 9.3 |
| SIMD | 10.3 | 6.5 |
| Relaxed SIMD | 0.6 | 0.5 |
| Exceptions | 4.8 | 2.4 |
| Tail calls | 1.1 | 0.1 |
| Typed references | 24.8 | 21.6 |
| Objects | 17.6 | 14.3 |
| Other memories | 3.5 | 2.4 |
| Memory in pieces | 2.7 | 0.0 |
| WASI | 6.9 | 3.3 |
| Saved states | 7.8 | 4.4 |
| Pausing | 5.5 | 4.3 |
| Joining | 6.9 | 0.4 |
| Services | 23.6 | 0.0 |
| Modules from a server | 4.1 | 3.1 |
| Kept modules | 4.7 | 1.2 |
| Signed modules | 7.5 | 13.4 |
| `UnityWebRequest`, for a game that does not use it yet | 37.8 | 44.9 |

Full and Small are what the package adds, the component included. A line of a part is what a game saves without it, and for signed modules what it pays for them. The game uses
`UnityWebRequest` by itself, as most games do. One that does not also pays the last line for modules from a server, and Unity's C++ behind it: on a phone 620 KB together.

Read a line as good to about 3 KB: zip packs the whole program again each time. In a trial with another game around it the exceptions weighed 4 KB and not 1.
