# What the package adds to a Unity game

`ticks.sh` builds a game with and without each part and writes the difference into this table and into [`WasmSizes.cs`](../Editor/WasmSizes.cs), which the page *Project Settings > WebAssembly* shows. KB of 1,000 bytes: machine
code and metadata of a game for ARM64 with Android's `-Os`, each zipped, by the il2cpp of Unity 6000.0. Unity's own C++ is not in the numbers.

| Part | Minimal | High |
|---|---:|---:|
| **Full**, which a new project has | 159.9 | 123.8 |
| **Small** | 73.3 | 62.8 |
| Validator | 13.0 | 12.3 |
| SIMD | 12.8 | 13.7 |
| Relaxed SIMD | 1.6 | 1.1 |
| Exceptions | 4.7 | 6.0 |
| Tail calls | 1.1 | 1.5 |
| Typed references | 26.5 | 25.1 |
| Objects | 18.6 | 19.3 |
| Other memories | 4.0 | 4.1 |
| Memory in pieces | 3.6 | 3.8 |
| WASI | 4.4 | 6.3 |
| Saved states | 4.7 | 6.3 |
| Pausing | 4.9 | 5.0 |
| Joining | 5.4 | 2.1 |
| Services | 23.6 | 0.0 |
| Modules from a server | 1.8 | 1.4 |
| Kept modules | 2.9 | 0.0 |
| Signed modules | 11.0 | 19.4 |
| `UnityWebRequest`, for a game that does not use it yet | 38.0 | 44.7 |

Full and Small are what the package adds, the component included. A line of a part is what a game saves without it, and for signed modules what it pays for them. The game uses saved states here; one that does not, and has the
stripping level High, does not have them anyway. The game uses
`UnityWebRequest` by itself, as most games do. One that does not also pays the last line for modules from a server, and that part of Unity's C++, which was not measured.

Read a line as good to about 3 KB: zip packs the whole program again each time. In a trial with another game around it the exceptions weighed 4 KB and not 1.
