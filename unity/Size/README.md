# What the package adds to a Unity game

`ticks.sh` builds a game with and without each part and writes the difference into this table and into [`WasmSizes.cs`](../Editor/WasmSizes.cs), which the page *Project Settings > WebAssembly* shows. KB of 1,000 bytes: machine
code and metadata of a game for ARM64 with Android's `-Os`, each zipped, by the il2cpp of Unity 6000.0. Unity's own C++ is not in the numbers.

| Part | Minimal | High |
|---|---:|---:|
| **Full**, which a new project has | 107.8 | 81.5 |
| **Small** | 61.8 | 56.6 |
| Validator | 6.2 | 5.1 |
| SIMD | 7.3 | 6.2 |
| Exceptions | 2.8 | 1.0 |
| Tail calls | 0.7 | 0.2 |
| WASI | 5.4 | 4.7 |
| Saved states | 2.6 | 1.2 |
| Modules from a server | 23.9 | 1.4 |
| Signed modules | 18.8 | 23.7 |
| `UnityWebRequest`, for a game that does not use it yet | 37.8 | 44.9 |

Full and Small are what the package adds, the component included. A line of a part is what a game saves without it, and for signed modules what it pays for them. The game uses saved states here; one that does not, and has the
stripping level High, does not have them anyway. The game uses
`UnityWebRequest` by itself, as most games do. One that does not also pays the last line for modules from a server, and that part of Unity's C++, which was not measured.

Read a line as good to about 3 KB: zip packs the whole program again each time. In a trial with another game around it the exceptions weighed 4 KB and not 1.
