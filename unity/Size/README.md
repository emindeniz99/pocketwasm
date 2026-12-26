# What the package adds to a Unity game

`ticks.sh` builds a game with and without each part and writes the difference into this table and into [`WasmSizes.cs`](../Editor/WasmSizes.cs), which the page *Project Settings > WebAssembly* shows. KB of 1,000 bytes: machine
code and metadata of a game for ARM64 with Android's `-Os`, each zipped, by the il2cpp of Unity 6000.0. Unity's own C++ is not in the numbers.

| Part | Minimal | High |
|---|---:|---:|
| **Full**, which a new project has | 91.9 | 88.7 |
| **Small** | 65.5 | 60.5 |
| Validator | 7.3 | 8.7 |
| SIMD | 7.8 | 9.2 |
| Exceptions | 4.4 | 6.0 |
| Tail calls | 0.8 | 1.3 |
| WASI | 5.3 | 8.6 |
| Saved states | 8.3 | 9.5 |
| Modules from a server | 1.7 | 1.8 |
| Kept modules | 3.2 | 0.9 |
| Signed modules | 9.0 | 11.8 |
| `UnityWebRequest`, for a game that does not use it yet | 37.8 | 44.9 |

Full and Small are what the package adds, the component included. A line of a part is what a game saves without it, and for kept and signed modules what it pays for them. The game uses
`UnityWebRequest` by itself, as most games do. One that does not also pays the last line for modules from a server, and that part of Unity's C++, which was not measured.

Read a line as good to about 3 KB: zip packs the whole program again each time. In a trial with another game around it the exceptions weighed 4 KB and not 1.
