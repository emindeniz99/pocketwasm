# What an attack on the core found, and how it is repaired

2026-12-26. A second AI agent read the source line by line and wrote a module or a program against each promise that looked weak: `test/Attack`, parts `lines` and `repairs`. 22 of them broke the core. All 22 are repaired, each at its cause, and the same thought led to eleven more places.

## The worst first

| What a module could do | Cause | Now |
|---|---|---|
| Treat an object as one of any other type, and read and write behind its end. The module was valid | The compiler leaves out a `ref.cast` behind `br_on_cast_fail`. It took "as many blocks are open" for "no jump comes here" | It asks for the last place that a jump comes to, which it knows for other reasons |
| Use more memory than `Limits.Bytes`, without end | An exception stood in the list before it was counted. A collection without fuel ended the call in between, and the next one took off what was never added | What could not be counted leaves the list |
| Call a function of another module that nobody gave it | WASI links unknown names with the type that the module gives, and answers 58. The module said that this is a function | A C# function without a signature gives no number for a reference: only 0, or what `Store.Reference` gave |
| Run for ever | `Call.Spend` with a length below 0 gave fuel back. The README shows that use | A trap |
| With a changed state: write into the middle of other objects | Each odd number passed as a reference, also for a structure | Numbers in a state pass the same check as those of C# |

## The rest

- `memory.grow`, `table.grow` and the heap took bytes and then paid fuel. Without fuel the bytes stayed counted, and a few such calls used up the store.
- `return_call_ref` compared lists of types without paying: 1.2 billion for 2.4 MB of file.
- `memory.fill` of more than a gigabyte wrote everything and then ended in a trap.
- Types and segments of an instance, and catch clauses of a function, counted nowhere: 27 MB for each instance of a file of 4.5 MB.
- `Call.Result` wrote into a register that the module does not have.
- The start function 2^32 - 1 counted as none, and an import could have the form of a table with a first value.
- The dictionary of `Imports` used the hash code of Unity's class library, which is the same everywhere.
- Without garbage collection, a collection of exceptions that ran out of fuel lost all exceptions in globals and tables.

## The same thought in other places

The attack had no test for these. All have one now but the one about .NET's memory, which a test cannot make short on each machine.

- Fuel also wrapped around when a module asked for 2^63 - 1 steps several times while C# caught each trap, in a plain call and in one that can stop.
- A C# function without a signature whose result comes later, with `Call.Wait`, had the hole of WASI too.
- A module could say that a C# function gives 1,000 results, and read what other modules had left in the registers.
- `throw_ref` took an odd number, or an object of C#, for the exception at that place of the list.
- When .NET had no memory for a larger table or heap, the bytes stayed counted.
- The compiler asked for no room while it gathered catch clauses.
- `wasm.join`, which came to the core meanwhile, paid ten steps for each byte of a module, and the validator allowed itself 2^28 comparisons for any file. A module of 43 KB took 50 ms to check and paid for 2. Its work now follows the length of the module.
- The types that a refused module brings stayed in the store without being counted, also after the core began to count types.

Three more came with memory in pieces, and were repaired when it was merged:

- A memory whose pages have one byte counted one byte, and a write makes a piece of 64 KB. A file of 58 KB could take 320 MB. Such a memory counts in whole pieces.
- `Call.Bytes` makes a copy when the bytes lie in two pieces. A loop made the core copy 6 MB four million times. The bytes cost fuel now, one step for 16.
- `Save` did not come to an end for more than a gigabyte: the double of 2^30 is below 0, as in `memory.fill`.

## Planted faults that no test noticed

`test/Faults/plant.py` changes the core at one place and looks whether a test fails. Six known ones got through. The tests that notice them now:

| Fault | Test |
|---|---|
| The compiler does not ask for room while code grows | A function that is too long and then has an operation that does not exist: it has to end at the limit |
| The clause of an outer block catches first; a clause catches another kind; a throw just behind a block is caught | `test/Spec/own/clauses.wast` |
| A segment that was used at the start can be read again, for data and for elements | `test/Spec/own/segments.wast`. The one for elements had been planted in the wrong line |

Two more turned up: a table that grows beyond the limit of bytes, and old globals after an exception that came through C#. Both have a test.

## Two faults that JZ's tests found

The core had repaired both before this work: a comparison took the constant of one arm of an `if` for both, and an exception of a module did not cross a C# function. `test/Spec/own/joined.wast` and the part `callbacks` of `test/Safety` test them.

## What games see

- A C# function that was added with `null` for its signature may not give a number as a reference any more. Say `r` or `e` when it should.
- `Call.Spend` with a number below 0 and `Call.Result` for a result that does not exist are traps.
- `Call.Bytes` takes some fuel for the length.
- `Store.BytesUsed` is a little higher: some 500 bytes for an instance and 330 for each new type.

# The second round

Later on 2026-12-26 the attacks went on with files, joined modules, links and saved states: 19 lines about files in `test/AttackAround/known.txt`, nine of "new" in `test/Attack/known.txt`, and four about states and downloads. All are repaired, and one more of modules that run as C#.

## What a player could lose

- **A save without room hid each later one.** `WriteFile` put the new file into the list before its bytes were written. Without room the half file stayed there. The next index gave it the name of the good one, and after the next start `ReadFile` found it first.
- **A battery that dies.** What a program wrote was not on the disk when the index already counted on it, and `fd_sync` did nothing. The order is now content, index, old file. `strace` checks it in `test/AttackAround`.
- **A change that failed came later.** The program heard that a file still had its old name, and the next index gave it the new one.
- **A new file began with the content of another one**, when the game had ended between the two writes or the index was lost.
- **An index that was locked once**, by a virus scanner for example, left the program without files until the next `Services`.

One function makes each change now, and takes it back when the index cannot be written.

## What a module could do

- With one `Joiner` for two stores, a module that waited to go in one store took functions out of the other.
- `Instance.Link` changed the function for other instances too, and did not reach code that was translated before, nor functions that `tools/to-csharp` wrote.
- A length above 2^31, a program without a memory, a `_start` with arguments and an index that somebody changed ended in exceptions of .NET.
- Paths with 800 parts, random bytes and changes of files cost far fewer steps than they took. Something that has to be on the disk costs 200,000 steps now.
- A damaged state could make a table smaller than its module begins.

## The same thought in other places

- After a link, `Save` refused a table with a function that had been missing before.
- A module that joins others with objects in their segments, and lets them go, filled the heap: such objects never started a collection. It was the same with states that come back.
- Bytes that found no room waited in the buffer of the file and came with the next write.
- When a file is too large for the device, .NET throws an `ArgumentOutOfRangeException`, which left the module.
- `Close` stopped at the first file that failed and left the others open.
- `Prepare` stayed at a function that it cannot translate.

## What games see

- `Services.WriteFile` throws when the file could not be written, as before, and the old file is still the one that counts. Without a `Folder` it throws an `InvalidOperationException`; `FileNames` and `ReadFile` say that there is nothing.
- A program that changes files pays more fuel: with the usual ten billion steps it can write 50,000 times.
- A module keeps the array of its file. Give `Module` a copy when the next download goes into the same array.

## What it costs

| IL2CPP | before | now |
|---|---:|---:|
| Core with the validator, zipped | 56.1 KB | 55.9 KB |
| The same and `Services`, zipped | 80.6 KB | 83.4 KB |
| All parts, zipped | 154.1 KB | 157.3 KB |
| Instructions of the main loop: loop, fib, sort | 1 | 1.0000 each |

Before is the core of that morning. The sizes are for x64 with `-Os` and stripping level High (`bench/size.sh`), the instructions for ARM64 (`bench/count.sh`). So the 3 KB are the files of a program.

## What stands

One line in both lists of known faults, about .NET only. Four about the Unity package and one about `Loader.Find` were repaired with the package at the same time.

A function that `tools/to-csharp` wrote pays nothing for its variables, which .NET sets to 0 at each call. With 20,000 of them a step takes 530 ns. With IL2CPP it was not measured, because clang needs more than four minutes for such a function.

# The third round: what the independent review found

[The review](2026-12-26-review.md) read the core without having written it. Its findings 1 to 6 are about the files of a program, and all are repaired. Finding 7, copies that a C# function makes of a module's memory, is repaired too: such a copy has to fit beside what the store holds (`Store.Fits`).

| Finding | Now |
|---|---|
| A module shaped the bytes of an index so that a block of the disk ended like a whole one. When the battery died there, all names were lost | The older index counts when the newer one is none. A kept file has its length at the start, so no part of one is a whole one |
| A file of one byte counted 1,025 bytes and took 4,096 | Files count in blocks of 4,096, and a name 2,048 |
| On a full disk nothing could be deleted, and the error said that the device is broken | `index.room` keeps room for one index. The error is 51 |
| A state or a plugin that found no room left a half file up to the last block | A whole file or none |
| A limit for the length of files ended in an `ArgumentOutOfRangeException` | An `IOException`, and `Close` closes all |
| Small differences to WASI preview 1 | Four repaired, the others are in the [README of the plugin](../../plugins/wasi/README.md) |

## The same thought in other places

- **A plugin could carry the mark of a checked module.** The first blocks of a shaped download could be a module of their own that ended like a whole kept file. After a torn write, `Loader` would have taken it without the validator. Files from before this day are checked again at each start, until the next download.
- **Mono and IL2CPP keep up to 8 bytes in a stream without a buffer.** The repair of the second round for bytes that found no room held for .NET only. A file gets a new stream after a write that failed. The tests of files now have a disk of 2 MB on Mono and with il2cpp too (`test/Wasi/small.sh`), which is where this showed.
- **A file that the end of the game cut off could stay for good**, when files with higher numbers had been removed before it.

## The suspicions of the review about files

| Suspicion | Answer |
|---|---|
| A file that was cut before it had a name stays, when its number is more than one above the last | It did. A new file gets the first number after those that are there, so the one place that the start looks at is the right one. To go through the folder would find it too, and also files that nobody can explain, but listing a folder adds 100 KB to a small game |
| `SavedStart` and `Loader` have the same trick with a part of a file | `Loader` had it, as above. A part of a state ended as a damaged one. Both have the length at the start now |
| A kept file near 2 GB | It ended in another exception. It is an `IOException` now, and `SavedStart` also notes when there was no memory |
| A longer size writes zeros where files have no holes | The bytes that it adds cost as if they were written, also those before a write behind the end. Not measured on FAT |

## Why the cuts did not find the first one

`cut.sh` ended the program at each call that changes the disk, and a write in its middle. The fault needs a write that ends at a block, and bytes that a module chose. The new part `torn` does both. With the repairs taken out it finds the fault.

## What games see

- A program fills `MostBytes` sooner when it has many small files: one of a single byte counts 6,144 bytes. 64 MB, the usual value, are more than 10,000 files of up to 4 KB.
- The folder of a program has one more file, `index.room`.
- An index, a state or a plugin that this version wrote is not read by an older one.

## What it costs

| IL2CPP, `-Os`, stripping High, zipped | before | now |
|---|---:|---:|
| Core with the validator | 61.1 KB | 61.1 KB |
| The same and `Services` | 89.4 KB | 92.7 KB |
| All parts | 164.4 KB | 167.5 KB |

The main loop runs the same number of instructions. Before is `81b3e7f`.

## What the phones answered

An iPad and a Moto ran the core before this round ([the report](2026-12-26-phones.md)). Blocks have 4,096 bytes on both, a full disk says 51, an open file can be deleted, and no name was lost when the app was killed. Three things followed:

- `f64.trunc` and `f64.nearest` gave a signalling NaN back as it is. `bench/build.py` now links a `modf` as phones have it, so four official tests fail here too without the repair. The other one showed with clang 22, which leaves `x + 0.0` out as Apple's does; clang 18 of this machine does not.
- A change among 1,000 names took the time of 682,000 steps, and 262,000 were counted. A name counts 400 steps now, and 6 for each letter.
- On iOS a flushed file has not reached the memory chips. The README of `plugins/wasi` no longer promises that it survives a dead battery.

## What to ask a phone

All of this ran on Linux: ext4, btrfs and a disk in memory. A test build with one page for it should write down, for `Application.persistentDataPath` of each device:

1. **Which file system, and how large its blocks are.** Expected: APFS on an iPhone, f2fs or ext4 in an Android phone, exFAT or FAT on its card. We count blocks of 4,096 bytes.
2. **How long one change takes**, such as a new folder, with 1, 100 and 1,000 names, and how many steps the core runs in that time. We count 200,000 steps and one for each byte of the index.
3. **What a full disk says.** Fill the device, then: the program gets 51 for a new file, can still remove one, and gets its room back. When it gets 29, write down `HResult` of the exception: we know 28, 0x80070027 and 0x80070070.
4. **Whether a file that is open can be deleted, and whether a second stream is refused.** `path.lock` of the loader needs both, and a program that removes an open file the first.
5. **What stays when the app is killed** in the middle of 1,000 changes, by the system and not by itself, and once with the power gone: all names, or all but the last change.
6. **How long a file of 64 MB takes that was only made longer**, and what 1,000 files of one byte take of the device, beside the 6 MB that we count.

## What stands

The review could not cut the power, and neither could this work: files were cut short, as a file system leaves them that keeps the order of what it writes. A disk that writes the blocks of one file in any order would have to match a sum of 32 bits by chance, or by a module that computes it. The names would still come from the older index then, unless the module also made it a list of names.
