# Attacks on the file system of plugins

2026-12-26, on da1a32652: `plugins/files/files.c` and `src/WasmCore/Services.cs`, on .NET 10 and Linux x64. The code is in [test/AttackFiles](../../test/AttackFiles), and each fault has a line in [known.txt](../../test/AttackFiles/known.txt) with its place. I changed nothing in `src` or `plugins`.

**The heart of it holds. A change that is cut anywhere, once, was whole or not there in all of 578,000 starts that I looked at. Six things should be repaired before it goes to main (1 to 6 below). Three of them can put the bytes of one file into another without an error; each needs two accidents or a backup. A plugin can hold up the game for a minute. And the first release decides whether a later form of the index can ever come.**

## What broke, worst first

**1. A plugin hangs the game with 1,000 names.** 500 folders in each other, 500 files in the last one, all with long names: 2 MB of its limit of 64, made in 4 seconds. Then the game calls `FileNames()`. It takes 72 seconds and 218 MB, and the file system keeps that memory. Nothing stops it, for calls of the game have 2^61 steps.

```c
int at = 3; for (int i = 0; i < 500; i++) { mkdirat(at, LONG, 0777); at = openat(at, LONG, O_DIRECTORY); }
for (int i = 0; i < 500; i++) close(openat(at, name(i), O_CREAT | O_WRONLY));
```

**2. A save that was finished has the bytes of another file.** The app is killed in `WriteFile("save")`, after the index is written and before it is flushed. The app starts again, finds the new index, and takes the blocks of the old save for free. A plugin writes into its log. The battery dies. The disk never got the new index, so the old one counts: `save` is there with its right length, and in it stands the log.

The same window breaks `fd_sync` and `Flush()`: after such a start they say that all is on the disk, and the index is not. To repair: flush the index that the start found before the first block is used again, and in `fd_sync` and `.flush` whenever `unsure` is set.

**3. The same after a flush that the disk refused once.** `WriteFile` throws. The 16 zeros over the new index are not flushed, but the blocks of the refused change are given out again. When the battery dies then, the next start may find the refused change: at best it happened after all, at worst with the bytes of another file, and the old save is gone.

**4. An old `files.wasm` throws away the files of a newer one.** An index that begins with `WFS2` counts as damaged. The old module puts all three files aside, empties them, and says that there are no files. The next damage deletes what was put aside. `files.wasm` comes from a server, so a player will meet two versions. Another number of the form has to be an error that changes nothing. That has to be in the first release.

**5. `files.0` from a backup, and nobody hears of it.** Put back an old `files.0`, or copy the three files while the game runs: `save` has zeros, and `other` has the bytes of `save`. The page says that nothing tells what is in a block, but not that the three files must stay together. One number of a version at the start of `files.0`, or a sum for each file in the index, would tell.

**6. A program that leaves files open can run 60 times.** The page says that the end of a program counts as closed. `Services.Run` calls `Flush`, and the files stay open. With one `Services` for many runs, no run after the 60th can open a file. What one program does with its handles is there for the next: when one closes folder 3, the next has no files at all.

**7. Two threads on one `Services` change files that nobody wrote.** A game that saves in a `Task` while the main thread reads is enough. 400 writes from each of two threads: files beside them had other bytes or were gone, also after a new start. The calls gave `ArgumentException`, `WasmTrap`, `IndexOutOfRangeException`, or nothing. No page says that `Services` is for one thread. A number that says "a call runs" could refuse the second one.

**8. A second `Services` on the same folder is not noticed on .NET.** `FileShare.Read` locks nothing there when the first one writes too. The last index wins, and what the other one wrote is gone. The page forbids it, so this is a hint that is missing. I did not try it on IL2CPP.

**9. After `WriteFile` over a large file there is no room for names.** Limit 16 MB, a level of 10 MB written twice: the 71st new folder gets "no room" with 6 MB free. The old 10 MB are a hole at the start of `files.0`, and `Services.Fits` counts them.

**10. `Flush` says yes, and a line of the log is gone.** A program writes a line, and the next write ends because its steps are used up, inside of the file system. `Flush` gives no error, and the first line is lost. When the steps end outside of the file system, it is kept.

**11. Exceptions that a game does not expect.** `WriteFile` with `IsReadOnly` ends in `NotSupportedException`. `ReadFile` of a file with 2 GB or more ends in `OverflowException`; a program makes such a file with one call and without a block, where `MostBytes` allows it. With less, the game takes as much memory as `MostBytes` says.

**12. Memory that no limit counts.** 1,300 long names and 59 open folders: 58 MB, for a program that may have 32 in all.

**Smaller:** a file with the number 2^30 in the index makes the next start lose all files, because the next number is refused; a player can do that, or 2^30 new files. After a flush that failed, a second `fd_sync` says yes, though Linux forgot the bytes; SQLite and Postgres have met that too. `rmdir d/.` removes `d`. `ReadFile("a/")` gives the file `a`. Two names of the game that differ only in half a letter are one file.

## A `files.wasm` of a stranger

It reaches nothing outside of the three files and their `.damaged`. But it can

- hang the game: `ReadFile`, `WriteFile`, `FileNames`, `Close` and the first call of a program give it 2^61 steps and 4 GB of memory;
- fill the device: while the game reads a file, `MostBytes` does not count. 57 MB with a limit of 1;
- end the game with `OverflowException`, when it says that a file has 2^40 bytes.

So its SHA-256 or signature has to be checked like that of code. The page gives the sum, and does not say this.

## What held

- **Ends of all sorts:** 6,000 random programs with 36,000 ends, 578,000 starts compared with a dictionary. The app ends before, in the middle of or after a write; the battery dies, with any part of what was not flushed, in sectors of 512 bytes, each of the three files for itself.
- The app that ends and starts again before the battery dies is fault 2, found by 1 of 1,500 such programs.
- A device that is full for some writes, limits that are soon reached, steps that end anywhere: no difference between the dictionary, the program and the next start. One thing: a `WriteFile` that fails leaves the folders that it made.
- 6,000 indexes with changed numbers and a right sum: no exception, and the game goes on.
- One index gone, old or with a bit changed: the other one counts, whole.
- A program that fills its limit can delete all, and has all of its room again.
- Names: `é` in two forms, case, `ﬁ`, `İ`, emoji, tabs, `con`, `a:b`, `\`, `..` in all places, NUL, bytes that are no UTF-8. Each is its own file or an error.
- `readdir` while names go and come: each name once.
- 23 cases of `rename`, `mkdir`, `rmdir` and `open` with `/`, `.` and `..`: as in POSIX, but for `rmdir d/.` and `mkdir n/.`.
- A `Now` of the game that reads files; four folders on four threads; `Files` that is empty (`InvalidOperationException` with what to do) or another module.
