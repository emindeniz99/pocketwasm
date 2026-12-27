# The second attack on the file system of plugins

2026-12-27, on e7d13f408, after [the repairs](2026-12-26-files-attack.md#what-became-of-it). By the one who made the first attack, on .NET 10 and Linux x64 where nothing else is said. The code is in [test/AttackFiles](../../test/AttackFiles): 79 tests, 4 of them name a fault in [known.txt](../../test/AttackFiles/known.txt). I changed nothing in `src` or `plugins`.

**The 26 faults are repaired, and the new form of the lists holds. Four things are new. None of them takes a finished save away after two accidents. I would repair 1 before the core takes it, because a plugin can do it alone, and 2 because it is one line. 3 and 4 can be a sentence on the page.**

## What became of it

2026-12-27, the same day: 1 and 2 are repaired. 3, 4 and the smaller ones are sentences on [the page](../../plugins/files/README.md).

- **1.** `FileNames` sorts nothing any more. It goes from folder to folder along lists, so 20,000 names that begin alike take what 20,000 others take. It has no order now; none was promised.
- **2.** Without a list the file with the content becomes empty, and is so on the disk before the first list. To take over the number of the cover was not enough: the battery can take a cover that only the memory of the system had.
- **4.** I tried the limit without the 1 MB on top. A game that fills the folder beyond the limit then leaves an honest program no room for its names.

## New, worst first

**1. A plugin can break `FileNames()` for good.** 20,000 names that begin with the same 230 letters, 40 of the 64 MB of its limit. Each call of the game then ends in a `WasmTrap` after some ten seconds, because sorting compares the names from their first letter and uses up the 2,000 million steps. A game that catches `IOException` ends there. `ReadFile`, `WriteFile` and the next start work. It is dear for the plugin: one more name among 13,000 costs it 128 million steps, so some 200 calls with all their steps to get there. With 4,000 such names, which cost it eight calls, `FileNames` takes 2 seconds. Before the repairs 1,000 names took 72 seconds.

**2. A folder and empty files are gone after three accidents.** Both lists are damaged, so the start puts all aside and empties the three files. The battery dies, and `files.0` is not empty yet. The game starts anew with no files, and makes only a folder or an empty file. That list says "content number 0", and the old cover of `files.0` says 14. So the next start calls it damage and puts the new list aside. The first file with content ends this. When there is no list, the number of the cover has to be taken over.

**3. `fd_sync` can say yes for bytes that are not there, on a disk that goes back after an error.** After a flush that was refused, `files.c` reads the bytes from the system's memory and writes them again. ext4 and XFS keep the new bytes there, and it works. btrfs is known to put the old ones there: then the old ones are written, and the second `fd_sync` says 0. My device plays this; I did not make a real disk do it, and nobody knows it for APFS. To repair it the module would have to keep the bytes itself, or to refuse this file until the program writes it again. A sentence on the page is enough for me.

**4. A `files.wasm` that lies gets 1 MB more at each start.** `Services.Fits` begins with what is on the disk and allows 1 MB on top: after ten starts 11 MB with a limit of 1. The honest module never does it.

**Smaller:** the lists of the state before the repairs, da1a32652, have the sign `WFS1` too, and another form. Each of the two modules calls the lists of the other damaged and puts all files aside. No release had it, but a phone or a tester with a build of that day loses the saves. The page says that a later form keeps the head; it has to keep the sum too, or this version takes a later list for a damaged one.

## What a save costs the flash

600 saves of 2,000 bytes on ext4, what the block device below it was written, with the journal of ext4 in it (`by-hand.sh price`):

| | KB for each |
|---|---:|
| A plain file, written anew, flushed, and renamed over the old one, without this file system | 36.1 |
| `WriteFile`, nothing else in the folder | 39.5 |
| `WriteFile` among 1,000 other names | 50.0 |
| `WriteFile` among 16,000 other names | 73.7 |
| A line of 100 bytes behind a log, and `fd_sync` | 39.8 |

**A game that saves once per second writes 142 MB in an hour, 9 % more than with a plain file.** Two hours each day are 104 GB in a year. A cheap phone with 32 GB of flash takes some 10,000 GB or more in its life; that number is a guess and not measured, and so is what its controller writes on top. So the file system is not the problem. Whoever saves each second should save less often with any file system. Before the repairs a change among 16,000 names wrote 836 KB.

## What held

- **The turn of the two lists:** 45 changes, each cut at every write and flush, also in the start before it, with each choice of the three files that have their last writes, with 3 and with 400 other names. 300 changes among 3,000 names, where a list is written anew after a quarter of it and not after eight changes.
- **Any byte** of one list changed: the other one has the last change or the one before.
- **The number of the change** and the number of the content over 2^31 and over 2^32, 40 changes, each with a dead battery. Both have 32 bits, so there is no 2^53.
- **A later form** in both lists, in one of the two, or as a change behind a list: 9 sorts of calls by the game and by a program, over two starts, and not one byte of the folder changed.
- **200,000 short names**, a list of 11 MB: the start takes 0.5 s, `FileNames` 1.3 s, a change 40 ms. 2,000 folders in each other with 15,000 files at the end: `FileNames` 2.9 s.
- Two programs on one `Services`, and one ends in a trap again and again: the other keeps its files. The game closes the files in the middle of a print of the program: nothing is lost.
- A full disk: ext4 as before, all 20 deletes work. btrfs as before, none does, and nothing is lost. As an IL2CPP program on a disk in memory: all work. 40 real kills.

**After the repairs of 1 and 2** (`files.wasm` f7552d0f), 92 tests, 0 wrong, 2 known faults, which are 3 and 4:

- **A start without a list**, or with damaged ones, and an accident at any place in it, three lives each: 108,000 starts, nothing sure was lost. The version before the repair fails 6 of these 12 tests.
- **The version before the repair and this one by turns** on one folder: 3,000 rounds, 0 wrong.
- `FileNames` with 20,000 names that begin alike, and with 15,000 files below 2,000 folders in each other.

## The long run

**Nothing new.** `long.sh hours` plays a random program and a random game with random accidents against a dictionary, and SQLite with a cut in the middle.

| `files.wasm` | Rounds | SQLite, cut | Wrong |
|---|---:|---:|---:|
| Before the repairs of this page, 2 h 15 min | 144,000 | 31,000 | 6 |
| After them, first part | 13,000 | 2,000 | 1 |
| After them, with the corrected test, 1 h 57 min | 135,000 | 24,000 | 0 |

The core with files as a tick of their own (2d40bd190) has the same `files.wasm` and a shorter `Services.cs`. On it all 92 tests give the same, and 10,000 more rounds, without SQLite, 0 wrong.

All 7 were mistakes of my test: it asked for more than the page promises. I played each again with the corrected test, and none is wrong. They were of these kinds:

- A flush of the game that its limit of steps breaks off is reported once more at the next flush (3).
- After a write that the disk refused, a close or an `fd_sync` may have had nothing left to save, so it promises nothing for the other files (1).
- A transaction of SQLite counted as sure after I had seen it in a copy of the folder. No start on the real folder had finished with it (2, one cut with two sorts of journal).
- With almost no room left, a later `fd_sync` counted as sure although the one before it had saved nothing (1).

An earlier piece found one thing that the page says: bytes that a program wrote over others, that the disk refused once, and that the app never flushed before it was killed, can go back when the battery dies later.

The corrected test still finds faults: SQLite's loss in da1a32652, and each of three that I planted (a close that saves nothing, an `fd_sync` that saves nothing, a list without its flush).

## Not tried

By me, with the lists of today: a phone, APFS, Mono, components. `RealFolder.cs`, which came after this attack: I have not run it. [The page](../../plugins/files/README.md) has the author's measurements on APFS and f2fs.
