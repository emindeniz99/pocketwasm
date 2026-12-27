# Attacks on the file system of plugins

[plugins/files](../../plugins/files/README.md) with the class `Services`, attacked by somebody who did not write it. [The report](../../docs/research/2026-12-26-files-attack.md) says what broke and what held.

`./run.sh` runs all, `./run.sh NAME` the tests with this in their name, and then it also says what each known fault does. [known.txt](known.txt) has the faults that stand. Repair one and its test says so: take the line out then.

| File | |
|---|---|
| `Flash.cs` | A device in memory under `files.wasm` as it is, without `Services`. It knows what is flushed, also over the end of the app, so an app can be killed, start again, and lose the battery then |
| `Model.cs` | Random programs beside a dictionary. After each call, and after each end, what is there has to be a state that the page of the plugin promises. `FUZZ="khat 1 5000" ./run.sh` runs more of them, and `OTHER=files.wasm` beside it gives each start one of two versions |
| `Tests.cs` | A short program for each fault, and what held |
| `Bank.cs`, `programs/bank.c` | SQLite on that device, cut while it moves money, with each of its journals. `BANK="1 500 restarts" ./run.sh` runs more, and kills the app before the battery dies |
| `programs/calls.c` | Random POSIX calls, the same source on Linux and as WASI, whose answers have to be the same |
| `long.sh minutes`, `long.sh hours` | New random programs and SQLite for three minutes, after each repair, or for a night. A failure prints its seed and the command that plays only that one |
| `FullDisk.cs`, `phone/` | A real disk that is full to the last byte, over two starts of the app. `by-hand.sh mac` runs it on a small APFS disk in a file. `phone/make.sh` makes a Unity project of it, which fills a phone and gives the room back: read its first lines before |
| `by-hand.sh` | What takes long, root, or a download: an app that is killed, a real disk that is full, 16,000 names, QuickJS and Python |

SQLite and `calls.c` need [wasi-sdk](https://github.com/WebAssembly/wasi-sdk/releases); `run.sh` says when it left them out. All of it takes a minute and a half on four cores.
