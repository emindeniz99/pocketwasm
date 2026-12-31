# Attacks on the file system of plugins

2026-12-26, on 949d8b452: `plugins/files/files.c` and `src/PocketWasm/Services.cs`, on .NET 10 and Linux x64. The code is in [test/AttackFiles](../../test/AttackFiles), and each fault has a line in [known.txt](../../test/AttackFiles/known.txt) with its place. I changed nothing in `src` or `plugins`.

**The heart of it holds. A change that is cut anywhere, once, was whole or not there in all of 2 million starts that I looked at, and SQLite lost nothing in 24,000 cuts. It should not go to main yet: a plugin can hold up the game for a minute, two rare chains of accidents put the bytes of one file into another without an error, and the first release decides whether a later form of the index can ever come. I would repair 1 to 6 before, and 7 to 9 before a release.**

## What became of it

2026-12-27: all 26 faults of `known.txt` are repaired, and their tests stay. Of the list below only 7 stands. The numbers are those below.

| | Now |
|---|---|
| 1, 14 | `FileNames` goes from folder to folder and writes each path once; above 64 MB of paths it is an `IOException`. What the game asks for ends after 2,000 million steps. An open folder keeps the numbers of its names and no copy of them |
| 2, 3 | A start flushes what it found, and the first change writes it once more before it counts on it. A change that the disk refused is taken back for sure before anything else is written. Bytes that the disk forgot are written again |
| 4 | an `IOException` that says so, and nothing is touched |
| 5 | `files.0` has a number that the index knows. Another one counts as damaged |
| 6 | the sample opens without SQLite's locks |
| 7 | stays, for btrfs only: [APFS and f2fs delete on a full disk](2026-12-27-a-full-phone.md). The page says so |
| 8 | each program has files of its own open, and its end closes them |
| 9, 10 | a second thread gets an `InvalidOperationException`, a second `Services` an `IOException` |
| 11 | what the game wrote does not count against the program |
| 12 | a change that begins comes to its end; the program pays afterwards |
| 13 | `InvalidOperationException` for `IsReadOnly`, `IOException` for a file that no array holds |
| 15 | a change writes some 8 KB, or 40 KB on average among thousands of names. 16,000 files: 38 seconds in place of 160 |
| smaller | all of them. A `WriteFile` that fails leaves no folders either. Half a letter in a name is an `ArgumentException` |

The repairs found more of the kind: a disk that refuses and forgets, an app that is killed and a battery that dies, three in a row. After the restart the system shows what never reached the disk, and says yes to a flush. Hence the second writing in 2. 24,000 ends of SQLite with restarts lost 4 transactions after the first repair, and none now.
What stays: when the disk refuses a change and also its taking back, and the battery dies then, the change may be there after all, and whole. Bytes that a program wrote over others in an open file have no promise until they are flushed.

## What broke, worst first

**1. A plugin hangs the game with 1,000 names.** 500 folders in each other, 500 files in the last one, all with long names: 2 MB of its limit of 64, made in 4 seconds. Then the game calls `FileNames()`. It takes 72 seconds and 218 MB, and the file system keeps that memory. Nothing stops it, for calls of the game have 2^61 steps.

```c
int at = 3; for (int i = 0; i < 500; i++) { mkdirat(at, LONG, 0777); at = openat(at, LONG, O_DIRECTORY); }
for (int i = 0; i < 500; i++) close(openat(at, name(i), O_CREAT | O_WRONLY));
```

**2. A save that was finished has the bytes of another file.** The app is killed in `WriteFile("save")`, after the index is written and before it is flushed. The app starts again, finds the new index, and takes the blocks of the old save for free. A plugin writes into its log. The battery dies. The disk never got the new index, so the old one counts: `save` is there with its right length, and in it stands the log.

The same window breaks `fd_sync` and `Flush()`: after such a start they say that all is on the disk, and the index is not. To repair: flush the index that the start found before the first block is used again, and in `fd_sync` and `.flush` whenever `unsure` is set.

SQLite shows it as well: after a kill, a start and a dead battery, a transaction that it had committed was gone, 6 times in 24,000 ends where the app may be killed first.

**3. The same after a flush that the disk refused once.** `WriteFile` throws. The 16 zeros over the new index are not flushed, but the blocks of the refused change are given out again. When the battery dies then, the next start may find the refused change: at best it happened after all, at worst with the bytes of another file, and the old save is gone.

**4. An old `files.wasm` throws away the files of a newer one.** An index that begins with `WFS2` counts as damaged. The old module puts all three files aside, empties them, and says that there are no files. The next damage deletes what was put aside. `files.wasm` comes from a server, so a player will meet two versions. Another number of the form has to be an error that changes nothing. That has to be in the first release.

**5. `files.0` from a backup, and nobody hears of it.** Put back an old `files.0` beside the new indexes: `save` has zeros, and `other` has the bytes of `save`. A backup that copies the three files while the game runs should give the same; I tried only the first. The page does not say that the three files must stay together. One number of a version at the start of `files.0`, or a sum for each file in the index, would tell.

**6. The sample for SQLite in a file is locked for ever after a kill.** This is older than the new file system. `Sqlite.OpenFile` uses SQLite's own locks, which are a folder `game.db.lock` on WASI. When the system ends the app with the database open, the folder stays. Each start after it says "database is locked". `FileNames()` does not show folders, and the game has no function that removes one. Opening with `"unix-none"` as the last argument of `sqlite3_open_v2` repairs it; my bank ran that way.

**7. On a full disk that writes each block to a new place, nothing can be deleted.** The page promises that a program can still delete. On ext4 and XFS it could, 40 of 40, while something else took each free block. On btrfs all 40 said "no room", because an index that goes over an old one needs room there. No data was lost. As an IL2CPP program it is the same. APFS is of the same family; whether it behaves so for these writes I could not try: `test/AttackFiles/by-hand.sh mac` and `phone/make.sh` do. The page should not promise it before somebody has.

**8. A program that leaves files open can run 60 times.** The page says that the end of a program counts as closed. `Services.Run` calls `Flush`, and the files stay open. With one `Services` for many runs, no run after the 60th can open a file. What one program does with its handles is there for the next: when one closes folder 3, the next has no files at all.

**9. Two threads on one `Services` change files that nobody wrote.** A game that saves in a `Task` while the main thread reads is enough. 400 writes from each of two threads: files beside them had other bytes or were gone, also after a new start. The calls gave `ArgumentException`, `WasmTrap`, `IndexOutOfRangeException`, or nothing. No page says that `Services` is for one thread. A number that says "a call runs" could refuse the second one.

**10. A second `Services` on the same folder is not noticed on .NET.** `FileShare.Read` locks nothing there when the first one writes too. The last index wins, and what the other one wrote is gone. The page forbids it, so this is a hint that is missing. I did not try it on IL2CPP.

**11. After `WriteFile` over a large file there is no room for names.** Limit 16 MB, a level of 10 MB written twice: the 71st new folder gets "no room" with 6 MB free. The old 10 MB are a hole at the start of `files.0`, and `Services.Fits` counts them.

**12. `Flush` says yes, and a line of the log is gone.** A program writes a line, and the next write ends because its steps are used up, inside of the file system. `Flush` gives no error, and the first line is lost. When the steps end outside of the file system, it is kept.

**13. Exceptions that a game does not expect.** `WriteFile` with `IsReadOnly` ends in `NotSupportedException`. `ReadFile` of a file with 2 GB or more ends in `OverflowException`; a program makes such a file with one call and without a block, where `MostBytes` allows it. With less, the game takes as much memory as `MostBytes` says.

**14. Memory that no limit counts.** 1,300 long names and 59 open folders: 58 MB, for a program that may have 32 in all.

**15. Each change writes the whole index.** 16,000 empty files, half of what the limit of 64 MB allows: the index has 836 KB, and one more byte in one file writes and flushes all of that. Making them wrote some 6.7 GB (computed from the size of the index) and took 160 seconds on .NET. The steps slow a plugin down, but they do not count what the flash of a phone takes. A limit for the number of files, such as 2,000, would end this, and most of 1 and 14 too.

**Smaller:** when the battery dies while damaged files are put aside, the next start puts empty ones over them. A file with the number 2^30 in the index makes the next start lose all files, because the next number is refused; a player can do that, or 2^30 new files. After a flush that failed, a second `fd_sync` says yes, though Linux may have forgotten the bytes (my device plays that; I did not make a real disk do it). `rmdir d/.` removes `d`. `ReadFile("a/")` gives the file `a`. Two names of the game that differ only in half a letter are one file.

## A `files.wasm` of a stranger

It reaches nothing outside of the three files and their `.damaged`. But it can

- hang the game: `ReadFile`, `WriteFile`, `FileNames`, `Close` and the first call of a program give it 2^61 steps, and by the code 4 GB of memory;
- fill the device: while the game reads a file, `MostBytes` does not count. 57 MB with a limit of 1;
- end the game with `OverflowException`, when it says that a file has 2^40 bytes.

So its SHA-256 or signature has to be checked like that of code. The page gives the sum, and does not say this.

## What held

- **Ends of all sorts:** 18,000 random programs with 108,000 ends, 2 million starts compared with a dictionary. The app ends before, in the middle of or after a write; the battery dies, with any part of what was not flushed, in sectors of 512 bytes, each of the three files for itself; the device is full or refuses for some writes; the limit is soon reached; the steps end anywhere. One thing: a `WriteFile` that fails leaves the folders that it made.
- **SQLite**, with the journal deleted, emptied or kept, and with WAL: 24,000 ends, each committed transaction there, the same money, `integrity_check` says ok. WAL needs `locking_mode=exclusive`, because there is no shared memory.
- **A real app that saves, killed 130 times** with SIGKILL on a real disk: each save that it had reported was there.
- **300 random programs of 400 POSIX calls**, the same source on Linux and as WASI: each answer the same, and all files every ten calls. With append on two handles, places behind the end, `ftruncate`, delete and rename over files that are open, `..` in the middle, folders. I let differences between `EBADF`, `EINVAL` and `EISDIR` pass, and which error of two a `rename` names.
- **QuickJS** (quickjs-ng 0.19.0): 300 saves with a rename, a log, a file with a hole. **Python** 3.15.3: JSON, zip, `copytree`, `rmtree`, `os.replace`, a file without a name, two handles that append, `truncate`, `utime`, links that are refused; 700 files.
- 6,000 indexes with changed numbers and a right sum: no exception, and the game goes on.
- One index old or with a bit changed: the other one counts, whole.
- A program that fills its limit can delete all, and has all of its room again. ext4 and XFS that are full to the last byte: see 7.
- 16,000 files: the next start takes 31 ms and `FileNames` 87 on .NET.
- Names: `é` in two forms, case, `ﬁ`, `İ`, emoji, tabs, `con`, `a:b`, `\`, `..` in all places, NUL, bytes that are no UTF-8. Each is its own file or an error.
- `readdir` while names go and come: each name once.
- `rename`, `mkdir`, `rmdir` and `open` with `/`, `.` and `..`: as in POSIX, but for `rmdir d/.` and `mkdir n/.`.
- A `Now` of the game that reads files; four folders on four threads; `Files` that is empty (`InvalidOperationException` with what to do) or another module.

## What I did not try

A phone, Mono, APFS and F2FS: all of this ran on .NET and Linux, and only the full disk also on IL2CPP. Components on the new files. Lua. An older `files.wasm`, for there is only one; a folder from before is not read, and its files stay beside and take room until the game deletes them.

I decided three things. Bytes that a program writes over others in an open file may be there in part, as the page says, so my dictionary allows it. A folder that the system deletes while the game runs is no fault. And nobody finds a flipped bit inside of a file, as in most file systems.
