# Files as a tick of their own, and what a real folder costs

2026-12-27, il2cpp of Unity 6000.0, ARM64, `-Os`, zipped. Measured with `tools/sizes.py try`, `bench/own-files.sh` and [`single-calls.sh`](scripts/system-io/single-calls.sh).

**Files are half of `Services`.** Without them a program still prints, reads, asks for the time and random numbers, and ends.

| Tiny | Minimal | High |
|---|---:|---:|
| as it is | 127.7 KB | 118.7 KB |
| without files (`WASM_NO_FILES`) | 120.2 KB | 110.2 KB |
| without `Services` | 113.0 KB | 103.4 KB |

`files.wasm`, 10 KB, goes with them.

**A game that keeps files pays 1 to 3 KB for the split:** Tiny went from 126.7 to 127.6 KB and Full from 197.8 to 200.5 (Minimal, `tools/sizes.py try` on both cores). 0.3 to 1.3 of it is `Answer` in `Services.cs`, which stands in for `files.wasm` when there is no `Folder`. So a program that opens no files runs without the module, also with the tick on. For the rest I have no single cause: the functions that both halves use stand on their own now.

**Who needs files in Tiny?** I looked for each use of `Services` in the languages, the samples, the events and `ScriptHost`:

- **The events do.** `UnityGame.cs` keeps what an event saves with `WriteFile`, and the settings page promises that events run in Tiny.
- `samples/files` and `samples/sqlite` do, as their names say.
- Nothing else: no language, not `ScriptHost`, not the sample for WASI in the package.

So the tick is on in Tiny. To turn it off there, `UnityGame.cs` has to save in another way first.

## A real folder

| | Minimal | beside `System.IO` | High | beside `System.IO` |
|---|---:|---:|---:|---:|
| `RealFolder.cs` | 112 KB | 102 KB | 110 KB | 99 KB |
| the same with `NO_LISTS` | 33 KB | 22 KB | 32 KB | 22 KB |
| `Save` and `Load` in a class with `[Guest]`, beside other classes | 7 KB | 1 KB | 9 KB | 3 KB |

What single calls of .NET bring to a game that reads and writes files already:

| | KB |
|---|---:|
| `Directory.GetFiles` | 76.6 |
| `Directory.Delete` | 70.2 |
| times of a file or folder | 5.7 |
| `File.Replace` | 2.5 |
| `File.GetAttributes` | 2.4 |
| `FileInfo.Length` | 2.1 |
| `Directory.Move` | 1.6 |
| `FileStream` with `Flush(true)` | 0 |

`Directory.Delete` can also delete what is inside, so it brings the code that lists folders even when nobody asks for it. The first version of the switch left it in and saved 9 KB in place of 80.
