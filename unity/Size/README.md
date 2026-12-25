# What the package adds to a Unity game

`ticks.sh` builds a game with and without each part and writes the difference into this table and into [`WasmSizes.cs`](../Editor/WasmSizes.cs), which the page *Project Settings > WebAssembly* shows. KB of 1,000 bytes: machine
code and metadata of a game for ARM64 with Android's `-Os`, each zipped, by the il2cpp of Unity 6000.0. Unity's own C++ is not in the numbers.

| Part | Minimal | High |
|---|---:|---:|
| **Full**, which a new project has | 85.8 | 81.6 |
| **Small** | 61.8 | 56.6 |
| Validator | 7.6 | 6.2 |
| SIMD | 7.6 | 6.4 |
| Exceptions | 5.4 | 1.9 |
| Tail calls | 0.9 | 0.6 |
| WASI | 7.0 | 5.3 |
| Saved states | 4.3 | 1.2 |
| Modules from a server | 1.9 | 1.4 |
| Signed modules | 18.5 | 23.2 |
| `UnityWebRequest`, for a game that does not use it yet | 37.8 | 44.9 |

Full and Small are what the package adds, the component included. A line of a part is what a game saves without it, and for kept and signed modules what it pays for them. The game uses saved states here; one that does not, and has the
stripping level High, does not have them anyway. The game uses
`UnityWebRequest` by itself, as most games do. One that does not also pays the last line for modules from a server, and that part of Unity's C++, which was not measured.

Read a line as good to about 3 KB: zip packs the whole program again each time. In a trial with another game around it the exceptions weighed 4 KB and not 1.
