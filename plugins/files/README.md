# The file system of `Services`

**What a program wrote and neither closed nor flushed is gone when the system ends the app.** Closed is what the program closes, what `WriteFile` wrote, and each file of a program that ended (`Services.Run`, `RunProgram`). Flushed is `fd_sync`, and `services.Flush()`. Call that when the game goes to the background:

```csharp
void OnApplicationPause(bool pauses) { if (pauses) services.Flush(); }
```

A program that you run over many frames with `Begin` does not say when it ends. Call `Flush` or `Close` then.

`files.wasm` keeps the names, folders and open files of programs, for the class `Services` in the game. C# gives it only the bytes of three files. So the C# is small, and the file system can come from your server with the first program that needs it. Without it `ReadFile`, `WriteFile` and `AddTo` say that it is missing.

```csharp
var services = new Services { Files = new Module(filesFile), Folder = folder };
services.WriteFile("levels/1.txt", bytes);
```

## The file

`files.wasm` here is what `./build.sh files.wasm` makes of `files.c` with clang 18 and lld: 17 KB, 8 KB zipped. `test/check.sh` builds it again and compares.

Its SHA-256, for your loader when the file comes from a server: `b9e74ac19e33824931c7bca0314a8e10d5323c76885a8f40c3a34a94d1ab4257`.

## On the disk

| In `Folder` | |
|---|---|
| `files.0` | the content, in blocks of 4,096 bytes |
| `files.1`, `files.2` | the index with names, sizes and blocks. Each change writes the older of the two and flushes it, so the other one is whole whenever the game or the battery ends |
| `files.0.damaged` and two more | what stood there when nobody could read either index |

- **A change happens or it does not.** After a start there is what was there before a rename, a new file or `WriteFile`, or after it, and no mixture. An error means that it did not happen. Bytes that a program writes over others in a file are there one by one, as in any file system.
- **A game always starts.** When both indexes are damaged, the program has no files, and the damaged ones stay beside under their other names until the next damage. They can take as much room again as `MostBytes`. Nothing reads them; send them home if you want to know what happened.
- **On a full disk a program can still delete files.** Both files of the index have the room for the next one before a change begins.
- **A file that becomes empty and is written anew keeps its old content on the disk** until it is closed, unless the room is needed or something else changes.
- Holes take no room. All files together end at 4 GB, whatever `MostBytes` says.

## A folder from before 2026-12-26

There was no release before, so nobody has shipped one, and there is no code to read it. It has a file of the device for each file of the program, and `index.0`, `index.1` or `index.room`.

- **The program finds no files,** as at a first start, and no error says so.
- **Nothing is lost:** the old files stay as they are, beside `files.0`, and a build with the old core still reads them. They keep their room on the device, which `MostBytes` does not count.
- **A game that has shipped the old core after all** needs a reader for that format first, and nobody has written one. Do not update the core in it before.

## What it costs

Each call takes the steps that the file system runs, 5,000 for the call, and 200,000 for each time that something has to be on the disk. Among 200 names IL2CPP on a computer needs 1.6 ms for a new file and 8 µs for a question about one.

## Tests

`test/Wasi/run.sh` runs it with the official programs, and `Device.cs` there plays the device: random changes, each ended at each write, with the last writes there, lost or half there. `CUT="SEED ROUNDS" test/Wasi/run.sh` does more of them. `test/AttackAround/cut.sh` ends real programs instead. `test/Faults` plants faults in `files.c`.
