# What the package adds to a Unity game

`ticks.sh` builds a game with and without each part and writes the difference into this table and into [`WasmSizes.cs`](../Editor/WasmSizes.cs), which the page *Project Settings > WebAssembly* shows. KB of 1,000 bytes: machine
code and metadata of a game for ARM64 with Android's `-Os`, each zipped, by the il2cpp of Unity 6000.0. Unity's own C++ is not in the numbers.

| Part | Minimal | High |
|---|---:|---:|
| **Full**, which a new project has | 115.1 | 108.5 |
| **Small** | 67.2 | 59.4 |
| Validator | 9.8 | 11.1 |
| SIMD | 8.9 | 9.4 |
| Relaxed SIMD | 1.0 | 1.1 |
| Exceptions | 2.2 | 6.2 |
| Tail calls | 0.9 | 0.7 |
| Typed references | 22.8 | 24.3 |
| Objects | 16.0 | 18.4 |
| WASI | 4.2 | 5.8 |
| Saved states | 2.4 | 6.0 |
| Modules from a server | 1.1 | 1.7 |
| Kept modules | 1.7 | 0.0 |
| Signed modules | 8.8 | 16.6 |
| `UnityWebRequest`, for a game that does not use it yet | 38.0 | 44.7 |

Full and Small are what the package adds, the component included. A line of a part is what a game saves without it, and for signed modules what it pays for them. The game uses saved states here; one that does not, and has the
stripping level High, does not have them anyway. The game uses
`UnityWebRequest` by itself, as most games do. One that does not also pays the last line for modules from a server, and that part of Unity's C++, which was not measured.

Read a line as good to about 3 KB: zip packs the whole program again each time. In a trial with another game around it the exceptions weighed 4 KB and not 1.
