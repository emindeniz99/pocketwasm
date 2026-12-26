# What the package adds to a Unity game

`ticks.sh` builds a game with and without each part and writes the difference into this table and into [`WasmSizes.cs`](../Editor/WasmSizes.cs), which the page *Project Settings > WebAssembly* shows. KB of 1,000 bytes: machine
code and metadata of a game for ARM64 with Android's `-Os`, each zipped, by the il2cpp of Unity 6000.0. Unity's own C++ is not in the numbers.

| Part | Minimal | High |
|---|---:|---:|
| **Full**, which a new project has | 189.7 | 147.6 |
| **Tiny** | 121.6 | 75.1 |
| Validator | 10.1 | 8.5 |
| SIMD | 10.4 | 9.9 |
| Relaxed SIMD | 1.3 | 0.1 |
| Exceptions | 3.4 | 5.6 |
| Tail calls | 1.1 | 0.0 |
| Typed references | 22.4 | 24.0 |
| Objects | 16.1 | 16.5 |
| Other memories | 1.9 | 1.5 |
| Memory in pieces | 1.2 | 2.9 |
| WASI | 4.2 | 6.4 |
| Saved states | 7.5 | 8.0 |
| Saved starts | 2.1 | 2.5 |
| Pausing | 11.3 | 7.3 |
| Stacks | 3.1 | 0.0 |
| Joining | 3.7 | 1.8 |
| Services | 22.6 | 0.0 |
| Calls of a trap | 7.2 | 6.0 |
| Modules from a server | 2.0 | 5.9 |
| Kept modules | 3.7 | 5.0 |
| Translated modules | 0.5 | 2.8 |
| Objects of C# for them | 2.7 | 0.1 |
| Programs for threads | 4.4 | 3.3 |
| Signed modules | 8.5 | 13.4 |
| Component Model | 95.9 | 5.8 |
| Async in components | 21.3 | 0.3 |
| `UnityWebRequest`, for a game that does not use it yet | 37.8 | 44.9 |

Full and Tiny are what the package adds, the component included. A line of a part is what a game saves without it, and for signed modules and components what it pays for them. Translated modules and their objects are measured on top of Tiny, for a game with Full has no use for them. A game that uses components pays 61 to 95 KB at High too: [docs/sizes.md](../../docs/sizes.md#components). The game uses
`UnityWebRequest` by itself, as most games do. One that does not also pays the last line for modules from a server, and Unity's C++ behind it: on a phone 620 KB together.

Read a line as good to about 3 KB: zip packs the whole program again each time. In a trial with another game around it the exceptions weighed 4 KB and not 1.
