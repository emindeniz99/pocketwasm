# The file system of `Services`

A program needs it only when it opens files. The time, random numbers, arguments, output and the end of a program come from `Services` alone.

| Whose program | Take | What it adds to the app, zipped |
|---|---|---:|
| anybody's: players, partners, or one that you changed yesterday | `files.wasm`, this page | 11 to 12 KB, and 10 for the module, in the app or from your server |
| your own, and it wants real files with real names | [`RealFolder.cs`](#a-real-folder-for-your-own-programs) | 22 KB, or 102 when it also lists folders |
| your own, and it wants to save and load | [a class with `Save` and `Load`](#the-shortest-way) | 1 KB beside other classes with `[Guest]` |

**The simple way is not the small one.** What lists a real folder in .NET weighs more than this whole file system, module included.

**The first row needs the tick *Files for programs* in Unity,** which *Full* and *Tiny* have. The define `WASM_NO_FILES` takes it out. A program that opens or makes a file gets `No such file or directory` then, and C# that uses `Folder` does not compile. [A whole script for Unity](../../unity/settings.md#files-of-a-program).

**What a program wrote and neither closed nor flushed is gone when the system ends the app.** Closed is what the program closes, what `WriteFile` wrote, and each file of a program that ended: `Services.Run` and `RunProgram` close what it left open. Flushed is `fd_sync`, and `services.Flush()`. Call that when the game goes to the background:

```csharp
void OnApplicationPause(bool pauses) { if (pauses) services.Flush(); }
```

The component *WebAssembly* of Unity does this by itself, for a plugin that has files there: [without a line of C#](../../unity/settings.md#in-the-component).

A program that you run over many frames with `Begin` does not say when it ends. Call `Services.End(instance.Store)` then.

`files.wasm` keeps the names, folders and open files of programs, for the class `Services` in the game. C# gives it only the bytes of three files. So the C# is small, and the file system can come from your server with the first program that needs it. With a `Folder` and without it `AddTo` says that it is missing, and so do `ReadFile` and `WriteFile`.

```csharp
var services = new Services { Files = new Module(filesFile), Folder = folder };
services.WriteFile("levels/1.txt", bytes);
```

## Four rules for the game

- **One `Services` for each folder.** A second one gets an `IOException`, also from another program. Call `Close` before you make a new one, and before you copy or back up the folder: the three files belong together. Several programs may have their files in one folder of the device, when each `Services` has another `Label`: `files-shop.0` with `-shop`.
- **One thread at a time.** A second one gets an `InvalidOperationException`, and nothing is changed.
- **Check `files.wasm` like code when it comes from a server,** by its SHA-256 or its signature. A wrong one reaches nothing outside of the folder and [has an end](#what-it-costs), but it can throw the saves away, and take 1 MB more than `MaxBytes` at each start.
- **`ReadFile` takes as much memory as the file has.** A program can make one of the size of `MaxBytes` in one call, so ask for names that you know.

## The file

`files.wasm` here is what `./build.sh files.wasm` makes of `files.c` with clang 18 and lld: 23 KB, 10 KB zipped. `test/check.sh` builds it again and compares.

Its SHA-256, for your loader when the file comes from a server: `3e2c8b4e65478dab747b1dd5a760dce388639d20e931f00eba2bdb59f60ac43b`.

## On the disk

| In `Folder` | |
|---|---|
| `files.0` | a cover with a number, then the content in blocks of 4,096 bytes |
| `files.1`, `files.2` | two lists of all names, sizes and blocks. Each change goes behind the end of both, 4,096 bytes for a small one, and one of them is flushed, in turns. After 8 changes, or when they take a quarter of the list, a list is written anew |
| `files.0.damaged` and two more | what stood there when nobody could read either list |

Beside the content that is up to 72 KB with few names, whatever `MaxBytes` says.

- **A change happens or it does not.** After a start there is what was there before a rename, a new file or `WriteFile`, or after it, and no mixture. That holds for the app that is killed, the battery that dies, a flush that the disk refuses, a full disk, and any two of them in a row. An error means that it did not happen, with one exception: when the disk refuses to flush a change, refuses once more to flush that it was taken back, and the battery dies then, it may be there after all, and whole. Bytes that a program writes over others in a file are there one by one, as in any file system.
- **What a start shows stays,** also when the app before was killed in the middle of a change and the battery dies after the start. Only bytes that a program wrote over others and did not flush can still go, when the disk refused them before.
- **What `Flush` or `fd_sync` confirmed is there.** When it was refused, call it again: what the disk forgot meanwhile is written again, out of the system's memory. ext4 and XFS keep it there. btrfs is known to take the old bytes back, and then nobody has the new ones: write them again after a refusal, if your players' disks can be of that kind.
- **A program whose steps are used up ends behind a change,** never in the middle of one. The last call can so take more steps than were left.
- **A game always starts.** When both lists are damaged, the program has no files, and the damaged ones stay beside under their other names until the next damage. They can take as much room again. Nothing reads them; send them home if you want to know what happened.
- **`files.0` from another day than the lists counts as damaged** too, such as one out of a backup. Else a save could have the bytes of another file.
- **A list that a later `files.wasm` wrote is an `IOException`,** and nothing is touched. So a player who gets an older version of your game keeps the files for the newer one. A later form has to keep the first 16 bytes and the sum for that. The builds of 2026-12-26 had another form under the same letters: this one takes theirs for damaged.
- **On a full disk a program can still delete files.** So it was on ext4, on XFS, on APFS and on the f2fs of a cheap phone ([measured](../../docs/research/2026-12-27-a-full-phone.md)). Only btrfs, which writes each change to a new place, says that there is no room.
- **A file that becomes empty and is written anew keeps its old content on the disk** until it is closed, unless the room is needed or something else changes.
- **The content of a file has no sum,** as in any file system: a bit that turns over on the disk, or that a player turns, reaches the program. The lists have one.
- Holes take no room. All files together end at 4 GB, and the lists at 16 MB: some 200,000 short names, or 20,000 of 255 letters.

## A real folder for your own programs

Copy [`RealFolder.cs`](RealFolder.cs) into the game. A program sees a folder of the device as it is, and so do your editor and your other tools.

```csharp
var folder = new RealFolder(path) { MaxBytes = 50 << 20 };
var services = new Services { More = folder.AddTo, Arguments = new[] { "scores", "Ada", "120" } };
int code = Services.Run(services.Start(program, wasi));
folder.Close();
```

- **Not for programs of others.** It keeps a mistake inside the folder: `..`, an absolute path and a link are refused. Nobody has attacked it.
- **When the battery ends in the middle of a write,** a file has what the device made of it. Write beside the old file and rename, as in any program.
- **`MaxBytes` is no wall.** What somebody else writes there meanwhile does not count. Less than 0 is no limit.

It passes the same official tests of WASI as `files.wasm`, and knows no links either. In Unity the times of files are set to the microsecond, so two of those tests do not hold there: they ask for 100 nanoseconds. With `#define NO_LISTS` as its first line no program can list or remove a folder, and a game that does neither itself is 80 KB smaller. So much of .NET stands behind `Directory.GetFiles` and `Directory.Delete`. In a game that does not use `System.IO` at all it adds 10 KB more (`bench/own-files.sh`).

## The shortest way

A plugin or script of your own that only saves and loads needs no files, only [two functions of the game](../../docs/guests.md):

```csharp
[Guest("saves")]
public sealed partial class Saves
{
    static string At(int slot) => Path.Combine(Application.persistentDataPath, "slot" + slot + ".json");
    public void Save(int slot, string text) => File.WriteAllText(At(slot), text);
    public string Load(int slot) => File.Exists(At(slot)) ? File.ReadAllText(At(slot)) : null;
}
```

The number instead of a name is on purpose: no guest can say another path with it.

## A folder from before 2026-12-26

There was no release before, so nobody has shipped one, and there is no code to read it. It has a file of the device for each file of the program, and `index.0`, `index.1` or `index.room`.

- **The program finds no files,** as at a first start, and no error says so.
- **Nothing is lost:** the old files stay as they are, beside `files.0`, and a build with the old core still reads them. They keep their room on the device, which `MaxBytes` does not count.
- **A game that has shipped the old core after all** needs a reader for that format first, and nobody has written one. Do not update the core in it before.

## What it costs

Each call takes the steps that the file system runs, 5,000 for the call, and 200,000 for each time that something has to be on the disk. A program that has less than that left does not begin a change. Writing goes to the disk with the change and not with all names: some 8 KB for one, or 40 KB on average among thousands of names.

| Files of one folder | the next start | `FileNames` | a change |
|---:|---:|---:|---:|
| 1,000 | 3 ms | 3 ms | 3 ms |
| 16,000 | 40 ms | 64 ms | 5 ms |

5,000 files three folders deep are as quick: 10 ms for the start, 3 for `FileNames`. 15,000 files below 2,000 folders in each other take 200 ms.

That is .NET on a server's processor and disk; a phone has not run it yet. Among 200 names IL2CPP there needs 1.7 ms for a new file and 8 µs for a question about one, and writes or reads 16 MB in 4 KB pieces in 37 and 21 ms (`bench/files.sh`).

What the game itself asks for has a limit too, so that a wrong `files.wasm` does not hold it up for long: 100 million steps, half a second on that processor. On top come 20 for each byte of the lists, 4 for each byte of the content, and 4 for each that the game reads or writes. An honest one needs less than that:

| The call | Million steps |
|---|---:|
| the start with 5,000 files | 6 |
| `FileNames` with 5,000 files | 1 |
| `WriteFile` with 64 MB | 77 |
| the start with lists of 16 MB, the most there can be | 433 |
| `FileNames` with 60 MB of paths | 62 |
| `Flush` after a program wrote 1 GB in pieces | 71 |

## Tests

`test/Wasi/run.sh` runs it with the official programs, and `Device.cs` there plays the device: random changes, each ended at each write, with the last writes there, lost or half there, and two accidents in a row. `CUT="SEED ROUNDS" test/Wasi/run.sh` does more of them.

The last long run, on 2026-12-27: 5,000 random programs with refusals, full disks, kills and dead batteries in any order, 40,000 ends of the app, and after them 725,000 starts, each with a state that this page allows. SQLite lost no transaction in 24,000 ends that cut it, with each of its four journals.

[test/AttackFiles](../../test/AttackFiles/README.md) is an attack by somebody who did not write it, with SQLite, Python and real disks ([report](../../docs/research/2026-12-26-files-attack.md)). `test/AttackAround/cut.sh` ends real programs instead. `test/Faults` plants faults in `files.c`.
