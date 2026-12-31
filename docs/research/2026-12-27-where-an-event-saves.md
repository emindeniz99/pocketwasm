# Where an event saves

2026-12-27, on the core at `7cf3128bf`. The host of events kept its notes with `Services`, whose file system is a module, `files.wasm`. A game with nothing but events carried both for that. `Loader` keeps the modules of events anyway. **It can keep the notes too, and it does now.** Nothing was released, so nobody has old saves.

## What it saves

| A game with the host of events, download for ARM64 | Minimal | High |
|---|---:|---:|
| before | 3,214,098 | 2,644,631 |
| notes with `Loader` | 3,216,687 | 2,635,923 |
| and *Files for programs* off, as *Tiny* has it now | 3,202,391 | 2,635,632 |
| **less** | **11,707** | **8,999** |

`files.wasm` goes from the game as well: 9,942 bytes zipped, and one step in the guide that somebody could forget. *Tiny* without the tick for files:

| What Tiny adds | Minimal | High |
|---|---:|---:|
| with files | 127,289 | 119,644 |
| without | 120,260 | 111,647 |

Bytes of machine code and metadata, each zipped, with `-Os`, by the il2cpp of Unity 6000.0, on `a5d898bca`, which has the tick. The game is [this one](scripts/where-an-event-saves/Game.cs) on the stand-in for Unity of the trial app, without the windows of `DemoGame`: [size.sh](scripts/where-an-event-saves/size.sh). For Tiny: `tools/sizes.py try`.

## Which promises rested on Services

| Promise | With `Services` | With `Loader` |
|---|---|---|
| **A save is whole or not there** | yes | yes. [cut.sh](../../test/AttackAround/cut.sh) ended the game at each change of the disk during a reward, and once more at each one after it: 188 runs, each reward came once |
| **Two notes in one step** | no, and nobody asked for it | the same. Each save is one file, and the order carries the promise: what is to be given, then the bag with the name of the giving, then that it is done. `DemoGame` has coins, bag and names in one file for that reason |
| **A limit in bytes** | none for what the game writes | none. The rules of `EventHost` hold: 4,000 letters for `save`, 20 saves in a frame |
| **A full disk is an `IOException`, and the save before stays** | yes | yes |
| **A second game in the same folder** on a computer | an `IOException` | `Loader` alone lets it write over the first. `UnityGame` holds a file `in-use` open: an `IOException` again. Later that day it turned out that Mono and IL2CPP let the second one in on Linux. It takes a lock on the file since then: [what is proven](../../proof/README.md) |
| **Any name of a player or event** | yes | `Loader` takes small letters, digits and `-`. `weekend/given` is `key-weekend-2fgiven` now, and a player's folder has a hash for a name, as before. A name of a file has 255 letters at most, and a sign that is no letter takes three |
| **A file that another program has open is no new player** | an `IOException` | `Loader` says that there is none, and the player would get all again. `UnityGame` looks first: an `IOException` |
| **A changed file counts as none** | yes | only that file, and then the note before it counts. A reward does not come twice by that: the bag knows its name |
| **Numbers that a player writes into a file** | the rules look at them | the same, and the version is a number too. One with the highest version there is does not hold back the next save |

**One promise is new, and it is for the core.** A kept file of another form counts as none. That did no harm as long as only modules stood there, for they are downloaded again. Now a new form of `KeptFile` that cannot read the one before would make each player a new one, with all rewards to come again. [Versions](../versions.md) says so, and `test/Versions` has kept files of today that must stay readable.

## What a save costs

| | `Services` | `Loader` |
|---|---:|---:|
| waits for the disk (`fsync`) for a reward | 7 | 2 |
| calls that change the disk for a reward | 18 to 22 | 10 |
| 200 saves on this computer | 21 ms | 10 ms |
| room after the month of a studio, 20 events | 344 KB, 3 files | 400 KB, 101 files |

A file takes 4 KB of the disk at least, and each note has two.

## How

`Loader` keeps modules, and its bytes come back only to the check. So a text goes into an empty module, in a section that means nothing to WebAssembly: 16 bytes in front. The core did not change. Two public methods for bytes in `Loader` would be shorter to read, and would be one more thing to promise.

## What is left

- **A plugin of tomorrow that keeps files does not run in a game with *Tiny*.** [The page of settings](../../unity/settings.md) says so before somebody chooses.
- **Not off in Tiny: the rest of Services,** 7.3 KB with *Minimal* and 7.1 with *High*. Plugins that print or read the clock need it.
- **Not tried:** a phone, WebGL, and Windows, where a virus scanner can hold a file.

`tools/sizes.py` gave Tiny 120.7 and 111.9 KB on the day's last core, and 127.6 and 119.6 before.
